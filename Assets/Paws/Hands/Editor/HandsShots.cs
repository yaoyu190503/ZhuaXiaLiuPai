using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Shared;

namespace Paws.Hands.Editor
{
    /// <summary>动作组的截图。靠手动推进逻辑时间摆拍，不真的等。</summary>
    static class HandsShots
    {
        const HandSide L = HandSide.Left, R = HandSide.Right;
        const HandAction Smoke = HandAction.Smoke, Chin = HandAction.TouchChin, Low = HandAction.LowerHand, Nape = HandAction.TouchNape;

        sealed class Stage
        {
            public ITableView Table; public readonly List<HandsController> All = new List<HandsController>(); public Camera Cam; public HandsController Me => All[0]; public HandsModel M => Me.Model;
            public Stage(int seats = 4, bool others = false)
            {
                HandsModule.Register(); Table = PawsFactories.Table(new GameObject("Table").transform, seats); var deck = CardCatalog.BuildDeck(); var r = new System.Random(20261224); deck = deck.OrderBy(_ => r.Next()).ToList(); string[] ids = { "fox", "otter", "fox", "otter", "fox", "otter" };
                var rigs = Enumerable.Range(0, seats).Select(i => PawsFactories.Characters.Create(ids[i], Table.SeatRoot(i), i)).ToList(); rigs[0].SetFirstPerson(true);
                Cam = PawsFactories.SeatCamera != null ? PawsFactories.SeatCamera(rigs[0]).Camera : Eye(rigs[0]);
                for (int i = 0; i < seats; i++) { var c = (HandsController)HandsController.Create(new HandsSetup { Rig = rigs[i], Table = Table, Seat = i, IsLocal = i == 0, Cards = deck.GetRange(i * 7, 7), Camera = i == 0 ? Cam : null }); c.AutoPerform = others; All.Add(c); }
            }
            static Camera Eye(ICharacterRig rig) { var c = new GameObject("Cam").AddComponent<Camera>(); c.transform.SetParent(rig.Anchor(RigAnchor.Eye), false); c.transform.localRotation = Quaternion.Euler(17, 0, 0); c.fieldOfView = 64; Look(c); return c; }
            static void Look(Camera c) { c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.08f, .09f, .13f); }
            public Stage Run(float seconds) { const float dt = 1f / 60; int n = Mathf.RoundToInt(seconds / dt); for (int i = 0; i < n; i++) foreach (var c in All) c.Advance(dt); return this; }
            public Stage Pick(int i) { M.BeginTouch(M.Hand[i].Id, L, M.Now); M.EndTouch(false, M.Now); return Run(.25f); }
            public Stage Press(HandSide s, HandAction a, bool carry = false) { if (!M.Press(s, a, carry, M.Now)) throw new Exception("没按下去：" + M.TopText()); return this; }
            public Stage Release(HandSide s, HandAction a) { M.Release(s, a, M.Now); return this; }

            /// <summary>从第 seat 个座位的眼睛看我。</summary>
            public Camera From(int seat, float fov = 30, float side = 0)
            {
                Me.Setup.Rig.SetFirstPerson(false); All[seat].Setup.Rig.SetFirstPerson(true); Me.Fan.ShowPublic(true); if (Cam != null) Cam.enabled = false;
                var c = new GameObject("Watcher").AddComponent<Camera>(); c.transform.position = Table.SeatRoot(seat).TransformPoint(SeatMetrics.Eye); c.transform.LookAt(Table.SeatRoot(0).TransformPoint(new Vector3(side, .92f, .16f))); c.fieldOfView = fov; Look(c); return c;
            }
        }

        // ---- 本人视角 ----
        [PawsShot("hands_me_fan")] static Camera MeFan() => new Stage().Run(.5f).Pick(3).Cam;
        [PawsShot("hands_me_nape_05")] static Camera MeN05() => new Stage().Pick(4).Press(R, Nape, true).Run(.5f).Cam;
        [PawsShot("hands_me_nape_12")] static Camera MeN12() => new Stage().Pick(4).Press(R, Nape, true).Run(1.2f).Cam;
        [PawsShot("hands_me_nape_20")] static Camera MeN20() => new Stage().Pick(4).Press(R, Nape, true).Run(2.1f).Cam;
        static Stage SmokeAndLower(float t) => new Stage().Pick(4).Press(L, Smoke).Run(2.6f).Press(R, Low, true).Run(t);
        [PawsShot("hands_me_smoke_low")] static Camera MeSL() => SmokeAndLower(.9f).Cam;
        [PawsShot("hands_me_smoke")] static Camera MeS() => new Stage().Press(L, Smoke).Run(2.5f).Cam;
        [PawsShot("hands_me_exhale")] static Camera MeE() => new Stage().Press(L, Smoke).Run(3.9f).Cam;
        [PawsShot("hands_me_dev")] static Camera MeDev() { var s = new Stage(5).Run(.3f); s.Me.ToggleDevPanel(); return s.Cam; }
        [PawsShot("hands_me_chin")] static Camera MeChin() => new Stage().Pick(1).Press(L, Chin, true).Run(1.3f).Cam;
        static Stage Both(float t) => new Stage().Press(L, Nape).Run(.6f).Press(R, Low).Run(t);
        [PawsShot("hands_me_pocket")] static Camera MePocket() => Both(.7f).Cam;
        [PawsShot("hands_me_drag")] static Camera MeDrag() { var s = new Stage(); var v = new Vector2(.60f, .55f); s.M.BeginTouch(s.M.Hand[3].Id, R, s.M.Now); s.M.BeginDrag(s.M.Now); s.Me.DragTarget = HandsInput.DragPose(s.Cam, v, R); s.M.DropReady = HandsInput.IsDrop(v); return s.Run(.3f).Cam; }
        [PawsShot("hands_me_played")] static Camera MePlayed() { var s = new Stage(); MeDragInto(s); s.M.EndTouch(true, s.M.Now); return s.Run(.45f).Cam; }
        static void MeDragInto(Stage s) { s.M.BeginTouch(s.M.Hand[3].Id, R, s.M.Now); s.M.BeginDrag(s.M.Now); s.Me.DragTarget = HandsInput.DragPose(s.Cam, new Vector2(.6f, .55f), R); s.Run(.3f); }
        [PawsShot("hands_me_others")] static Camera MeOthers() => new Stage(5, true).Run(9.3f).Cam;

        // ---- 对座 ----
        [PawsShot("hands_op_fan")] static Camera OpFan() => new Stage().Pick(3).From(2);
        [PawsShot("hands_op_nape_05")] static Camera OpN05() => new Stage().Pick(4).Press(R, Nape, true).Run(.5f).From(2);
        [PawsShot("hands_op_nape_12")] static Camera OpN12() => new Stage().Pick(4).Press(R, Nape, true).Run(1.2f).From(2);
        [PawsShot("hands_op_nape_20")] static Camera OpN20() => new Stage().Pick(4).Press(R, Nape, true).Run(2.1f).From(2);
        [PawsShot("hands_op_low_05")] static Camera OpL05() => new Stage().Pick(4).Press(R, Low, true).Run(.5f).From(2);
        [PawsShot("hands_op_low_12")] static Camera OpL12() => new Stage().Pick(4).Press(R, Low, true).Run(1.2f).From(2);
        [PawsShot("hands_op_low_20")] static Camera OpL20() => new Stage().Pick(4).Press(R, Low, true).Run(2.1f).From(2);
        [PawsShot("hands_op_smoke_low")] static Camera OpSL() => SmokeAndLower(.9f).From(2);
        [PawsShot("hands_op_smoke")] static Camera OpS() => new Stage().Press(L, Smoke).Run(2.5f).From(2);
        [PawsShot("hands_nb_smoke")] static Camera NbS() => new Stage().Press(L, Smoke).Run(2.5f).From(1);
        [PawsShot("hands_op_smoke_take")] static Camera OpTake() => new Stage().Press(L, Smoke).Run(.56f).From(2);
        [PawsShot("hands_op_exhale")] static Camera OpEx() => new Stage().Press(R, Smoke).Run(4.0f).From(2);
        [PawsShot("hands_op_chin")] static Camera OpChin() => new Stage().Pick(1).Press(L, Chin, true).Run(1.3f).From(2);
        [PawsShot("hands_op_pocket")] static Camera OpPocket() => Both(.7f).From(2);

        // ---- 邻座：1 号在我左手边，3 号在我右手边 ----
        [PawsShot("hands_nb_nape_12")] static Camera NbN12() => new Stage().Pick(4).Press(R, Nape, true).Run(1.2f).From(3);
        [PawsShot("hands_nb_nape_20")] static Camera NbN20() => new Stage().Pick(4).Press(R, Nape, true).Run(1.95f).From(3);
        [PawsShot("hands_nb_low_12")] static Camera NbL12() => new Stage().Pick(4).Press(R, Low, true).Run(1.2f).From(3);
        [PawsShot("hands_nb_low_20")] static Camera NbL20() => new Stage().Pick(4).Press(R, Low, true).Run(1.95f).From(3);
        [PawsShot("hands_nb_smoke_low")] static Camera NbSL() => SmokeAndLower(.9f).From(1);
        [PawsShot("hands_nb_chin")] static Camera NbChin() => new Stage().Pick(1).Press(L, Chin, true).Run(1.3f).From(1);
        [PawsShot("hands_nb_pocket")] static Camera NbPocket() => Both(.7f).From(1);
    }
}
