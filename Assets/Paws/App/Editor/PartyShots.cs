using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.App.Shots;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.App.Editor
{
    /// <summary>
    /// 接进来的小游戏的截图，每个小游戏都能拍：PAWS_PARTY=编号 bash tools/unity.sh . shots "party_"。不写就拍样品。
    /// 我的那几步也由它自己的电脑补位来想，一直打到想拍的那一刻。
    /// </summary>
    static class PartyShots
    {
        const float Dt = 1f / 30; static FlowApp app; static PartyScene scene; static LocalRoomService Rooms => (LocalRoomService)app.Rooms;
        static string Game { get { PartyGames.Samples = true; string id = Environment.GetEnvironmentVariable("PAWS_PARTY"); return string.IsNullOrEmpty(id) ? "sample" : id; } } static PartyRules Rules => PartyGames.Find(Game) ?? throw new Exception("没有这个小游戏：" + Game);

        /// <summary>seats 个座位，其中 friends 位是朋友，别的是电脑。画面搭好就停。0 是最多坐几个。</summary>
        static Camera Make(int seats = 0, int friends = 2, string place = "hotel", bool ready = true)
        {
            var g = Rules; seats = seats == 0 ? g.Max : Mathf.Clamp(seats, g.Min, g.Max); friends = Mathf.Min(friends, seats - 1); PawsBootstrap.Register(); var canvas = FlowRunner.MakeCanvas(null); string dir = Path.Combine(Path.GetTempPath(), "paws_shot"); if (Directory.Exists(dir)) Directory.Delete(dir, true);
            app = new FlowApp(canvas, new FlowStore(dir) { FirstLanguage = Lang.Now }, new LocalRoomService(7)) { LoadScene = _ => { } }; app.Me.Name = "狐狸不吃葱"; app.Me.AnimalId = "fox"; app.Me.Done = true; app.Rooms.Create(app.Me.Name, "fox", 6, RoomAccess.Code, null, app.Me.Look); for (float t = 0; t < 40 && (app.Rooms.Room == null || app.Rooms.Room.Players.Count < friends + 1); t += .1f) app.Tick(.1f);
            var r = app.Rooms.Call(Game, place, seats, true); if (!r.Ok) throw new Exception(r.Reason); for (float t = 0; t < 9 && app.Rooms.Party == null; t += .05f) app.Tick(.05f); scene = new GameObject("Party").AddComponent<PartyScene>(); scene.Build(app, TableSession.Current); app.AttachParty(); GameSettings.Current.ReduceShake = false; if (ready) app.Rooms.PartyReady();
            var eye = scene.Room.Eyes.Camera; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = eye; canvas.planeDistance = .05f; canvas.sortingOrder = 50; canvas.scaleFactor = .8f; foreach (var k in scene.GetComponentsInChildren<CanvasScaler>(true)) { k.enabled = false; k.GetComponent<Canvas>().scaleFactor = .8f; } eye.aspect = 16f / 9; Run(.1f); return eye;
        }
        static bool Mine { get { var p = Rooms.Party; return p?.Table != null && p.Stage == PartyStage.Play && Rules.Think(p.Table, Rooms.Room.Me.Peer) != null; } }
        /// <summary>跑 s 秒；until 成立就提前停。auto：轮到我时替我做。</summary>
        static void Run(float s, Func<bool> until = null, bool auto = true)
        {
            float thought = 0; for (float t = 0; t < s && !(until?.Invoke() ?? false); t += Dt) { app.Tick(Dt); if (auto && until != null) { if (!Mine) thought = 0; else if ((thought += Dt) > 1) { var a = Rules.Think(Rooms.Party.Table, Rooms.Room.Me.Peer).Value; app.Rooms.PlayParty(a.Act, a.N); thought = 0; } } scene.Step(Dt, app.Page != null); } Canvas.ForceUpdateCanvases();
        }
        static Camera After(Camera c, float s, Func<bool> until, float more = .8f) { Run(s, until); Run(more); return c; }

        [PawsShot("party_a_wait")] static Camera A() { var c = Make(0, 2, "hotel", false); Run(.4f); return c; }
        [PawsShot("party_b_start")] static Camera B() { var c = Make(); Run(2.6f, () => false); return c; }
        [PawsShot("party_c_mine")] static Camera C() => After(Make(4), 120, () => Mine);
        [PawsShot("party_c_mine_two")] static Camera C2() => After(Make(2, 0, "train"), 120, () => Mine);
        [PawsShot("party_c_mine_six")] static Camera C6() => After(Make(6, 3, "diner"), 120, () => Mine);
        [PawsShot("party_d_14s")] static Camera D() { var c = Make(5, 2, "terrace"); Run(14, () => false); return c; }
        [PawsShot("party_d_33s")] static Camera D2() { var c = Make(5, 2, "terrace"); Run(33, () => Rooms.Party == null || Rooms.Party.Stage == PartyStage.Done); return c; }
        [PawsShot("party_e_rank")] static Camera E() => After(Make(5), 1800, () => Rooms.Party.Stage == PartyStage.Done);
        [PawsShot("party_f_menu")] static Camera F() { var c = After(Make(4), 60, () => Mine); app.Escape(); Run(.2f); return c; }
        /// <summary>互相揍人：我揍斜对面那位、别人揍别人、别人揍我。</summary>
        static Camera Punching(int from, int to, float t) { var c = After(Make(5), 60, () => Mine, 2); var room = (Paws.Party.PartyRoom)scene.Room; var all = scene.Setup.People.OrderBy(p => (p.Seat - scene.Setup.Me.Seat + 5) % 5).ToList(); room.Fight.Punch(all[from].Peer, all[to].Peer); Run(t); return c; }
        [PawsShot("party_i_punch")] static Camera I1() => Punching(0, 2, .27f);
        [PawsShot("party_i_punch_after")] static Camera I2() => Punching(0, 3, 1.2f);
        [PawsShot("party_i_others")] static Camera I3() => Punching(2, 3, .27f);
        [PawsShot("party_i_punched")] static Camera I4() => Punching(2, 0, .27f);
        [PawsShot("party_g_page")] static Camera G() { string id = Game; return HallSceneShots.Make(2, new Vector3(0, 0, -4.7f), 0, 0, "fox", a => a.Show(new GamePage(id)), 1); }
        [PawsShot("party_g_call")] static Camera G2() { string id = Game; return HallSceneShots.Make(3, new Vector3(3.2f, 0, -3.1f), 40, 8, "fox", a => a.Rooms.Call(id, "terrace", 6, true), .9f); }
        [PawsShot("party_h_stand")] static Camera H() { string _ = Game; return HallSceneShots.Make(0, new Vector3(2.9f, 0, -2.65f), 38, 12, "fox", null, 1); }
        [PawsShot("party_h_board")] static Camera H2() { string _ = Game; return HallSceneShots.Make(0, new Vector3(-.95f, 0, -4.35f), 8, 0, "fox", null, 1); }
        [PawsShot("party_k_broken")] static Camera K() { var c = Make(4); Run(3); scene.Curtain.Show(new PartyState { Stage = PartyStage.Done, Left = 5, Broken = true }, false); return c; }
        [PawsShot("party_k_lame")] static Camera K2() { var c = Make(4); Run(3); scene.Curtain.Show(new PartyState { Stage = PartyStage.Play }, true); return c; }
        /// <summary>手里拿很多张时看不看得清：我 mine 张，别人也拿着。只看牌扇，和哪个小游戏没关系。</summary>
        static Camera Fan(int mine) { var c = Make(4); Run(2); var r = (Paws.Party.PartyRoom)scene.Room; var l = Enumerable.Range(0, mine).Select(i => i * 7 % 52).ToList(); foreach (var p in scene.Setup.People) r.Body(p.Peer).Hold(p == scene.Setup.Me ? l : l.Select(_ => Poker.Hidden).ToList()); for (float t = 0; t < 1.5f; t += Dt) scene.Room.Step(Dt); r.Bar.Set("", true, new Paws.Party.PartyButton('1', "1", 1), new Paws.Party.PartyButton('2', "2", 1)); Canvas.ForceUpdateCanvases(); return c; }
        [PawsShot("party_t_fan2")] static Camera T2() => Fan(2);
        [PawsShot("party_t_fan5")] static Camera T5() => Fan(5);
        [PawsShot("party_t_fan13")] static Camera T13() => Fan(13);
        /// <summary>样品翻牌比大小的那一刻。</summary>
        [PawsShot("party_s_show")] static Camera S() { var c = Make(4, 2, "hotel"); if (Game != "sample") return c; Run(90, () => { var w = new WireWriter(); Rooms.Party.Table.Write(w, 0); return w.Data[0] == 2; }); Run(1.2f); return c; }
    }
}
