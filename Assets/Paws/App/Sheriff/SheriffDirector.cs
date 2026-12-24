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
    /// 把抓人规则接到牌桌上：本人是警长时按 F 吹哨、鼠标或数字键指人；陪练是警长时由 SheriffBot 代劳。
    /// 吹哨响、大字、警长伸手指人，每个人的画面都有。
    /// 截图和测试不等真实时间，直接调用 Read、Advance、Refresh。
    /// </summary>
    [DefaultExecutionOrder(250)]
    public sealed class SheriffDirector : MonoBehaviour
    {
        public SheriffGame Game { get; private set; }
        public SheriffView View { get; private set; }
        /// <summary>除了本人以外的座位，按本人看到的从左到右排。数字键 1、2、3… 就是这个顺序。</summary>
        public readonly List<int> Others = new List<int>();
        /// <summary>本人当警长时，指对和没指对各几次。</summary>
        public int CaughtRight { get; private set; }
        public int CaughtWrong { get; private set; }
        public AudioSource Speaker { get; private set; }
        /// <summary>胸口的警徽和头顶的光环。</summary>
        public SheriffBadge Badge => badge;

        readonly Dictionary<int, HandsController> hands = new Dictionary<int, HandsController>(); readonly Dictionary<int, SeatPlayer> people = new Dictionary<int, SeatPlayer>();
        SheriffBot bot; SheriffBadge badge; int me, badgeAt = -1; bool blocked, skip, opened, online, pinned; Transform eye; AudioClip ding;
        static readonly Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 }, pad = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5 };

        /// <summary>双手没接上（占位版）时没有东西可抓，返回 null。</summary>
        public static SheriffDirector Create(Transform parent, ITableView table, TableSession session, IEnumerable<IHandsDriver> drivers, ISeatCamera cam, DrawPile pile = null)
        {
            var all = drivers.OfType<HandsController>().ToList(); if (cam == null || all.Count < 2 || all.All(h => h.Setup.Seat != session.LocalSeat)) return null;
            var g = new GameObject("Sheriff"); g.transform.SetParent(parent, false); var d = g.AddComponent<SheriffDirector>(); d.Init(table, session, all, cam, pile); return d;
        }

        void Init(ITableView table, TableSession s, List<HandsController> all, ISeatCamera cam, DrawPile pile)
        {
            me = s.LocalSeat; online = s.Online; foreach (var h in all) hands[h.Setup.Seat] = h; foreach (var p in s.Players) people[p.Seat] = p;
            for (int i = 1; i < s.SeatCount; i++) { int seat = (me + i) % s.SeatCount; if (hands.ContainsKey(seat)) Others.Add(seat); }   // 座位顺时针排，下一位在自己左手边
            Game = new SheriffGame(hands.ToDictionary(h => h.Key, h => h.Value.Model), hands.ContainsKey(s.SheriffSeat) ? s.SheriffSeat : me, pile, s.Follows) { PassBadge = s.PassBadge, FineCards = s.FineCards }; bot = new SheriffBot(Game, s.Seed * 31 + 7);
            Speaker = gameObject.AddComponent<AudioSource>(); Speaker.playOnAwake = false; Speaker.spatialBlend = 0; if (Application.isPlaying) _ = Whistle.Clip;   // 先算好，吹的时候不卡
            eye = cam.Camera.transform; badge = new SheriffBadge(seat => hands[seat].Setup.Rig, transform); ding = Resources.Load<AudioClip>("Paws/BadgeOn"); View = new SheriffView(this, cam.Camera); Game.Changed += Changed; ShowBadge();
        }

        public bool IsMe(int seat) => seat == me;
        public Transform RootOf(int seat) => hands[seat].Setup.Rig.Root;
        public string AnimalOf(int seat) => people.TryGetValue(seat, out var p) ? AnimalCatalog.Find(p.AnimalId).DisplayName : Lang.F("座位{0}", seat + 1);
        string Nick(int seat) { string n = people.TryGetValue(seat, out var p) ? p.Name ?? "" : ""; return n.Length > 8 ? n.Substring(0, char.IsHighSurrogate(n[6]) ? 6 : 7) + "…" : n; }
        /// <summary>短的叫法：联机时真人叫昵称（两个人可能选了同一种动物），电脑和练习时叫动物名。</summary>
        public string ShortOf(int seat) { string n = online && people.TryGetValue(seat, out var p) && !p.Bot ? Nick(seat) : ""; return n == "" ? AnimalOf(seat) : n; }
        /// <summary>动物名在前，昵称在后，太长的昵称截短。</summary>
        public string NameOf(int seat) { string n = Nick(seat); return n == "" ? AnimalOf(seat) : Lang.F("{0}（{1}）", AnimalOf(seat), n); }

        /// <summary>菜单打开时整个停住，关上接着来。联机时只停自己的操作。</summary>
        public bool InputBlocked { get => blocked; set { if (blocked && !value) skip = true; blocked = value; View.Refresh(0); } }

        void Changed(SheriffPhase p)
        {
            if (p == SheriffPhase.Shout) { Speaker.PlayOneShot(Whistle.Clip, GameSettings.Current.Volume); MusicPlayer.Duck(.2f, SheriffTiming.ShoutSeconds); }
            if (p == SheriffPhase.Verdict && IsMe(Game.Sheriff)) { if (Game.Verdict == SheriffVerdict.Right) CaughtRight++; else CaughtWrong++; }
            if (p == SheriffPhase.Verdict && Game.Returned > 0) hands[Game.Target].Fan.Flash(Game.Returned);   // 被抓的那张抽出来亮一下，再插回牌扇
            pinned = false; View.Changed(p); if (p == SheriffPhase.Watching) ShowBadge();
        }
        void ShowBadge() { badge.Show(!Game.Closed || opened); if (badgeAt != Game.Sheriff || badge.Wearer != Game.Sheriff || badge.Held) badge.PlaceAt(badgeAt = Game.Sheriff); }
        /// <summary>警徽要送到哪里。送给别人是他的胸口；送给自己时先递到眼前，不然自己看不到。</summary>
        Vector3 GiveTo(int seat) => IsMe(seat) ? eye.TransformPoint(HandsTuning.BadgeShown) : badge.Chest(seat).position;
        /// <summary>警徽跟着手走。等手都摆好了再算，由画面每帧来叫。</summary>
        public void MoveBadge(float dt)
        {
            badge.Refresh(dt); if (Game.Phase != SheriffPhase.Passing || Game.Target < 0 || hands[Game.Sheriff].Setup.Rig.Root == null || hands[Game.Target].Setup.Rig.Root == null) return; float t = Game.Clock; int from = Game.Sheriff, to = Game.Target;
            if (pinned) return; if (t < HandsTuning.BadgeTake) return;
            Transform a = badge.Chest(from), b = badge.Chest(to); var tip = hands[from].Fingertips; float lift = Mathf.SmoothStep(0, 1, (t - HandsTuning.BadgeTake) / (HandsTuning.BadgeLift - HandsTuning.BadgeTake)), turn = Mathf.SmoothStep(0, 1, (t - HandsTuning.BadgeLift) / (HandsTuning.BadgeReach - HandsTuning.BadgeLift)), on = Mathf.SmoothStep(0, 1, (t - HandsTuning.BadgeReach - .10f) / (HandsTuning.BadgePin - HandsTuning.BadgeReach - .10f));
            if (on >= 1) { pinned = true; badge.Pin(badgeAt = to); if (ding != null && Application.isPlaying) Speaker.PlayOneShot(ding, GameSettings.Current.Volume); return; }
            var face = IsMe(to) ? Quaternion.LookRotation(-eye.forward, eye.up) : b.rotation; if (IsMe(to)) tip += (eye.up * HandsTuning.BadgeUp - eye.forward * HandsTuning.BadgeNear) * turn; badge.Hold(new Pose(Vector3.Lerp(Vector3.Lerp(a.position, tip, lift), b.position, on), Quaternion.Slerp(Quaternion.Slerp(a.rotation, face, turn), b.rotation, on)));
        }
        public void Appoint(int seat) { if (Game.Appoint(seat)) ShowBadge(); }
        /// <summary>正式开局：抽完身份以前没有警长；开打以后才能吹哨；打完就收哨。</summary>
        public void Close(bool on) { Game.Closed = on; if (!on) opened = true; ShowBadge(); View.Refresh(0); }
        /// <summary>身份翻开了，给他戴上警徽。这时还没开打，不能吹哨。</summary>
        public void Unveil(int seat) { opened = true; Appoint(seat); ShowBadge(); }

        // 先读键盘，再轮到双手推进时间，这样取证的正好是玩家按下时看到的那一幕
        void Update() { Read(Keyboard.current, Mouse.current); Advance(Mathf.Min(Time.deltaTime, .1f)); }
        void LateUpdate() => View.Refresh(Time.deltaTime);

        public void Read(Keyboard k, Mouse m)
        {
            if (blocked) return; if (skip) { skip = false; return; }   // 刚关上菜单的那一下不算
            bool mine = IsMe(Game.Sheriff);
            if (Game.Phase == SheriffPhase.Watching && k != null)
            {
                if (k.fKey.wasPressedThisFrame && !Game.Hands(me).Frozen && !Game.Blow(me) && !mine && !Game.Closed) View.Nudge(Lang.T("只有警长能吹哨抓人"));
                if (!online && k.f2Key.wasPressedThisFrame && !Game.Closed && (Application.isEditor || Debug.isDebugBuild)) Appoint(mine ? Others[0] : me);   // 练习用：要回警徽，或者让给左手边那位
            }
            else if (Game.Phase == SheriffPhase.Pointing && mine)
            {
                if (m != null) { int seat = View.Pick(m.position.ReadValue()); Game.AimAt(seat); if (seat >= 0 && m.leftButton.wasPressedThisFrame) { Game.Accuse(seat); return; } }
                if (k != null) for (int i = 0; i < Others.Count && i < digits.Length; i++) if (k[digits[i]].wasPressedThisFrame || k[pad[i]].wasPressedThisFrame) { Game.Accuse(Others[i]); return; }
            }
        }

        /// <summary>抓人以外的指人，例如打出抽牌的人在选谁。给座位号，返回指着几号座位，没有是 -1。</summary>
        public System.Func<int, int> AlsoPoint;
        Vector3 Chest(int seat) => RootOf(seat).TransformPoint(new Vector3(0, 1.10f, .06f));

        public void Advance(float dt)
        {
            if (blocked && !online) return; bool auto = hands[Game.Sheriff].Performer != null; if (auto) bot.Tick(dt); Game.Step(dt); foreach (var h in hands) h.Value.StareAt(auto && h.Key == Game.Sheriff && bot.Eye >= 0 ? hands[bot.Eye].Setup.Rig.Head : null);
            bool down = Game.Phase == SheriffPhase.Passing || Game.Phase == SheriffPhase.Verdict && (Game.Left * SheriffTiming.VerdictSeconds < .30f || (Game.Fined > 0 && Game.Clock > SheriffTiming.WrongHandDown));   // 恢复行动之前先把手放下；罚摸时早点放下，两手接牌
            foreach (var h in hands) { int at = h.Key == Game.Sheriff && Game.Aim >= 0 && !down ? Game.Aim : Game.Phase == SheriffPhase.Watching && AlsoPoint != null ? AlsoPoint(h.Key) : -1; h.Value.PointAt = at >= 0 ? Chest(at) : (Vector3?)null; h.Value.Handing = Game.Phase == SheriffPhase.Passing && h.Key == Game.Sheriff && Game.Target >= 0 ? (Game.Clock, badge.Chest(h.Key).position, GiveTo(Game.Target)) : ((float, Vector3, Vector3)?)null; }
        }
    }
}
