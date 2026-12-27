using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.App.Editor
{
    /// <summary>大堂实景的截图：第一人称、提示、名字、开着的页面。手动推进时间摆拍。</summary>
    static class HallSceneShots
    {
        const float Dt = 1f / 30; static HallScene hall; static FlowApp app; internal static HallScene Hall => hall; internal static FlowApp App => app;

        /// <summary>开好房间，等 friends 位进来，站到 at，看着 yaw、pitch。</summary>
        internal static Camera Make(int friends, Vector3 at, float yaw, float pitch = 0, string animal = "fox", Action<FlowApp> then = null, float after = 5.5f)
        {
            PawsBootstrap.Register(); var canvas = FlowRunner.MakeCanvas(null); string dir = Path.Combine(Path.GetTempPath(), "paws_shot"); if (Directory.Exists(dir)) Directory.Delete(dir, true);
            app = new FlowApp(canvas, new FlowStore(dir) { FirstLanguage = Lang.Now }, new LocalRoomService(7)) { LoadScene = _ => { } }; app.Me.Name = "狐狸不吃葱"; app.Me.AnimalId = animal; app.Me.Done = true;
            app.Rooms.Create(app.Me.Name, animal, 6, RoomAccess.Code, null, app.Me.Look); app.Rooms.Tick(.5f); hall = new GameObject("Hall").AddComponent<HallScene>(); hall.Build(app); app.AttachHall(); GameSettings.Current.ReduceShake = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = hall.Camera; canvas.planeDistance = .05f; canvas.sortingOrder = 50; canvas.scaleFactor = .8f; hall.Hud.Canvas.GetComponent<UnityEngine.UI.CanvasScaler>().enabled = false; hall.Hud.Canvas.scaleFactor = .8f; hall.Voice.enabled = true; hall.Camera.aspect = 16f / 9; hall.Me.Put(new Pose(at, Quaternion.Euler(0, yaw, 0))); hall.Me.Pitch = pitch;
            for (float t = 0; t < 40 && app.Rooms.Room.Players.Count < friends + 1; t += Dt) Run(Dt); then?.Invoke(app); Run(after); hall.Body.Put(hall.Me.At, hall.Me.Yaw); Run(Dt); return hall.Camera;
        }
        internal static void Run(float s, HallInput i = default) { for (int n = Mathf.Max(1, Mathf.RoundToInt(s / Dt)); n > 0; n--) { app.Tick(Dt); hall.Step(i, false, Dt); hall.Look(); } ((Paws.World.HallView)hall.View).ReflectNow(hall.Camera); Canvas.ForceUpdateCanvases(); hall.Look(); }

        [PawsShot("hallui_a_enter")] static Camera A() => Make(3, new Vector3(0, 0, -4.7f), 0);
        [PawsShot("hallui_a_alone")] static Camera A2() => Make(0, new Vector3(-.95f, 0, -4.35f), 8);
        [PawsShot("hallui_b_big")] static Camera B() => Make(2, new Vector3(-3.0f, 0, -.75f), -32, 16);
        [PawsShot("hallui_b_gate")] static Camera B2() => Make(0, new Vector3(-1.85f, 0, 4.75f), 0);
        [PawsShot("hallui_b_lounge")] static Camera B3() => Make(4, new Vector3(-2.2f, 0, -3.0f), -48, 6);
        [PawsShot("hallui_b_shop")] static Camera B4() => Make(0, new Vector3(5.2f, 0, 2.75f), 90);
        [PawsShot("hallui_c_mirror")] static Camera C() => Make(0, new Vector3(-3.95f, 0, -4.2f), 180, 3);
        [PawsShot("hallui_c_mirror_panda")] static Camera C2() => Make(1, new Vector3(-3.8f, 0, -4.5f), 184, 8, "panda");
        [PawsShot("hallui_d_down")] static Camera D() => Make(0, new Vector3(0, 0, -2.6f), 0, 62);
        [PawsShot("hallui_d_walk")] static Camera D2() { Make(0, new Vector3(0, 0, -4.7f), 0, 42); Run(.5f, new HallInput { Move = Vector2.up }); return hall.Camera; }
        [PawsShot("hallui_e_games")] static Camera E() => Make(3, new Vector3(0, 0, -4.7f), 0, 0, "fox", a => a.Show(new GamePage()));
        [PawsShot("hallui_e_call")] static Camera E2() => Make(3, new Vector3(0, 0, -4.7f), 0, 0, "fox", a => a.Rooms.Call(GameCatalog.Paws, "terrace", 6, true), .9f);
        [PawsShot("hallui_e_shop")] static Camera E3() => Make(0, new Vector3(5.2f, 0, 2.75f), 90, 0, "fox", a => a.Use(HallDo.Shop, ""));
        [PawsShot("hallui_e_menu")] static Camera E4() => Make(2, new Vector3(0, 0, -4.7f), 0, 0, "fox", a => a.Show(new HallMenuPage()));
        static Camera Smoking(Camera c, float wait) { Run(wait, new HallInput { Smoke = true }); return c; }
        [PawsShot("hallui_f_smoke_mouth")] static Camera S1() => Smoking(Make(0, new Vector3(0, 0, -4.7f), 0), 1.4f);
        [PawsShot("hallui_f_smoke_blow")] static Camera S2() => Smoking(Make(0, new Vector3(0, 0, -4.7f), 0), 2.8f);
        [PawsShot("hallui_f_smoke_down")] static Camera S3() => Smoking(Make(0, new Vector3(0, 0, -4.7f), 0, 38), 3.4f);
        [PawsShot("hallui_f_smoke_mirror")] static Camera S4() => Smoking(Make(0, new Vector3(-3.95f, 0, -4.2f), 180, 3), 2.7f);
        [PawsShot("hallui_f_jump_mirror")] static Camera S5() { Make(0, new Vector3(-3.95f, 0, -3.9f), 180, 3); hall.Step(new HallInput { Space = true }, false, Dt); Run(.27f); return hall.Camera; }
        /// <summary>朋友在我面前抽烟、跳。</summary>
        [PawsShot("hallui_f_friends")] static Camera S6()
        {
            Make(0, new Vector3(0, 0, -4.7f), 0); (string Id, float X, float Z, float Yaw, bool Smoke, float High)[] all = { ("cat", -.95f, -2.5f, 150, true, 0), ("bear", -.05f, -2.1f, 185, false, .4f), ("panda", .85f, -2.6f, 215, true, 0) }; foreach (var a in all) { var w = PawsFactories.Walkers.Create(a.Id, hall.transform); w.Put(new Vector3(a.X, 0, a.Z), a.Yaw); w.Smoking = a.Smoke; var s = new HallSmoke(hall.transform, w, false); float hold = a.X < 0 ? 2.75f : 1.5f; for (float t = 0; t < hold; t += Dt) { float up = a.High > 0 ? Mathf.Max(0, a.High * Mathf.Sin((t - hold + .26f) * 6)) : 0; w.Step(new Vector3(a.X, t > hold - .26f ? up : 0, a.Z), a.Yaw, 0, Dt); s.Step(Dt); } } Run(Dt); return hall.Camera;
        }
        /// <summary>放在说明里的图：不带角上的小条和消息。</summary>
        internal static Camera Poster(Camera c, bool hud = false) { app.TopLayer.gameObject.SetActive(false); hall.Hud.Canvas.enabled = hud; hall.Voice.gameObject.SetActive(false); return c; }
        /// <summary>互相揍人：一位朋友站在跟前，我出拳 t 秒以后；me 是他揍我。</summary>
        static Camera Punching(float t, bool me = false, float pitch = 0)
        {
            Make(3, new Vector3(0, 0, -4.7f), 0); for (int i = 0; i < 90 && !hall.Folk.Any(f => f.Seat == null); i++) Run(1); var f = hall.Folk.First(x => x.Seat == null); for (int i = 0; i < 36; i++) { var d = Quaternion.Euler(0, 180 + i * 10, 0) * Vector3.forward; if (hall.View.Map.Room(f.At + d * 1.25f) < .3f) continue; hall.Me.Put(new Pose(f.At + d * 1.25f, Quaternion.LookRotation(-d))); break; }
            hall.Me.Pitch = pitch; Run(.2f); if (me) hall.Fight.Punch(f.Peer, app.Rooms.Room.Me.Peer); else hall.Step(new HallInput { Punch = true }, false, Dt); Run(t); return hall.Camera;
        }
        [PawsShot("hallui_g_punch_out")] static Camera G1() => Punching(.17f);
        [PawsShot("hallui_g_punch_hit")] static Camera G2() => Punching(.30f);
        [PawsShot("hallui_g_punch_after")] static Camera G3() => Punching(1.3f);
        [PawsShot("hallui_g_punched")] static Camera G4() => Punching(.30f, true);
        [PawsShot("poster_hall")] static Camera P1() => Poster(Make(4, new Vector3(-.5f, 0, -4.9f), 4, 0, "fox", null, 3.2f));
        [PawsShot("poster_mirror")] static Camera P2() => Poster(Make(2, new Vector3(-3.8f, 0, -4.4f), 184, 6, "panda"));
        [PawsShot("poster_games")] static Camera P3() => Poster(Make(3, new Vector3(0, 0, -4.7f), 0, 0, "fox", a => a.Show(new GamePage())));
        [PawsShot("poster_shop")] static Camera P4() => Poster(Make(2, new Vector3(3.9f, 0, 2.2f), 78));
        [PawsShot("poster_lounge")] static Camera P5() => Poster(Make(4, new Vector3(-1.2f, 0, -.9f), -96, 6));
        /// <summary>从上面看大家站的位置。</summary>
        [PawsShot("hallui_z_top")] static Camera Z()
        {
            Make(5, new Vector3(0, 0, -4.35f), 0); foreach (var n in new[] { "Ceiling", "Beams" }) hall.View.Root.Find(n).gameObject.SetActive(false); hall.Camera.enabled = false; hall.Hud.Canvas.enabled = false; app.PageLayer.root.gameObject.SetActive(false);
            var c = new GameObject("Top").AddComponent<Camera>(); c.transform.position = new Vector3(0, 13.5f, -.01f); c.transform.LookAt(Vector3.zero); c.fieldOfView = 60; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.black; return c;
        }
    }
}
