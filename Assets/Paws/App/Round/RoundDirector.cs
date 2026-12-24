using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 把一局牌的规则接到牌桌上：抽身份牌、发牌、轮到谁、摸牌、陪练怎么打、牌的声音、打完去结算。
    /// 出牌本身还是双手那一套：点选、上拖。警长吹哨到判完，回合的时间停住。
    /// 截图和测试不等真实时间，直接调用 Read、Advance、Refresh。
    /// </summary>
    [DefaultExecutionOrder(260)]
    public sealed class RoundDirector : MonoBehaviour
    {
        // ---- 可调 ----
        /// <summary>打完以后多久自动去结算；多久以后可以按键跳过。秒。</summary>
        const float OverSeconds = 6f, SkipAfter = 1.2f;
        /// <summary>发牌时一张接一张隔多久，座位之间错开多少。</summary>
        const float DealEach = .13f, DealSeat = .035f, DealFirst = .30f;
        /// <summary>鼠标离牌堆中心多近算点中，米。</summary>
        const float PileReach = .085f;

        public RoundGame Game { get; private set; }
        public RoundView View { get; private set; }
        public RoleCards Roles { get; private set; }
        /// <summary>右上角从正上方看桌面的小画面。</summary>
        public TopView Top { get; private set; }
        public Transform TableRoot => table.Root;
        public SheriffDirector Sheriff { get; private set; }
        public Camera Cam { get; private set; }
        /// <summary>陪练要不要自己打。截图时关掉。</summary>
        public bool AutoPlay = true;
        public int Me { get; private set; }
        public bool MyTurn => Game.Phase == RoundPhase.Play && Game.Busy == null && Game.Turn == Me;
        /// <summary>联机：房主还在等人摆好牌桌，先别开始。</summary>
        public Func<bool> Hold; public bool Waiting => Hold != null ? Hold() : Game.Held;
        /// <summary>警长正在吹哨、指人或判定，回合停住。</summary>
        public bool Paused => Sheriff.Game.Phase != SheriffPhase.Watching;
        /// <summary>牌堆最上面那张在哪里。</summary>
        public Vector3 PileAt => pile.Top.position;
        /// <summary>落桌声响过几次，检查用。</summary>
        public int Slaps { get; private set; }
        /// <summary>铃响过几次，检查用。</summary>
        public int Rings { get; private set; }

        struct Cue { public float At, Volume, Pitch; public bool Down; public AudioClip Clip; }
        readonly Dictionary<int, HandsController> hands = new Dictionary<int, HandsController>(); readonly Dictionary<int, RoundBot> bots = new Dictionary<int, RoundBot>(); readonly List<Cue> cues = new List<Cue>(); readonly System.Random random = new System.Random(5);
        ITableView table; DrawPileView pile; AudioSource speaker; AudioClip down, slide, ding, slap; Action finish; float clock, over; bool blocked, skip, finished, online; int botSeed;

        /// <summary>没有双手或警长（占位版）时打不了，返回 null。</summary>
        public static RoundDirector Create(Transform parent, ITableView table, TableSession s, IEnumerable<IHandsDriver> drivers, ISeatCamera cam, DrawPile stock, DrawPileView pile, SheriffDirector sheriff, Action finish)
        {
            if (sheriff == null || pile == null || cam == null) return null; var g = new GameObject("Round"); g.transform.SetParent(parent, false); var d = g.AddComponent<RoundDirector>(); d.Init(table, s, drivers.OfType<HandsController>(), cam, stock, pile, sheriff, finish); return d;
        }

        void Init(ITableView t, TableSession s, IEnumerable<HandsController> all, ISeatCamera cam, DrawPile stock, DrawPileView p, SheriffDirector sheriff, Action done)
        {
            table = t; pile = p; Sheriff = sheriff; finish = done; Me = s.LocalSeat; Cam = cam.Camera; foreach (var h in all) { hands[h.Setup.Seat] = h; h.Fan.HoldBack(); }
            Game = new RoundGame(hands.ToDictionary(h => h.Key, h => h.Value.Model), stock, s.Seed * 17 + 3, s.Follows); Game.SheriffNow = () => sheriff.Game.Sheriff; sheriff.Close(true); online = s.Online; botSeed = s.Seed * 13;
            foreach (int seat in hands.Keys) AddBot(seat);
            speaker = new GameObject("CardSounds").AddComponent<AudioSource>(); speaker.transform.SetParent(transform, false); speaker.transform.position = t.PlayPile.position; speaker.playOnAwake = false; speaker.spatialBlend = .5f; speaker.minDistance = 1.5f; down = Resources.Load<AudioClip>("Paws/CardDown"); slide = Resources.Load<AudioClip>("Paws/CardSlide"); ding = Resources.Load<AudioClip>("Paws/TableBell"); slap = Resources.Load<AudioClip>("Paws/PawSlap");
            Roles = new RoleCards(Game, t, Me, Cam.transform); View = new RoundView(this); sheriff.View.DockTag();
            Top = new TopView(Game, t, hands[Me].Setup.Rig.Seat(), View.Canvas); Game.Trick.Changed += Tricked; Sheriff.AlsoPoint = Beckon; Game.Bell.Changed += Rang; Game.Bell.Slapped += Slapped; Game.Changed += Changed; Game.RoleTaken += (_, __) => Sound(false, .02f, .8f); Game.TurnBegan += seat => { table.SetTurn(seat); View.TurnBegan(seat); }; Game.Played += (_, __) => Sound(true, HandsTuning.FlySeconds * .9f); Game.Drew += (_, c) => { if (c != null) Sound(false, HandsTuning.DrawWaitTurn); }; Game.Reshuffled += () => { for (int i = 0; i < 4; i++) Sound(false, .10f * i, .8f); };
            foreach (var h in hands.Values) h.Advance(0); View.Changed(Game.Phase); Refresh(0);
        }

        /// <summary>这个座位由陪练打。没有陪练的座位（真人）不理。</summary>
        public void AddBot(int seat) { var p = hands[seat].Performer; if (p != null) bots[seat] = new RoundBot(Game, seat, p, botSeed + seat * 101); }

        /// <summary>菜单打开时整个停住，关上接着来。联机时只停自己的操作，牌局照常走。</summary>
        public bool InputBlocked { get => blocked; set { if (blocked && !value) skip = true; blocked = value; View.Refresh(0); } }

        void Changed(RoundPhase p)
        {
            if (p == RoundPhase.Reveal) { Sound(true, .25f, .7f); Sheriff.Unveil(Game.Sheriff); }
            if (p == RoundPhase.Deal) { int n = 0; foreach (var h in hands.Values) h.Fan.Deal(DealFirst + DealSeat * n++, DealEach); for (int i = 0; i < HandTiming.StartingCards; i++) Sound(false, DealFirst + DealEach * i, .7f); }
            if (p == RoundPhase.Play) Sheriff.Close(false);
            if (p == RoundPhase.Over) { table.SetTurn(-1); Sheriff.Close(true); }
            View.Changed(p);
        }

        // ---- 抢铃 ----
        void Rang(BellPhase p) { View.Bell.Changed(p); if (p == BellPhase.Ready) MusicPlayer.Duck(.3f, Game.Bell.Wait + BellTiming.SlapSeconds); if (p == BellPhase.Slap) { Rings++; Cues(ding, 0, 1); } }
        void Slapped(int seat) { hands[seat].Slap(); Cues(slap, HandsTuning.SlapDown, seat == Me ? 1 : .7f, .92f + .16f * (float)random.NextDouble()); }
        /// <summary>本人按了空格。没到时候就提醒一句。</summary>
        public bool Slap() { if (Game.Slap(Me) > 0) return true; if (Game.Bell.TimeOf(Me) < 0) View.Bell.Scold(); return false; }

        // ---- 加单、抽牌 ----
        void Tricked(TrickPhase p)
        {
            View.Trick.Changed(p); var t = Game.Trick; if (p == TrickPhase.Extra || p == TrickPhase.Choose) MusicPlayer.Duck(.55f, 1.2f); if (p == TrickPhase.Pick) Sound(false, 0, .6f); if (p != TrickPhase.Show || t.Card == 0) return;
            hands[t.Target].Fan.Expect(t.Card, hands[t.From].Fan.WhereIs(t.Card)); Sound(false, .05f); Sound(false, HandsTuning.TakeWait + HandsTuning.DrawSeconds * .8f, .7f);   // 牌从他手里飞到另一位手里
        }
        /// <summary>选人时伸手指着谁：本人指着鼠标下的那位，选定以后一直指到牌被抽走。没有是 -1。</summary>
        int Beckon(int seat) { var t = Game.Trick; if (seat != t.From) return -1; return t.Phase == TrickPhase.Pick ? t.Target : View.Trick.Choosing && seat == Me ? View.Trick.Hover : -1; }
        void ReadTrick(Keyboard k, Mouse m, bool click)
        {
            var v = View.Trick; if (!v.Choosing && !v.Picking) return; int digit = -1; if (k != null) for (int i = 0; i < 9; i++) if (k[Key.Digit1 + i].wasPressedThisFrame || k[Key.Numpad1 + i].wasPressedThisFrame) digit = i;
            if (m != null) v.Hover = v.At(m.position.ReadValue());
            if (v.Choosing) { int who = digit >= 0 && digit < Sheriff.Others.Count ? Sheriff.Others[digit] : click ? v.Hover : -1; if (who >= 0) Game.Choose(Me, who); }
            else { int card = v.CardAt(digit >= 0 ? digit : click ? v.Hover : -1); if (card > 0) Game.Pick(Me, card); }
        }

        void OnDestroy() => Top?.Dispose();
        void Update() { Read(Keyboard.current, Mouse.current); Advance(Mathf.Min(Time.deltaTime, .1f)); }
        void LateUpdate() => Refresh(Time.deltaTime);

        public void Read(Keyboard k, Mouse m)
        {
            if (blocked) return; if (skip) { skip = false; return; } bool click = m != null && m.leftButton.wasPressedThisFrame;
            if (Game.Phase == RoundPhase.Roles)
            {
                if (Waiting) return;
                bool mine = Game.SlotOf(Me) < 0; Roles.Hover = mine && m != null ? Roles.Pick(RayAt(m.position.ReadValue())) : -1; if (!mine) return;
                if (click && Roles.Hover >= 0) { Game.TakeRole(Me, Roles.Hover); return; }
                if (k != null) for (int i = 0; i < Game.RoleCount; i++) if (k[Key.Digit1 + i].wasPressedThisFrame || k[Key.Numpad1 + i].wasPressedThisFrame) { Game.TakeRole(Me, i); return; }
            }
            else if (Game.Phase == RoundPhase.Play && Game.Bell.On) { if (k != null && k.spaceKey.wasPressedThisFrame) Slap(); }
            else if (Game.Phase == RoundPhase.Play && Game.Trick.On && Game.Trick.Phase != TrickPhase.Extra) ReadTrick(k, m, click);
            else if (Game.Phase == RoundPhase.Play && !Paused)
            {
                bool draw = k != null && k.eKey.wasPressedThisFrame; if (!draw && click) draw = OnPile(RayAt(m.position.ReadValue()));
                if (draw && !TryDraw()) View.Nudge(Game.WhyNotDraw(Me) ?? "先把手里的牌放好");
            }
            else if (Game.Phase == RoundPhase.Over && over > SkipAfter && (click || (k != null && k.spaceKey.wasPressedThisFrame))) Finish();
        }
        Ray RayAt(Vector2 screen) => Cam.ViewportPointToRay(Cam.ScreenToViewportPoint(screen));
        /// <summary>鼠标点着牌堆，而且没被自己的牌挡住。</summary>
        public bool OnPile(Ray ray) { var to = PileAt - ray.origin; return Vector3.Cross(ray.direction, to).magnitude < PileReach && Vector3.Dot(ray.direction, to) > 0 && hands[Me].Fan.Hit(ray) == null; }
        public bool TryDraw() { var h = hands[Me].Model; return h.Touch == null && !h.Carrying.HasValue && Game.Draw(Me); }

        public void Advance(float dt)
        {
            if (blocked && !online) return; clock += dt;
            if (!Paused && !Waiting) { if (AutoPlay) foreach (var b in bots) b.Value.Tick(dt, b.Key == Sheriff.Game.Sheriff); Game.Step(dt); }
            for (int i = cues.Count - 1; i >= 0; i--) if (clock >= cues[i].At) { var c = cues[i]; cues.RemoveAt(i); if (c.Down) Slaps++; speaker.pitch = c.Pitch; speaker.PlayOneShot(c.Clip != null ? c.Clip : c.Down ? down : slide, c.Volume * GameSettings.Current.Volume); }
            if (Game.Phase == RoundPhase.Over) { over += dt; if (over > OverSeconds) Finish(); }
        }
        public void Refresh(float dt)
        {
            var fan = hands[Me].Fan; bool mine = MyTurn; if (mine != (fan.Fits != null)) fan.Fits = mine ? c => Game.Fits(Me, c) : (Func<CardItem, bool>)null; if (!blocked || online) Roles.Refresh(dt); View.Refresh(dt); Top.Refresh(dt, Paused);
        }
        void Cues(AudioClip clip, float after, float volume, float pitch = 1) => cues.Add(new Cue { At = clock + after, Clip = clip, Volume = volume, Pitch = pitch });
        void Sound(bool isDown, float after, float volume = 1) => cues.Add(new Cue { At = clock + after, Down = isDown, Volume = volume, Pitch = .94f + .12f * (float)random.NextDouble() });
        void Finish() { if (finished) return; finished = true; finish?.Invoke(); }
    }
}
