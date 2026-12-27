using System;
using System.Linq;
using UnityEngine;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 接进来的小游戏都在这个场景里玩：按编号找到它的画面搭起来，桌面变了就告诉它，它要做什么就转给房主那边的裁判。
    /// 语音、Esc 菜单、积分板、等人、名次、回大堂都由这边管。小游戏的画面出错也只影响这一桌，写进日志，不会让整个游戏停掉。
    /// </summary>
    public sealed class PartyScene : MonoBehaviour
    {
        public IPartyRoom Room { get; private set; } public PartySetup Setup { get; private set; } public PartyCurtain Curtain { get; private set; } public VoiceTable Voice { get; private set; }
        /// <summary>画面出过错。第一次的原因写在日志里。</summary>
        public string Failed { get; private set; }
        FlowApp app; bool dirty, blocked;

        void Start()
        {
            var a = FlowRunner.Ensure(); if (a.PartyGone) { a.AttachParty(); return; } if (!a.PartyWanted) return;   // 场景还没载入完就收桌了，不用搭
            Build(a, TableSession.Current); a.AttachParty(); a.Rooms.PartyReady();
        }
        /// <summary>搭起来。截图和测试也从这里进。</summary>
        public void Build(FlowApp a, TableSession s)
        {
            app = a; Setup = PartySetup.For(transform, s); Setup.Do = (act, n) => { if (!blocked || act == PartyHost.Smoke && n == 0) app.Rooms.PlayParty(act, n); }; Setup.Punch = who => app.Rooms.Punch(who); Setup.Say = text => app.Toast(text, 1.6f); app.Rooms.Punched += Struck; if (Application.isPlaying) foreach (var p in s.Players) PawsFactories.Characters.Warm(p.AnimalId, p.Look);
            Try(() => { var m = PartyRooms.Find(s.Game); if (m == null) throw new Exception("没有找到编号是 " + s.Game + " 的 IPartyMaker"); Room = m.Build(Setup); if (Room?.Eyes?.Camera == null) throw new Exception("画面没有给出镜头 Eyes"); }); var eye = Failed == null ? Room.Eyes.Camera : Spare(); Curtain = new PartyCurtain(transform, eye, Setup, () => app.Rooms.CloseParty(), app.Rooms.Room);
            if (Failed == null) Try(() => Voice = VoiceTable.Create(transform, s, Room.Rigs.ToList(), Setup.People.ToList(), Room.Eyes, PawsFactories.Voice)); app.Rooms.PartyMoved += Moved; Moved(); Deal();
        }
        void OnDestroy() { if (app == null) return; app.Rooms.PartyMoved -= Moved; app.Rooms.Punched -= Struck; }
        void Struck(int from, int to) { if (Failed == null) Try(() => Setup.Punches(from, to)); }
        void Moved() => dirty = true;
        void Deal() { if (!dirty) return; dirty = false; var now = app.Rooms.Party; if (now == null) return; if (now.Unread != null) Fail(now.Unread); if (Failed == null && now.Table != null) Try(() => Room.Show(now)); Curtain.Show(now, Failed != null); }

        void Update() { if (app != null) Step(Mathf.Min(Time.unscaledDeltaTime, .1f), app.Page != null || app.DialogOpen); }
        /// <summary>推进一帧。</summary>
        public void Step(float dt, bool menu = false)
        {
            if (menu != blocked) { blocked = menu; if (Failed == null) Try(() => Room.InputBlocked = menu); if (Voice != null) Voice.InputBlocked = menu; } Deal(); if (Failed == null) Try(() => Room.Step(dt)); if (app.Rooms.Party != null) Curtain.Step(app.Rooms.Party, dt, app.Page == null);
        }
        void Try(Action f) { try { f(); } catch (Exception e) { Fail(e.ToString()); } }
        void Fail(string why) { if (Failed != null) return; Failed = why; dirty = true; Debug.LogError("小游戏 " + Setup.Session.Game + " 的画面出错了：" + why); }
        /// <summary>画面没搭起来时用的镜头，免得整个窗口是黑的、也没有声音。</summary>
        Camera Spare() { var c = new GameObject("Spare Camera") { tag = "MainCamera" }.AddComponent<Camera>(); c.transform.SetParent(transform, false); c.gameObject.AddComponent<AudioListener>(); c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Paws.World.WorldTuning.Ink; return c; }
    }
}
