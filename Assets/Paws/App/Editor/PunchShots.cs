using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.App.Editor
{
    /// <summary>揍人的截图。手动推进时间摆拍。</summary>
    static class PunchShots
    {
        const float Dt = 1f / 60;
        static TableScene Make(int seats, params string[] animals) { var t = new GameObject("Table").AddComponent<TableScene>(); var s = TableSession.Default(seats); for (int i = 0; i < animals.Length; i++) s.Players[i + 1].AnimalId = animals[i]; t.Build(s); t.Cam.Camera.aspect = 16f / 9; foreach (HandsController h in t.Hands) h.AutoPerform = false; Run(t, .4f); return t; }
        static void Run(TableScene t, float s) { for (int i = 0; i < Mathf.RoundToInt(s / Dt); i++) { t.Sheriff.Advance(Dt); t.Punches.Advance(Dt); foreach (HandsController h in t.Hands) h.Advance(Dt); t.Sheriff.MoveBadge(Dt); t.Punches.Refresh(Dt); } t.Sheriff.View.Refresh(Dt); t.PileView.Refresh(); }
        static TableScene Hit(TableScene t, int from, int to, float time) { var m = ((HandsController)t.Hands[from]).Model; m.Punch(to, m.Now); Run(t, time); return t; }
        static Camera Look(TableScene t, float x, float y = 0) { ((Paws.World.SeatCameraView)t.Cam).LookNow(x, y); Run(t, .02f); return t.Cam.Camera; }

        [PawsShot("punch_a_wind")] static Camera A() => Hit(Make(4), 0, 2, .12f).Cam.Camera;
        [PawsShot("punch_b_go")] static Camera B() => Hit(Make(4), 0, 2, .22f).Cam.Camera;
        [PawsShot("punch_c_hit")] static Camera C() => Hit(Make(4), 0, 2, .30f).Cam.Camera;
        [PawsShot("punch_d_back")] static Camera D() => Hit(Make(4), 0, 2, .56f).Cam.Camera;
        [PawsShot("punch_e_blue")] static Camera E() => Hit(Make(4), 0, 2, 1.3f).Cam.Camera;
        [PawsShot("punch_f_left6")] static Camera F() { var t = Make(6); Look(t, -.6f); return Hit(t, 0, 1, .30f).Cam.Camera; }
        [PawsShot("punch_f_right6")] static Camera G() { var t = Make(6); Look(t, .6f); return Hit(t, 0, 5, .30f).Cam.Camera; }
        [PawsShot("punch_g_other")] static Camera O() => Hit(Make(4), 1, 3, .30f).Cam.Camera;
        [PawsShot("punch_g_other6")] static Camera O6() => Hit(Make(6), 2, 4, .32f).Cam.Camera;
        [PawsShot("punch_h_me")] static Camera Me() => Hit(Make(4), 2, 0, .32f).Cam.Camera;
        [PawsShot("punch_h_me_go")] static Camera MeGo() => Hit(Make(4), 2, 0, .22f).Cam.Camera;
        [PawsShot("punch_h_me_left")] static Camera MeLeft() => Hit(Make(4), 1, 0, .30f).Cam.Camera;
        static Camera Fist(Vector3 off) { var t = Hit(Make(4), 0, 2, .22f); var p = t.Rigs[0].Arm(HandSide.Right).Palm.position; var c = new GameObject("Close").AddComponent<Camera>(); c.CopyFrom(t.Cam.Camera); c.transform.position = p + off; c.transform.LookAt(p); c.fieldOfView = 40; c.aspect = 16f / 9; return c; }
        [PawsShot("punch_i_fist_side")] static Camera F1() => Fist(new Vector3(-.5f, -.05f, .1f));
        [PawsShot("punch_i_fist_front")] static Camera F2() => Fist(new Vector3(-.12f, .05f, .55f));
        static Camera Close(int first)
        {
            var ids = new string[5]; for (int i = 0; i < 5; i++) ids[i] = AnimalCatalog.All[(first + i) % AnimalCatalog.All.Count].Id; var t = Make(6, ids); for (int i = 1; i < 6; i++) t.Rigs[i].Head.GetComponentInChildren<IBruise>(true).Hit(i % 2 == 0 ? 1 : -1); Run(t, .5f); var c = new GameObject("Close").AddComponent<Camera>(); c.CopyFrom(t.Cam.Camera); c.transform.position = t.Rigs[3].Seat().TransformPoint(new Vector3(0, 1.2f, 1.6f)); c.transform.LookAt(t.Rigs[3].Head.position); c.fieldOfView = 60; c.aspect = 16f / 9; return c;
        }
        [PawsShot("bruise_a")] static Camera B1() => Close(0);
        [PawsShot("bruise_b")] static Camera B2() => Close(5);
        [PawsShot("bruise_c")] static Camera B3() => Close(10);
        [PawsShot("bruise_d")] static Camera B4() => Close(15);
    }
}
