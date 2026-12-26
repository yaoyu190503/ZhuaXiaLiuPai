using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Paws.Core;
using Paws.Flow;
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

        public IHallView View { get; private set; }
        public FlowApp App { get; private set; }
        public readonly HallWalk Me = new HallWalk();
        public IWalker Body { get; private set; }
        public Camera Camera { get; private set; }
        public HallHud Hud { get; private set; }
        public VoiceTable Voice { get; private set; }
        /// <summary>面前能用的那一处。</summary>
        public HallSpot Spot { get; private set; }
        public IEnumerable<HallFolk> Folk => folk.Values.Where(f => f.Here);
        readonly Dictionary<int, HallFolk> folk = new Dictionary<int, HallFolk>(); readonly List<Vector3> others = new List<Vector3>(); string bodyKey = "", roll = "", lang; float clock; int skip; StepSounds steps; bool testing;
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
            Hud = new HallHud(Camera, transform); Me.Put(View.Spawn(Room?.Me != null ? Room.Me.Seat : 0)); GameSettings.Changed += Settings; Settings(); Sync(); Look();
        }
        void OnDestroy() { GameSettings.Changed -= Settings; if (App != null && !testing) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } }
        void Settings() { if (Camera == null) { GameSettings.Changed -= Settings; return; } Camera.fieldOfView = GameSettings.Current.FieldOfView; if (lang == Lang.Now) return; lang = Lang.Now; View.Rewrite(); Hud.Write(); roll = ""; }

        void Update()
        {
            if (App == null) return; var k = Keyboard.current; var m = Mouse.current; var i = new HallInput(); bool use = false, mine = App.Walking && App.AtHall;
            if (mine && Application.isFocused && !testing && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; skip = 2; }   // 刚锁上那两帧，鼠标会报一大步，不算
            if (!mine) skip = 1; else if (skip > 0) skip--;
            else
            {
                if (m != null) i.Look = m.delta.ReadValue(); if (k != null) { i.Move = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)); i.Run = k.shiftKey.isPressed; use = k.eKey.wasPressedThisFrame; }
            }
            Step(i, use, Mathf.Min(Time.unscaledDeltaTime, .1f)); if (Voice != null) Voice.InputBlocked = !App.Walking;
        }
        void LateUpdate() { if (App != null) Look(); }

        /// <summary>推进一帧。截图和测试直接调用。</summary>
        public void Step(HallInput i, bool use, float dt)
        {
            clock += dt; if (Room?.Me == null) return; Sync(); others.Clear(); foreach (var f in folk.Values) if (f.Here) others.Add(f.At); Me.Step(i, View.Map, others, dt); App.Rooms.Walk(Me.Spot); Body.Step(Me.At, Me.Yaw, Me.Pitch, dt); steps.Step();
            foreach (var f in folk.Values) { if (App.Rooms.Where(f.Peer, out var at, out double time)) f.Hear(at, time, clock); f.Step(transform, clock, dt); }
            Spot = App.Walking || !App.AtHall ? HallReach.Pick(View.Spots, Me.At, Me.Forward) : null; Hud.Prompt(Spot, dt); if (use && Spot != null) App.Use(Spot.Do, Spot.Id);
        }

        /// <summary>对一遍名单：谁来了、谁走了、谁换了打扮。</summary>
        void Sync()
        {
            var r = Room; if (r?.Me == null) return; string key = HallFolk.KeyOf(r.Me); bool changed = false;
            if (key != bodyKey) { bodyKey = key; if (Body != null) Kill(Body.Root.gameObject); Body = PawsFactories.Walkers.Create(r.Me.AnimalId, transform, r.Me.Look); Body.Put(Me.At, Me.Yaw); Body.HeadLayer(HeadLayer); steps = StepSounds.Create(Body, 0); changed = true; }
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

        /// <summary>把镜头放到眼睛上，再画镜子和名字。</summary>
        public void Look()
        {
            if (Body == null) return; float bob = GameSettings.Current.ReduceShake ? 0 : Bob * Mathf.Clamp01(Body.Speed / WalkMetrics.Walk) * Mathf.Cos(Body.Steps * Mathf.PI * 4); Camera.transform.SetPositionAndRotation(Me.At + Vector3.up * (WalkMetrics.EyeHeight - bob) + Me.Forward * EyeOut, Quaternion.Euler(Me.Pitch, Me.Yaw, 0));
            View.Reflect(Camera); Hud.Show(!App.AtHall || App.Page == null); var r = Room; if (r != null) foreach (var f in Folk) Hud.Name(f.Peer, r.DisplayName(f.Player), f.At + Vector3.up * WalkMetrics.EyeHeight);
        }
    }
}
