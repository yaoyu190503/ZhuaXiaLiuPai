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
        const HandAction Smoke = HandAction.Smoke, Chin = HandAction.TouchChin;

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
            public Stage Pick(int i) { M.BeginTouch(M.Hand[i].Id, M.Now); M.EndTouch(false, M.Now); return Run(.25f); }
            public Stage Press(HandAction a, bool carry = false) { if (!M.Press(a, carry, M.Now)) throw new Exception("没按下去：" + M.TopText()); return this; }

            /// <summary>从第 seat 个座位的眼睛看我。</summary>
            public Camera From(int seat, float fov = 30, float side = 0, float high = .92f)
            {
                Me.Setup.Rig.SetFirstPerson(false); All[seat].Setup.Rig.SetFirstPerson(true); Me.ShowPublic(true); if (Cam != null) Cam.enabled = false;
                var c = new GameObject("Watcher").AddComponent<Camera>(); c.transform.position = Table.SeatRoot(seat).TransformPoint(SeatMetrics.Eye); c.transform.LookAt(Table.SeatRoot(0).TransformPoint(new Vector3(side, high, .16f))); c.fieldOfView = fov; Look(c); return c;
            }
        }

        // ---- 本人视角 ----
        [PawsShot("hands_me_fan")] static Camera MeFan() => new Stage().Run(.5f).Pick(3).Cam;
        static Stage Hide(HandAction a, float t, int card = 4) => new Stage().Pick(card).Press(a, true).Run(t);
        [PawsShot("hands_me_chin_05")] static Camera MeC05() => Hide(Chin, .5f).Cam;
        [PawsShot("hands_me_chin_12")] static Camera MeC12() => Hide(Chin, 1.2f).Cam;
        [PawsShot("hands_me_chin_17")] static Camera MeC17() => Hide(Chin, 1.68f).Cam;
        [PawsShot("hands_me_smoke_05")] static Camera MeS05() => Hide(Smoke, .5f).Cam;
        [PawsShot("hands_me_smoke_12")] static Camera MeS12() => Hide(Smoke, 1.2f).Cam;
        [PawsShot("hands_me_smoke_17")] static Camera MeS17() => Hide(Smoke, 1.68f).Cam;
        [PawsShot("hands_me_empty")] static Camera MeEmpty() => new Stage().Press(Smoke).Run(2.5f).Cam;
        [PawsShot("hands_me_exhale")] static Camera MeE() => new Stage().Press(Smoke).Run(3.4f).Cam;
        [PawsShot("hands_me_dev")] static Camera MeDev() { var s = new Stage(5).Run(.3f); s.Me.ToggleDevPanel(); return s.Cam; }
        static Stage Drag() { var s = new Stage(); var v = new Vector2(.60f, .55f); s.M.BeginTouch(s.M.Hand[3].Id, s.M.Now); s.M.BeginDrag(s.M.Now); s.Me.DragTarget = HandsInput.DragPose(s.Cam, s.Me.Setup.Rig.Root, v); s.M.DropReady = HandsInput.IsDrop(v); return s.Run(.3f); }
        [PawsShot("hands_me_drag")] static Camera MeDrag() => Drag().Cam;
        [PawsShot("hands_me_played")] static Camera MePlayed() { var s = Drag(); s.M.EndTouch(true, s.M.Now); return s.Run(.45f).Cam; }
        [PawsShot("hands_me_sheriff")] static Camera MeSheriff() { var s = new Stage(); s.M.MayHide = () => false; s.Pick(3); s.M.Press(Smoke, true, s.M.Now); return s.Run(.2f).Cam; }
        [PawsShot("hands_me_others")] static Camera MeOthers() => new Stage(5, true).Run(9.3f).Cam;

        /// <summary>六人桌，左右紧邻的人在抽烟、摸下巴：他们的牌扇不能像白板一样挡在画面边上。</summary>
        static Stage Six(HandAction act) { var s = new Stage(6); foreach (var c in s.All) if (c != s.Me) c.Model.Press(act, false, c.Model.Now); return s.Run(2.4f); }
        [PawsShot("hands_me_six_a")] static Camera MeSixA() => Six(Smoke).Cam;
        [PawsShot("hands_me_six_b")] static Camera MeSixB() => Six(Chin).Cam;
        [PawsShot("hands_me_six_c")] static Camera MeSixC() { var s = new Stage(6); return s.Run(.5f).Cam; }

        // ---- 对座 ----
        [PawsShot("hands_op_fan")] static Camera OpFan() => new Stage().Pick(3).From(2);
        [PawsShot("hands_op_chin_05")] static Camera OpC05() => Hide(Chin, .5f).From(2);
        [PawsShot("hands_op_chin_12")] static Camera OpC12() => Hide(Chin, 1.2f).From(2);
        [PawsShot("hands_op_chin_17")] static Camera OpC17() => Hide(Chin, 1.68f).From(2);
        [PawsShot("hands_op_smoke_05")] static Camera OpS05() => Hide(Smoke, .5f).From(2);
        [PawsShot("hands_op_smoke_12")] static Camera OpS12() => Hide(Smoke, 1.2f).From(2);
        [PawsShot("hands_op_smoke_17")] static Camera OpS17() => Hide(Smoke, 1.68f).From(2);
        [PawsShot("hands_op_empty")] static Camera OpEmpty() => new Stage().Press(Smoke).Run(2.5f).From(2);
        [PawsShot("hands_op_exhale")] static Camera OpEx() => new Stage().Press(Smoke).Run(3.5f).From(2);
        [PawsShot("hands_op_view")] static Camera OpView() => new Stage(4, true).Run(3).Pick(3).Me.ShowOther(true);

        // ---- 动作分解：一排同一只动物，从左到右是不同时刻。view：0 正面，1 侧面 ----
        static Camera Strip(HandAction a, bool carry, float[] times, float release = 99, int view = 0, AnimalLook look = null, string animal = "fox")
        {
            HandsModule.Register(); const float gap = 1.15f; var root = new GameObject("Strip").transform;
            for (int i = 0; i < times.Length; i++)
            {
                var seat = Prim.Node("Seat", root, new Vector3(-i * gap, 0, 0)); if (view == 1) seat.localRotation = Quaternion.Euler(0, 90, 0); var table = StubTable.Create(Prim.Node("T", seat, new Vector3(0, 0, SeatMetrics.SeatDistance)), 4); foreach (var l in table.Root.GetComponentsInChildren<Light>()) l.enabled = false;
                var rig = PawsFactories.Characters.Create(animal, seat, 0, look); var c = (HandsController)HandsController.Create(new HandsSetup { Rig = rig, Table = table, Seat = 0, IsLocal = true, Cards = CardCatalog.BuildDeck().GetRange(0, 7) });
                c.ShowPublic(true); var m = c.Model; if (carry) { m.BeginTouch(m.Hand[3].Id, 0); m.EndTouch(false, 0); } m.Press(a, carry, 0); bool let = false;
                for (float t = 0; t < times[i] - .001f; t += 1f / 120) { if (!let && t >= release - .001f) { let = true; m.Release(a, carry, m.Now); } c.Advance(1f / 120); }
            }
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.1f; sun.transform.rotation = Quaternion.Euler(40, 200, 0); sun.shadows = LightShadows.Soft;
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.orthographic = true; cam.orthographicSize = .47f; cam.transform.position = new Vector3(-(times.Length - 1) * gap / 2, 1.35f, 4); cam.transform.rotation = Quaternion.Euler(7, 180, 0); cam.transform.position += Vector3.down * .02f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.20f, .22f, .30f); cam.nearClipPlane = view == 1 ? .1f : 3.0f - .35f; return cam;
        }
        static readonly float[] Steps = { 0, .2f, .4f, .7f, 1.1f, 1.45f, 1.65f, 1.85f };
        [PawsShot("hands_strip_chin", Width = 1800, Height = 190)] static Camera S1() => Strip(Chin, true, Steps);
        [PawsShot("hands_strip_smoke", Width = 1800, Height = 190)] static Camera S2() => Strip(Smoke, true, Steps);
        [PawsShot("hands_strip_chin_side", Width = 1800, Height = 190)] static Camera S3() => Strip(Chin, true, Steps, 99, 1);
        [PawsShot("hands_strip_smoke_side", Width = 1800, Height = 190)] static Camera S4() => Strip(Smoke, true, Steps, 99, 1);
        [PawsShot("hands_strip_empty", Width = 1800, Height = 190)] static Camera S5() => Strip(Smoke, false, new[] { .3f, .5f, .7f, 1f, 1.5f, 2f, 3.2f, 4f });
        [PawsShot("hands_strip_back", Width = 1800, Height = 190)] static Camera S6() => Strip(Chin, true, new[] { 1.3f, 1.317f, 1.333f, 1.35f, 1.367f, 1.383f, 1.4f, 1.43f }, 1.3f);

        // 戴着最宽的帽子、耳环和眼镜做动作，看手会不会穿过去
        static readonly AnimalLook wide = new AnimalLook { Hat = "straw", Earring = "hoop", Glasses = "round", Neck = "collar" }; static readonly float[] Few = { .35f, .7f, 1.1f, 1.45f, 1.75f };
        [PawsShot("hands_wear_chin", Width = 1900, Height = 330)] static Camera W1() => Strip(Chin, true, Few, 99, 0, wide);
        [PawsShot("hands_wear_chin_side", Width = 1900, Height = 330)] static Camera W2() => Strip(Chin, true, Few, 99, 1, wide, "bear");
        [PawsShot("hands_wear_smoke", Width = 1900, Height = 330)] static Camera W3() => Strip(Smoke, true, Few, 99, 0, wide, "sheep");
        [PawsShot("hands_wear_frog", Width = 1900, Height = 330)] static Camera W4() => Strip(Chin, true, Few, 99, 0, wide, "frog");

        // ---- 邻座：1 号在我左手边，3 号在我右手边 ----
        [PawsShot("hands_nb_chin_l")] static Camera Nb1() => Hide(Chin, 1.2f).From(1);
        [PawsShot("hands_nb_chin_r")] static Camera Nb2() => Hide(Chin, 1.2f).From(3);
        [PawsShot("hands_nb_smoke_l")] static Camera Nb3() => Hide(Smoke, 1.2f).From(1);
        [PawsShot("hands_nb_smoke_r")] static Camera Nb4() => Hide(Smoke, 1.2f).From(3);
    }
}
