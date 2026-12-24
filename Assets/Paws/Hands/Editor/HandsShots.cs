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
                HandsModule.Register(); Table = PawsFactories.Table(new GameObject("Table").transform, seats); var deck = CardCatalog.BuildDeck(); var r = new System.Random(20261224); deck = deck.OrderBy(_ => r.Next()).ToList(); string[] ids = { "fox", "otter", "cat", "panda", "frog", "goat" };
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
            public Camera From(int seat, float fov = 30, float side = 0, float high = .92f)
            {
                Me.Setup.Rig.SetFirstPerson(false); All[seat].Setup.Rig.SetFirstPerson(true); Me.ShowPublic(true); if (Cam != null) Cam.enabled = false;
                var c = new GameObject("Watcher").AddComponent<Camera>(); c.transform.position = Table.SeatRoot(seat).TransformPoint(SeatMetrics.Eye); c.transform.LookAt(Table.SeatRoot(0).TransformPoint(new Vector3(side, high, .16f))); c.fieldOfView = fov; Look(c); return c;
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
        [PawsShot("hands_me_drag")] static Camera MeDrag() { var s = new Stage(); var v = new Vector2(.60f, .55f); s.M.BeginTouch(s.M.Hand[3].Id, R, s.M.Now); s.M.BeginDrag(s.M.Now); s.Me.DragTarget = HandsInput.DragPose(s.Cam, s.Me.Setup.Rig.Root, v, R); s.M.DropReady = HandsInput.IsDrop(v); return s.Run(.3f).Cam; }
        [PawsShot("hands_me_played")] static Camera MePlayed() { var s = new Stage(); MeDragInto(s); s.M.EndTouch(true, s.M.Now); return s.Run(.45f).Cam; }
        static void MeDragInto(Stage s) { s.M.BeginTouch(s.M.Hand[3].Id, R, s.M.Now); s.M.BeginDrag(s.M.Now); s.Me.DragTarget = HandsInput.DragPose(s.Cam, s.Me.Setup.Rig.Root, new Vector2(.6f, .55f), R); s.Run(.3f); }
        [PawsShot("hands_me_others")] static Camera MeOthers() => new Stage(5, true).Run(9.3f).Cam;

        /// <summary>六人桌，左右紧邻的人单手托牌：他们的牌扇不能像白板一样挡在画面边上。</summary>
        static Stage Six(HandSide away, HandAction act) { var s = new Stage(6); foreach (var c in s.All) if (c != s.Me) c.Model.Press(away, act, false, c.Model.Now); return s.Run(2.4f); }
        [PawsShot("hands_op_turn_14")] static Camera T14() => new Stage().Pick(4).Press(R, Nape, true).Run(1.4f).From(2, 18, .10f, 1.12f);
        [PawsShot("hands_op_turn_16")] static Camera T16() => new Stage().Pick(4).Press(R, Nape, true).Run(1.6f).From(2, 18, .10f, 1.12f);
        [PawsShot("hands_nb_turn_16")] static Camera N16() => new Stage().Pick(4).Press(R, Nape, true).Run(1.6f).From(3, 18, 0, 1.12f);
        [PawsShot("hands_nb_turn_18")] static Camera N18() => new Stage().Pick(4).Press(R, Nape, true).Run(1.8f).From(3, 18, 0, 1.12f);
        [PawsShot("hands_nb_turn_05")] static Camera N05() => new Stage().Pick(4).Press(R, Nape, true).Run(.5f).From(3, 22, 0, 1.0f);
        [PawsShot("hands_op_turn_09")] static Camera T09() => new Stage().Pick(4).Press(R, Low, true).Run(.9f).From(2, 20);
        [PawsShot("hands_me_six_a")] static Camera MeSixA() => Six(L, Smoke).Cam;
        [PawsShot("hands_me_six_b")] static Camera MeSixB() => Six(R, Nape).Cam;
        [PawsShot("hands_me_six_c")] static Camera MeSixC() { var s = new Stage(6); return s.Run(.5f).Cam; }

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

        [PawsShot("hands_op_view")] static Camera OpView() => new Stage(4, true).Run(3).Pick(3).Me.ShowOther(true);

        // ---- 动作分解：一排同一只动物，从左到右是不同时刻。view：0 正面，1 侧面 ----
        static Camera Strip(HandAction a, HandSide side, bool carry, float[] times, float release = 99, int view = 0, AnimalLook look = null, string animal = "fox")
        {
            HandsModule.Register(); const float gap = 1.15f; var root = new GameObject("Strip").transform;
            for (int i = 0; i < times.Length; i++)
            {
                var seat = Prim.Node("Seat", root, new Vector3(-i * gap, 0, 0)); if (view == 1) seat.localRotation = Quaternion.Euler(0, 90, 0); var table = StubTable.Create(Prim.Node("T", seat, new Vector3(0, 0, SeatMetrics.SeatDistance)), 4); foreach (var l in table.Root.GetComponentsInChildren<Light>()) l.enabled = false;
                var rig = PawsFactories.Characters.Create(animal, seat, 0, look); var c = (HandsController)HandsController.Create(new HandsSetup { Rig = rig, Table = table, Seat = 0, IsLocal = true, Cards = CardCatalog.BuildDeck().GetRange(0, 7) });
                c.ShowPublic(true); var m = c.Model; if (carry) { m.BeginTouch(m.Hand[3].Id, side, 0); m.EndTouch(false, 0); } m.Press(side, a, carry, 0); bool let = false;
                for (float t = 0; t < times[i] - .001f; t += 1f / 120) { if (!let && t >= release - .001f) { let = true; m.Release(side, a, m.Now); } c.Advance(1f / 120); }
            }
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.1f; sun.transform.rotation = Quaternion.Euler(40, 200, 0); sun.shadows = LightShadows.Soft;
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.orthographic = true; cam.orthographicSize = .47f; cam.transform.position = new Vector3(-(times.Length - 1) * gap / 2, 1.35f, 4); cam.transform.rotation = Quaternion.Euler(7, 180, 0); cam.transform.position += Vector3.down * .02f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.20f, .22f, .30f); cam.nearClipPlane = view == 1 ? .1f : 3.0f - .35f; return cam;
        }
        static readonly float[] Steps = { 0, .2f, .4f, .7f, 1f, 1.3f, 1.6f, 1.95f };
        [PawsShot("hands_strip_low", Width = 1800, Height = 190)] static Camera S1() => Strip(Low, R, true, Steps);
        [PawsShot("hands_strip_nape", Width = 1800, Height = 190)] static Camera S2() => Strip(Nape, R, true, Steps);
        [PawsShot("hands_strip_chin", Width = 1800, Height = 190)] static Camera S3() => Strip(Chin, R, true, Steps);
        [PawsShot("hands_strip_smoke", Width = 1800, Height = 190)] static Camera S4() => Strip(Smoke, R, false, new[] { .3f, .6f, .9f, 1.3f, 1.7f, 2.4f, 3.7f, 4.4f });
        [PawsShot("hands_strip_back", Width = 1800, Height = 190)] static Camera S5() => Strip(Nape, R, true, new[] { 1.5f, 1.517f, 1.533f, 1.55f, 1.567f, 1.583f, 1.6f, 1.63f }, 1.5f);

        // 戴着最宽的帽子、耳环和眼镜做动作，看手会不会穿过去
        static readonly AnimalLook wide = new AnimalLook { Hat = "straw", Earring = "hoop", Glasses = "round", Neck = "collar" }; static readonly float[] Few = { .4f, .8f, 1.2f, 1.6f, 1.95f };
        [PawsShot("hands_wear_nape", Width = 1900, Height = 330)] static Camera W1() => Strip(Nape, R, true, Few, 99, 0, wide);
        [PawsShot("hands_wear_nape_side", Width = 1900, Height = 330)] static Camera W2() => Strip(Nape, R, true, Few, 99, 1, wide, "bear");
        [PawsShot("hands_wear_smoke", Width = 1900, Height = 330)] static Camera W3() => Strip(Smoke, R, false, new[] { .6f, .9f, 1.3f, 1.7f, 2.4f }, 99, 0, wide, "sheep");
        [PawsShot("hands_wear_chin", Width = 1900, Height = 330)] static Camera W4() => Strip(Chin, R, true, Few, 99, 0, wide, "frog");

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
