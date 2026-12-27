using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Paws.Core;
using Paws.Flow;
using Paws.Party;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 大堂场景：房间里的人都在这里走动。本人是第一人称，低头看得到自己的身子和脚，照镜子看得到脸。
    /// 走到跟前按 E 用东西；谁都可以挑个游戏叫大家坐下，数完一起去牌桌，打完再回来。
    /// </summary>
    public sealed class HallScene : MonoBehaviour
    {
        // ---- 可调 ----
        /// <summary>自己的头放在这一层：自己的镜头不拍，镜子拍得到。</summary>
        const int HeadLayer = 8;
        /// <summary>眼睛在身子中线前面多少；走路时镜头上下晃多少（米），“减少晃动”时不晃。</summary>
        const float EyeOut = .07f, Bob = .011f;
        /// <summary>站着时走到多近才揍得到（米），看得多准才算看着他；坐在牌桌边时一桌人都够得着。</summary>
        const float Reach = 2.4f, Loose = 1.35f, TableReach = 5;
        /// <summary>坐在牌桌边时往前凑多少、抬高多少（米），视野放宽多少度：牌看得清，也看得到庄家的脸。</summary>
        const float LeanIn = .02f, LeanUp = .09f, Wider = 8;

        public IHallView View { get; private set; }
        public FlowApp App { get; private set; }
        public readonly HallWalk Me = new HallWalk();
        public IWalker Body { get; private set; }
        public Camera Camera { get; private set; }
        public HallHud Hud { get; private set; }
        /// <summary>二十一点：桌上演的，和屏幕上写的。</summary>
        public TwentyDesk Desk { get; private set; } public TwentyHud Table { get; private set; }
        public VoiceTable Voice { get; private set; }
        /// <summary>面前能用的那一处。</summary>
        public HallSpot Spot { get; private set; }
        /// <summary>按空格会坐到哪里。</summary>
        public HallSeat Near { get; private set; }
        public IEnumerable<HallFolk> Folk => folk.Values.Where(f => f.Here);
        readonly Dictionary<int, HallFolk> folk = new Dictionary<int, HallFolk>(); readonly List<Vector3> others = new List<Vector3>(); string bodyKey = "", roll = "", lang; float clock; int skip; StepSounds steps; bool testing;
        /// <summary>自己手上的烟。</summary>
        public HallSmoke Smoke { get; private set; }
        /// <summary>互相揍人。</summary>
        public Brawl Fight { get; private set; } Vector2 jolt; float jolted = 9;
        RoomState Room => App.Rooms.Room;

        void Start()
        {
            var a = FlowRunner.Ensure(); if (!a.HallWanted) return;   // 场景还没载入完就开局了，不用搭
            testing = System.Environment.GetCommandLineArgs().Any(x => x.EndsWith("SelfTest") || x.EndsWith("Smoke"));
#if UNITY_EDITOR
            if (a.Rooms.Room == null) a.Rooms.Create(a.Me.Name, a.Me.AnimalId, RoomState.MaxPlayers, RoomAccess.Code, null, a.Me.Look);   // 在编辑器里直接打开这个场景
#endif
            Build(a); a.AttachHall(); if (a.Rooms.IsOnline && Room != null && Room.Players.Count == 1) a.Toast(Lang.T("按 Tab 看房间码，发给朋友就能进来"), 7);
        }

        public void Build(FlowApp a)
        {
            App = a; lang = Lang.Now; View = PawsFactories.Hall(transform); RenderSettings.ambientSkyColor = Paws.World.HallTone.Sky; RenderSettings.ambientEquatorColor = Paws.World.HallTone.Middle; RenderSettings.ambientGroundColor = Paws.World.HallTone.Ground;
            var g = new GameObject("Hall Camera") { tag = "MainCamera" }; g.transform.SetParent(transform, false); Camera = g.AddComponent<Camera>(); g.AddComponent<AudioListener>(); Camera.nearClipPlane = .03f; Camera.farClipPlane = 40; Camera.clearFlags = CameraClearFlags.SolidColor; Camera.backgroundColor = Paws.World.WorldTuning.Ink; Camera.cullingMask &= ~(1 << HeadLayer);
            Hud = new HallHud(Camera, transform); Desk = new TwentyDesk(View.Table21, id => Room?.Players.FirstOrDefault(p => p.Peer == id), BodyOf); Table = new TwentyHud(Hud, Camera, App.Rooms) { Leave = Rise }; Table.Clicked += Desk.Click; App.Rooms.Dealt += Redeal; dealt = true; Fight = new Brawl(transform, () => Camera) { Tell = App.Rooms.Punch }; Fight.Landed += Struck; App.Rooms.Punched += Fight.Punch; Me.Put(View.Spawn(Room?.Me != null ? Room.Me.Seat : 0)); GameSettings.Changed += Settings; Settings(); Sync(); Look();
        }
        void OnDestroy() { GameSettings.Changed -= Settings; Smoke?.Dispose(); foreach (var f in folk.Values) f.Remove(); if (App != null) App.Rooms.Dealt -= Redeal; if (App != null && Fight != null) App.Rooms.Punched -= Fight.Punch; if (App != null && !testing) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } }
        void Settings() { if (Camera == null) { GameSettings.Changed -= Settings; return; } Camera.fieldOfView = GameSettings.Current.FieldOfView; if (lang == Lang.Now) return; lang = Lang.Now; View.Rewrite(); Hud.Write(); roll = ""; dealt = true; }

        void Update()
        {
            if (App == null) return; var k = Keyboard.current; var m = Mouse.current; var i = new HallInput(); bool use = false, mine = App.Walking && App.AtHall;
            if (mine && Me.AtTable) { if (Cursor.lockState != CursorLockMode.None && !testing) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } }   // 坐在牌桌边要用鼠标点按钮
            else if (mine && Application.isFocused && !testing && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; skip = 2; }   // 刚锁上那两帧，鼠标会报一大步，不算
            if (!mine) skip = 1; else if (skip > 0) skip--;
            else
            {
                if (m != null && Me.AtTable) { var p = m.position.ReadValue(); i.Aim = new Vector2(p.x / Screen.width * 2 - 1, p.y / Screen.height * 2 - 1); } else if (m != null) i.Look = m.delta.ReadValue(); if (k != null) { i.Move = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)); i.Run = k.shiftKey.isPressed; use = k.eKey.wasPressedThisFrame; i.Space = k.spaceKey.wasPressedThisFrame; if (Me.AtTable) Typed(k); }
                i.Punch = m != null && m.rightButton.wasPressedThisFrame;
            }
            i.Smoke = mine && k != null && k.qKey.isPressed; Step(i, use, Mathf.Min(Time.unscaledDeltaTime, .1f)); if (Voice != null) Voice.InputBlocked = !App.Walking;
        }
        void LateUpdate() { if (App != null) Look(); }

        /// <summary>推进一帧。截图和测试直接调用。</summary>
        public void Step(HallInput i, bool use, float dt)
        {
            clock += dt; if (Room?.Me == null) return; Sync(); others.Clear(); foreach (var f in folk.Values) if (f.Here && f.Seat == null) others.Add(f.At); if (Chairs(i, dt)) i.Space = false; Me.Smoking = i.Smoke; Me.Step(i, View.Map, others, dt); App.Rooms.Walk(Me.Spot); Body.Seat = Me.Seat; Body.Smoking = Me.Smoking; Body.Step(Me.At, Me.Yaw, Me.Pitch, dt); steps.Step();
            foreach (var f in folk.Values) { if (App.Rooms.Where(f.Peer, out var at, out double time)) f.Hear(at, time, clock); f.Step(transform, clock, dt, View.Seats); }
            Swing(i, dt); Smoke.Step(dt); foreach (var f in folk.Values) f.Puff(dt);
            bool free = App.Walking || !App.AtHall; Spot = free && Me.Seat == null ? HallReach.Pick(View.Spots, Me.At, Me.Forward) : null; Near = free && Me.Seat == null ? HallReach.Sit(View.Seats, Me.At, Me.Forward, Taken) : null; Hud.Prompt(Spot, dt); Hud.Sit(free ? Near : null, free ? Me.Seat : null, dt); if (dealt) { dealt = false; Desk.Show(App.Rooms.Twenty, Room.Me.Peer); } Desk.Step(dt, Me.At); if (use && Spot != null) App.Use(Spot.Do, Spot.Id);
        }

        // ---- 互相揍人 ----
        /// <summary>右键：站着就揍跟前正看着的那位，坐在牌桌边就揍鼠标指着的那位。</summary>
        void Swing(HallInput i, float dt)
        {
            int me = Room.Me.Peer; Fight.Me = me; Fight.Put(me, Body.Rig, true); foreach (var f in folk.Values) if (f.Here) Fight.Put(f.Peer, f.Walker.Rig, true); Fight.Keep(id => id == me || folk.TryGetValue(id, out var f) && f.Here);
            if (i.Punch)
            {
                int who = Me.AtTable ? Fight.At((i.Aim + Vector2.one) * .5f, TableReach) : Fight.At(Vector2.one * .5f, Reach, Loose);
                if (who >= 0) Fight.Punch(me, who); else App.Toast(!Folk.Any() ? Lang.T("大堂里还没有别人") : Me.AtTable ? Lang.T("把鼠标移到一位玩家身上，再按右键") : Lang.T("走近一点，看着对方再按右键"), 2);
            }
            jolted += dt; Fight.Step(dt);
        }
        void Struck(int from, int to, int side) { if (to != Fight.Me) return; jolt = Brawl.Jolt(side) * (GameSettings.Current.ReduceShake ? .2f : 1); jolted = 0; var p = Room?.Players.FirstOrDefault(x => x.Peer == from); if (p != null) App.Toast(Lang.F("{0} 揍了你一拳", Room.DisplayName(p)), 1.6f); }

        // ---- 坐下 ----
        /// <summary>请求坐下以后，房主多久没答应就算没坐成（秒）。</summary>
        const float Patience = 1.5f;
        float satFor, asked = -9, rose = -9; bool dealt; TwentyTable Game => App.Rooms.Twenty; void Redeal() => dealt = true;
        IWalker BodyOf(int peer) => Room?.Me != null && peer == Room.Me.Peer ? Body : folk.TryGetValue(peer, out var f) ? f.Walker : null;
        static bool At21(HallSeat s) => s != null && s.Game == GameCatalog.Blackjack;
        /// <summary>这个位子有没有别人。二十一点的吧凳照房主那边的名单算：人走了、那手牌还没打完的也算占着。</summary>
        public bool Taken(HallSeat s)
        {
            if (At21(s)) { int me = Room.Me.Peer; var c = Game.Seats[s.Chair]; if (!c.Empty && c.Peer != me) return true; foreach (var x in Game.Seats) if (x != c && x.Peer == me && x.Gone) return true; }
            foreach (var f in folk.Values) if (f.Seat == s) return true; return false;
        }
        /// <summary>管坐下和站起来。空格在这里用掉了就返回 true，没用掉的拿去跳。</summary>
        bool Chairs(HallInput i, float dt)
        {
            int chair = Game.ChairOf(Room.Me.Peer);
            if (chair >= 0 && clock - rose > Patience && !(At21(Me.Seat) && Me.Seat.Chair == chair)) { var to = View.Seats.First(s => At21(s) && s.Chair == chair); if ((to.At - Me.At).sqrMagnitude > 6) Me.Put(new Pose(to.At, Quaternion.Euler(0, to.Yaw, 0))); Me.Sit(to); satFor = 0; asked = clock; }   // 有人叫大家来玩，房主替我排好了位子
            if (Me.Seat == null) { satFor = 0; if (!i.Space || Near == null || !Me.Grounded) return false; if (At21(Near) && Chips.Broke(Room.Me)) { App.Toast(Lang.T("筹码不够下注了。按 Tab 请朋友送，去筹码柜台算题，或者去赢一局爪下留牌"), 6); return true; } Me.Sit(Near); if (At21(Near)) { asked = clock; rose = -9; App.Rooms.Play(TwentyAct.Sit, Near.Chair); } return true; }
            satFor += dt; if (i.Space || !Me.AtTable && satFor > .5f && i.Move.sqrMagnitude > .25f) { Rise(); return true; }   // 平常的椅子，一走就起来；牌桌边只认空格，免得碰到键就下了桌
            if (At21(Me.Seat)) { if (chair < 0 && clock - asked > Patience) { bool lost = Taken(Me.Seat); Me.Stand(); if (lost) App.Toast(Lang.T("这个位子有人了")); } return true; }
            foreach (var f in folk.Values) if (f.Seat == Me.Seat && f.Peer < Room.Me.Peer) { Me.Stand(); App.Toast(Lang.T("这个位子有人了")); break; }   // 两个人同时坐一处，后来的让开
            return true;
        }
        /// <summary>站起来。在牌桌边就跟房主说一声，没打完的那手自动停牌。</summary>
        public void Rise() { if (Me.Seat == null) return; if (At21(Me.Seat)) { rose = clock; App.Rooms.Play(TwentyAct.Rise); } Me.Stand(); }
        static readonly (Key Key, char Say)[] typed = { (Key.Digit1, '1'), (Key.Digit2, '2'), (Key.Digit3, '3'), (Key.Digit4, '4'), (Key.Numpad1, '1'), (Key.Numpad2, '2'), (Key.Numpad3, '3'), (Key.Numpad4, '4'), (Key.C, 'C'), (Key.V, 'V'), (Key.E, 'E'), (Key.R, 'R') };
        void Typed(Keyboard k) { foreach (var x in typed) if (k[x.Key].wasPressedThisFrame) { Table.Press(x.Say); return; } }

        /// <summary>对一遍名单：谁来了、谁走了、谁换了打扮。</summary>
        void Sync()
        {
            var r = Room; if (r?.Me == null) return; string key = HallFolk.KeyOf(r.Me); bool changed = false;
            if (key != bodyKey) { bodyKey = key; if (Body != null) Kill(Body.Root.gameObject); Body = PawsFactories.Walkers.Create(r.Me.AnimalId, transform, r.Me.Look); Body.Seat = Me.Seat; Body.Put(Me.At, Me.Yaw); Body.HeadLayer(HeadLayer); steps = StepSounds.Create(Body, 0); Smoke?.Dispose(); Smoke = new HallSmoke(transform, Body, true); changed = true; }
            foreach (int id in folk.Keys.ToList()) { var f = folk[id]; var p = r.Players.FirstOrDefault(x => x.Peer == id && !x.IsLocal); if (p != null && HallFolk.KeyOf(p) == f.Key && App.Rooms.Where(id, out _, out _)) { f.Player = p; continue; } f.Remove(); folk.Remove(id); Hud.Forget(id); changed = true; }
            foreach (var p in r.Players) if (!p.IsLocal && !folk.ContainsKey(p.Peer) && App.Rooms.Where(p.Peer, out var at, out double time)) { var f = folk[p.Peer] = new HallFolk(p); f.Hear(at, time, clock); }
            string now = string.Join(",", folk.Values.Where(f => f.Here).Select(f => f.Peer + ":" + f.Player.Seat + r.DisplayName(f.Player) + f.Key)) + "|" + r.Me.Seat + r.Me.Name; if (changed || now != roll) { roll = now; Talk(); }
        }
        static void Kill(GameObject g) { if (Application.isPlaying) Destroy(g); else DestroyImmediate(g); }

        /// <summary>语音：和牌桌上同一套，各人的声音从各人嘴边出来。名单一变就重新接一遍。</summary>
        void Talk()
        {
            var old = Voice; var r = Room; var rigs = new List<ICharacterRig> { Body.Rig }; var who = new List<SeatPlayer> { r.Me }; foreach (var f in Folk) { rigs.Add(f.Walker.Rig); who.Add(f.Player); }
            var speak = old != null ? old.Speakers.Values.ToList() : null; Voice = VoiceTable.Create(transform, new TableSession { SeatCount = r.SeatCount, LocalSeat = r.Me.Seat, Players = who, Wire = App.Rooms as ITableWire }, rigs, who, new Eyes { Camera = Camera }, PawsFactories.Voice, seat => { var p = who.First(x => x.Seat == seat); return r.DisplayName(p); });
            if (old != null) { foreach (var s in speak) if (s != null) Kill(s.gameObject); Kill(old.gameObject); }
        }
        sealed class Eyes : ISeatCamera { public Camera Camera { get; set; } public bool InputBlocked { get; set; } public void SitAt(ICharacterRig rig) { } }

        Quaternion Jolted { get { float k = Brawl.Sway(jolted); return k == 0 ? Quaternion.identity : Quaternion.Euler(-jolt.y * k, jolt.x * k, -jolt.x * k * .5f); } }
        /// <summary>把镜头放到眼睛上，再画镜子和名字。</summary>
        public void Look()
        {
            if (Body == null) return; float lean = Me.AtTable ? Body.Sat : 0; Camera.fieldOfView = GameSettings.Current.FieldOfView + Wider * lean; float bob = GameSettings.Current.ReduceShake ? 0 : Bob * Mathf.Clamp01(Body.Speed / WalkMetrics.Walk) * Mathf.Cos(Body.Steps * Mathf.PI * 4); Camera.transform.SetPositionAndRotation(Me.At + Vector3.up * (WalkMetrics.EyeHeight - bob - Body.Lower - (GameSettings.Current.ReduceShake ? 0 : Body.Dip) + LeanUp * lean) + Me.Forward * EyeOut + (Me.Seat != null ? Me.Seat.Forward : Vector3.zero) * (LeanIn * lean), Quaternion.Euler(Me.Pitch, Me.Yaw, 0) * Jolted);
            View.Reflect(Camera); Hud.Show(!App.AtHall || App.Page == null); App.ToastUp = Me.AtTable; if (Room?.Me != null) Table.Step(At21(Me.Seat), Desk, Folk.Select(x => x.At), Time.deltaTime); var r = Room; if (r != null) foreach (var f in Folk) Hud.Name(f.Peer, r.DisplayName(f.Player) + (At21(f.Seat) ? "　" + Chips.Say(f.Player.Chips) + (f.Player.Debt > 0 ? Lang.F("（欠 {0}）", Chips.Say(f.Player.Debt)) : "") : ""), f.At + Vector3.up * (WalkMetrics.EyeHeight - f.Walker.Lower));
        }
    }
}
