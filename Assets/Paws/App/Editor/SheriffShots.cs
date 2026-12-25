using System.Linq;
using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.App.Editor
{
    /// <summary>抓人的截图。手动推进时间摆拍。</summary>
    static class SheriffShots
    {
        const float Dt = 1f / 60;
        static TableScene Make(int seats, int sheriff = -1) { var t = new GameObject("Table").AddComponent<TableScene>(); var s = TableSession.Default(seats); s.SheriffSeat = sheriff; t.Build(s); t.Cam.Camera.aspect = 16f / 9; foreach (HandsController h in t.Hands) h.AutoPerform = false; return t; }
        static void Run(TableScene t, float s) { for (int i = 0; i < Mathf.RoundToInt(s / Dt); i++) { t.Sheriff.Advance(Dt); foreach (HandsController h in t.Hands) h.Advance(Dt); t.Sheriff.MoveBadge(Dt); } t.Sheriff.View.Refresh(Dt); }
        static void Hide(TableScene t, int seat, HandAction a = HandAction.TouchChin) { var m = ((HandsController)t.Hands[seat]).Model; m.BeginTouch(m.Hand[3].Id, m.Now); m.EndTouch(false, m.Now); if (!m.Press(a, true, m.Now)) throw new System.Exception(m.TopText()); }
        static TableScene Blown(int seats, int guilty, int sheriff = -1) { var t = Make(seats, sheriff); Run(t, .3f); Hide(t, guilty); Run(t, 1.2f); t.Sheriff.Game.Blow(t.Sheriff.Game.Sheriff); return t; }
        static TableScene Aimed(int seats, int guilty, int aim, int sheriff = -1) { var t = Blown(seats, guilty, sheriff); Run(t, 1.3f); t.Sheriff.Game.AimAt(aim); Run(t, .5f); return t; }
        static Camera Done(TableScene t, int seat) { t.Sheriff.Game.Accuse(seat); Run(t, .6f); return t.Cam.Camera; }

        [PawsShot("sheriff_a_watch")] static Camera Watch() { var t = Make(4); Run(t, .3f); Hide(t, 2); Run(t, 1.2f); return t.Cam.Camera; }
        /// <summary>对面抬起牌 1 秒就松手，松开后每 0.1 秒一张：手慢慢回去，牌一直看得见。</summary>
        static Camera Back(float after) { var t = Make(4); Run(t, .3f); Hide(t, 2); Run(t, 1f); var m = ((HandsController)t.Hands[2]).Model; m.Release(HandAction.TouchChin, true, m.Now); if (after > 0) Run(t, after); return t.Cam.Camera; }
        [PawsShot("back_0")] static Camera Back0() => Back(0);
        [PawsShot("back_1")] static Camera Back1() => Back(.1f);
        [PawsShot("back_2")] static Camera Back2() => Back(.2f);
        [PawsShot("back_3")] static Camera Back3() => Back(.3f);
        [PawsShot("back_4")] static Camera Back4() => Back(.4f);
        [PawsShot("back_5")] static Camera Back5() => Back(.55f);
        [PawsShot("sheriff_b_shout")] static Camera Shout() { var t = Blown(4, 2); Run(t, .5f); return t.Cam.Camera; }
        [PawsShot("sheriff_c_point4")] static Camera Point4() => Aimed(4, 2, 2).Cam.Camera;
        [PawsShot("sheriff_c_point6")] static Camera Point6() => Aimed(6, 2, 2).Cam.Camera;
        [PawsShot("sheriff_c_left4")] static Camera Left4() => Aimed(4, 1, 1).Cam.Camera;
        [PawsShot("sheriff_c_right4")] static Camera Right4() => Aimed(4, 3, 3).Cam.Camera;
        [PawsShot("sheriff_c_right6")] static Camera Right6() => Aimed(6, 5, 5).Cam.Camera;
        [PawsShot("sheriff_c_left5")] static Camera Left5() => Aimed(5, 1, 1).Cam.Camera;
        [PawsShot("sheriff_d_right")] static Camera Right() => Done(Aimed(4, 2, 2), 2);
        [PawsShot("sheriff_d_caught_a")] static Camera CaughtA() { var t = Blown(4, 0, 2); Run(t, 1.3f); t.Sheriff.Game.Accuse(0); Run(t, HandsTuning.FlashWait + .55f); return t.Cam.Camera; }
        [PawsShot("sheriff_d_caught_b")] static Camera CaughtB() { var t = Blown(4, 1, 0); Run(t, 1.3f); t.Sheriff.Game.Accuse(1); Run(t, HandsTuning.FlashWait + .55f); return t.Cam.Camera; }
        /// <summary>from 号警长抓对了 to 号，警徽交接到第 at 秒。</summary>
        static Camera Pass(int seats, int from, int to, float at, float look = 0) { var t = Blown(seats, to, from); Run(t, 1.3f); if (look != 0) ((Paws.World.SeatCameraView)t.Cam).LookNow(look, 0); t.Sheriff.Game.Accuse(to); Run(t, SheriffTiming.VerdictSeconds + at); return t.Cam.Camera; }
        [PawsShot("pass_a_mine_1")] static Camera PassA1() => Pass(4, 0, 2, .45f);
        [PawsShot("pass_a_mine_2")] static Camera PassA2() => Pass(4, 0, 2, .80f);
        [PawsShot("pass_a_mine_3")] static Camera PassA3() => Pass(4, 0, 2, 1.20f);
        [PawsShot("pass_a_mine_4")] static Camera PassA4() => Pass(4, 0, 2, 1.62f);
        [PawsShot("pass_a_mine_left")] static Camera PassAL() => Pass(4, 0, 1, 1.20f, -.5f);
        [PawsShot("pass_b_seen_1")] static Camera PassB1() => Pass(4, 2, 1, .42f);
        [PawsShot("pass_b_seen_2")] static Camera PassB2() => Pass(4, 2, 1, .80f);
        [PawsShot("pass_b_seen_3")] static Camera PassB3() => Pass(4, 2, 1, 1.20f);
        [PawsShot("pass_b_seen_4")] static Camera PassB4() => Pass(4, 2, 1, 1.75f);
        [PawsShot("pass_b_across")] static Camera PassBA() => Pass(6, 2, 4, 1.18f);
        [PawsShot("pass_c_me_1")] static Camera PassC1() => Pass(4, 2, 0, .80f);
        [PawsShot("pass_c_me_2")] static Camera PassC2() => Pass(4, 2, 0, 1.20f);
        [PawsShot("pass_c_me_3")] static Camera PassC3() => Pass(4, 2, 0, 1.40f);
        [PawsShot("badge_4")] static Camera Badge4() { var t = Make(4, 2); Run(t, 1f); return t.Cam.Camera; }
        [PawsShot("badge_4_left")] static Camera Badge4L() { var t = Make(4, 1); Run(t, 1f); return t.Cam.Camera; }
        [PawsShot("badge_6")] static Camera Badge6() { var t = Make(6, 4); Run(t, 1f); return t.Cam.Camera; }
        [PawsShot("badge_me")] static Camera BadgeMe() { var t = Make(4, 0); Run(t, 1f); return t.Cam.Camera; }
        /// <summary>转头：1 号位的人依次看向右边、对面、左边和自己的牌。鼠标指着谁，别人那边他的头就朝着谁。</summary>
        static Camera Gaze(int seats, int who, System.Func<TableScene, Vector2> look, int me = 0, string animal = null)
        {
            var t = new GameObject("Table").AddComponent<TableScene>(); var s = TableSession.Default(seats, me); s.SheriffSeat = who; if (animal != null) s.Players[who].AnimalId = animal; t.Build(s); t.Cam.Camera.aspect = 16f / 9; foreach (HandsController h in t.Hands) h.AutoPerform = false; Run(t, .3f);
            var one = (HandsController)t.Hands.First(h => ((HandsController)h).Setup.Seat == who); one.Setup.Remote = true; var d = look(t); one.Seen = new SeatPose { Person = true, Eyes = true, Yaw = d.x, Pitch = d.y };
            for (int i = 0; i < 90; i++) { foreach (var e in t.GetComponentsInChildren<Paws.Characters.EyeLife>()) e.Advance(Dt); Run(t, Dt); } return t.Cam.Camera;
        }
        static Vector2 To(TableScene t, int from, int to) { var d = t.Table.SeatRoot(from).InverseTransformPoint(t.Table.SeatRoot(to).TransformPoint(SeatMetrics.HeadCenter)) - SeatMetrics.HeadCenter; return new Vector2(Mathf.Atan2(d.x, d.z), -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude)) * Mathf.Rad2Deg; }
        [PawsShot("gaze_me")] static Camera GazeMe() => Gaze(4, 2, t => To(t, 2, 0));
        [PawsShot("gaze_left")] static Camera GazeLeft() => Gaze(4, 2, t => To(t, 2, 1));
        [PawsShot("gaze_right")] static Camera GazeRight() => Gaze(4, 2, t => To(t, 2, 3));
        [PawsShot("gaze_cards")] static Camera GazeCards() => Gaze(4, 2, t => new Vector2(0, 38));
        [PawsShot("gaze_far")] static Camera GazeFar() => Gaze(4, 2, t => new Vector2(92, 0), 0, "rabbit");
        [PawsShot("gaze_six")] static Camera GazeSix() => Gaze(6, 2, t => To(t, 2, 3), 0, "bear");
        [PawsShot("sheriff_d_wrong")] static Camera Wrong() => Done(Aimed(6, 2, 4), 4);
        static Camera Fined(TableScene t, int who, float wait) { t.Sheriff.Game.Accuse(who); Run(t, wait); t.PileView.Refresh(); return t.Cam.Camera; }
        [PawsShot("sheriff_g_fly")] static Camera FineFly() => Fined(Aimed(4, 2, 1), 1, 1.22f);
        [PawsShot("sheriff_g_got")] static Camera FineGot() => Fined(Aimed(4, 2, 3), 3, 1.8f);
        [PawsShot("sheriff_g_got6")] static Camera FineGot6() => Fined(Aimed(6, 2, 2), 3, 1.40f);
        [PawsShot("sheriff_g_other")] static Camera FineOther() => Fined(Aimed(4, 1, 0, 2), 0, 1.30f);
        [PawsShot("sheriff_g_ten")] static Camera Ten() => Many(3);
        [PawsShot("sheriff_g_fourteen")] static Camera Fourteen() => Many(7);
        static Camera Many(int more) { var t = Make(4); Run(t, .1f); for (int i = 0; i < more; i++) ((HandsController)t.Hands[0]).Model.Draw(t.Pile); Run(t, 1.5f); t.PileView.Refresh(); return t.Cam.Camera; }
        [PawsShot("sheriff_e_other")] static Camera Other() { var t = Blown(4, 0, 2); Run(t, 1.3f); t.Sheriff.Game.AimAt(1); for (int i = 0; i < 30; i++) { t.Sheriff.Game.AimAt(1); foreach (HandsController h in t.Hands) { if (h.Setup.Seat == 2) h.PointAt = t.Sheriff.RootOf(1).TransformPoint(new Vector3(0, 1.1f, .06f)); h.Advance(Dt); } } t.Sheriff.View.Refresh(Dt); return t.Cam.Camera; }
        [PawsShot("sheriff_f_side")] static Camera Side() => From(Aimed(5, 2, 2), new Vector3(1.15f, 1.45f, -.15f), new Vector3(0, .98f, -.85f), 42);
        [PawsShot("sheriff_f_hand1")] static Camera Hand1() => From(Aimed(4, 2, 2), new Vector3(.75f, 1.15f, -.45f), new Vector3(.18f, 1.0f, -.58f), 26);
        [PawsShot("sheriff_f_hand2")] static Camera Hand2() => From(Aimed(4, 2, 2), new Vector3(.02f, 1.18f, .55f), new Vector3(.12f, 1.0f, -.7f), 22);
        [PawsShot("sheriff_f_hand3")] static Camera Hand3() => From(Aimed(4, 1, 1), new Vector3(.3f, 1.35f, .3f), new Vector3(-.4f, 1.0f, -.75f), 24);
        /// <summary>鼠标放在画面的这个位置（-1 到 1）时看到的样子。</summary>
        static Camera Look(TableScene t, float x, float y) { ((Paws.World.SeatCameraView)t.Cam).LookNow(x, y); Run(t, .1f); t.PileView.Refresh(); return t.Cam.Camera; }
        static TableScene Act(int seats, HandAction a, bool carry, float time) { var t = Make(seats, carry ? 1 : -1); Run(t, .3f); var m = ((HandsController)t.Hands[0]).Model; if (carry) Hide(t, 0, a); else m.Press(a, false, m.Now); Run(t, time); return t; }
        [PawsShot("look_a_center")] static Camera LookCenter() => Look(Make(6), 0, 0);
        [PawsShot("look_a_left")] static Camera LookLeft() => Look(Make(6), -.75f, 0);
        [PawsShot("look_a_right")] static Camera LookRight() => Look(Make(6), 1, 0);
        [PawsShot("look_a_up")] static Camera LookUp() => Look(Make(6), .2f, 1);
        [PawsShot("look_a_down")] static Camera LookDown() => Look(Make(4), -.1f, -1);
        [PawsShot("look_b_drop")] static Camera LookDrop() => Look(Act(4, HandAction.TouchChin, true, 1.7f), -.2f, -1);
        [PawsShot("look_b_smoke")] static Camera LookSmoke() => Look(Act(4, HandAction.Smoke, false, .5f), .8f, -.6f);
        [PawsShot("look_b_smoke2")] static Camera LookSmoke2() => Look(Act(4, HandAction.Smoke, true, 1.3f), .4f, 0);
        [PawsShot("look_c_point_left")] static Camera LookPointLeft() { var t = Aimed(4, 1, 1); Look(t, -.6f, .1f); Run(t, .5f); return t.Cam.Camera; }
        [PawsShot("look_c_point_right")] static Camera LookPointRight() { var t = Aimed(6, 5, 5); Look(t, .7f, .1f); Run(t, .5f); return t.Cam.Camera; }
        static Camera From(TableScene t, Vector3 at, Vector3 to, float fov)
        {
            t.Cam.Camera.enabled = false; ((HandsController)t.Hands[0]).Setup.Rig.SetFirstPerson(false); ((HandsController)t.Hands[0]).ShowPublic(true);
            var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = at; c.transform.LookAt(to); c.fieldOfView = fov; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.08f, .09f, .13f); return c;
        }
    }
}
