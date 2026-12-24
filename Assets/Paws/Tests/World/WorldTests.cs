using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Paws.Core;
using Paws.Shared;
using Paws.World;

namespace Paws.Tests.World
{
    public class WorldTests
    {
        GameObject host; ITableView table;
        [SetUp] public void Up() { host = new GameObject("TestHost"); table = TableView.Create(host.transform, 4); }
        [TearDown] public void Down() => Object.DestroyImmediate(host);
        int All() => host.GetComponentsInChildren<Transform>(true).Length;

        [Test] public void SwitchingSeats_LeavesNothingBehind()
        {
            table.SetSeatCount(6); int six = All(); table.SetSeatCount(4); int four = All();
            foreach (int n in new[] { 5, 6, 4, 6, 5, 4, 4, 6 })
            {
                table.SetSeatCount(n); Assert.AreEqual(n, table.SeatCount); Assert.AreEqual(n, table.Root.Cast<Transform>().Count(t => t.name.StartsWith("Seat")));
                Prim.Node("Guest", table.SeatRoot(n - 1));   // 假装坐了一位，换人数时要一起清掉
            }
            Assert.AreEqual(six + 1, All()); table.SetSeatCount(4); Assert.AreEqual(four, All());
        }
        [Test] public void Seats_MatchMetrics_AndFaceCentre([Values(4, 5, 6)] int n)
        {
            table.SetSeatCount(n);
            for (int i = 0; i < n; i++)
            {
                var s = table.SeatRoot(i); var want = SeatMetrics.Seat(i, n); Assert.Less((s.position - want.position).magnitude, 1e-4f); Assert.Less(Vector3.Angle(s.forward, -new Vector3(s.position.x, 0, s.position.z)), .05f);
                var ash = s.GetComponentsInChildren<Transform>().First(t => t.name == "Ashtray"); var p = s.InverseTransformPoint(ash.position); Assert.AreEqual(SeatMetrics.Ashtray.x, p.x, 1e-3f); Assert.AreEqual(SeatMetrics.Ashtray.z, p.z, 1e-3f);
            }
        }
        [Test] public void Places_DoNotOverlap_WithSix()
        {
            table.SetSeatCount(6); var ash = table.Root.GetComponentsInChildren<Transform>().Where(t => t.name == "Ashtray").Select(t => t.position).ToList();
            for (int i = 0; i < 6; i++) { var side = table.SeatRoot((i + 5) % 6); var p = side.InverseTransformPoint(ash[i]); var c = side.InverseTransformPoint(ash[(i + 5) % 6]); float a = Mathf.Atan2(Mathf.Abs(p.x), SeatMetrics.SeatDistance - p.z) * Mathf.Rad2Deg; Assert.Greater(a, WorldTuning.MatHalfAngle + 3); Assert.Greater((p - c).magnitude, .12f); }
        }
        [Test] public void NamePlate_BothSidesReadable()
        {
            table.SetNamePlate(1, "雨夜水獭"); var seat = table.SeatRoot(1); var t = seat.GetComponentsInChildren<Text>().ToList(); Assert.AreEqual(2, t.Count); Assert.IsTrue(t.All(x => x.text == "雨夜水獭"));
            var cam = SeatCameraView.Create(new StubRig("fox", table.SeatRoot(0)));   // 坐下以后，每块牌子都要正对本人
            // 站在字的前面看，字的右边就是看的人的右边，才不是反字
            foreach (var x in t) { var outward = -x.transform.forward; var right = Vector3.Cross(Vector3.up, -outward).normalized; Assert.Greater(Vector3.Dot(x.transform.right, right), .99f); Assert.Greater(x.transform.up.y, .8f); }
            Assert.Less(Vector3.Dot(t[0].transform.forward, t[1].transform.forward), 0);
            for (int i = 0; i < table.SeatCount; i++) { var x = table.SeatRoot(i).GetComponentInChildren<Text>().transform; Assert.Less(Vector3.Angle(x.forward, x.position - cam.Camera.transform.position), 25f, "座位 " + i + " 的铭牌没有正对本人"); }
        }
        [Test] public void LongName_ShrinksToFit() { table.SetNamePlate(0, "一二三四五六七八九十甲乙"); var x = table.SeatRoot(0).GetComponentInChildren<Text>(); Assert.LessOrEqual(x.preferredWidth, ((RectTransform)x.transform.parent).sizeDelta.x * 1.03f); }

        [Test] public void Look_StaysInsideLimits_AndReturnsHome()
        {
            const float Rest = 17; var a = new LookAngles(Rest); for (int i = 0; i < 40; i++) a.Drag(new Vector2(900, 700), 900); Assert.AreEqual(WorldTuning.YawMax, a.Yaw, 1e-3f); Assert.AreEqual(WorldTuning.PitchMin, a.Pitch, 1e-3f);
            for (int i = 0; i < 80; i++) a.Drag(new Vector2(-900, -700), 900); Assert.AreEqual(-WorldTuning.YawMax, a.Yaw, 1e-3f); Assert.AreEqual(WorldTuning.PitchMax, a.Pitch, 1e-3f);
            a.Home(); a.Tick(1 / 60f); Assert.Less(Mathf.Abs(a.Yaw), WorldTuning.YawMax); Assert.Greater(Mathf.Abs(a.Yaw), WorldTuning.YawMax * .8f, "回正应该是平滑的");
            for (int i = 0; i < 90; i++) { a.Tick(1 / 60f); Assert.LessOrEqual(Mathf.Abs(a.Yaw), WorldTuning.YawMax); } Assert.AreEqual(0, a.Yaw, .06f); Assert.AreEqual(Rest, a.Pitch, .06f);
        }
        [Test] public void RightDragTurns_LeftDoesNot_BlockedDoesNot_CReturns()
        {
            var mouse = InputSystem.AddDevice<Mouse>("PawsTestMouse"); var keys = InputSystem.AddDevice<Keyboard>("PawsTestKeys");
            try
            {
                var cam = (SeatCameraView)SeatCameraView.Create(new StubRig("fox", table.SeatRoot(0)));
                void Frame(MouseButton? b, Vector2 d, params Key[] k) { var s = new MouseState { delta = d }; if (b != null) s = s.WithButton(b.Value); InputSystem.QueueStateEvent(mouse, s); InputSystem.QueueStateEvent(keys, new KeyboardState(k)); InputSystem.Update(); cam.Step(mouse, keys, 1 / 60f); }
                Frame(null, new Vector2(80, 0)); Assert.AreEqual(0, cam.Look.Yaw, 1e-4f, "没按键不该转"); Frame(MouseButton.Left, new Vector2(80, 0)); Assert.AreEqual(0, cam.Look.Yaw, 1e-4f, "左键留给点牌");
                Frame(MouseButton.Right, new Vector2(80, 0)); float y = cam.Look.Yaw; Assert.Greater(y, 0); Frame(null, Vector2.zero); Assert.AreEqual(y, cam.Look.Yaw, 1e-4f, "松开后保持视角");
                cam.InputBlocked = true; Frame(MouseButton.Right, new Vector2(80, 0), Key.C); Frame(null, Vector2.zero); Assert.AreEqual(y, cam.Look.Yaw, 1e-4f, "菜单打开时不响应");
                cam.InputBlocked = false; Frame(null, Vector2.zero, Key.C); for (int i = 0; i < 60; i++) Frame(null, Vector2.zero); Assert.AreEqual(0, cam.Look.Yaw, .06f);
            }
            finally { InputSystem.RemoveDevice(mouse); InputSystem.RemoveDevice(keys); }
        }
        [Test] public void DefaultView_ShowsFan_AndOppositeFaceAndHands([Values(4, 5, 6)] int n, [Values(50f, 64f, 80f)] float fov)
        {
            var old = GameSettings.Current; GameSettings.Current = new GameSettings { FieldOfView = fov }; try {
            table.SetSeatCount(n); var rig = new StubRig("fox", table.SeatRoot(0)); var cam = SeatCameraView.Create(rig).Camera; cam.aspect = 16f / 9f;
            bool Sees(Transform s, Vector3 p) { var v = cam.WorldToViewportPoint(s.TransformPoint(p)); return v.z > 0 && v.x > .02f && v.x < .98f && v.y > .02f && v.y < .98f; }
            Assert.IsTrue(Sees(table.SeatRoot(0), SeatMetrics.Fan), "自己的牌扇");
            foreach (int i in new[] { n / 2, (n + 1) / 2 }) { var s = table.SeatRoot(i); Assert.IsTrue(Sees(s, SeatMetrics.HeadCenter + Vector3.up * .12f), "对面的脸"); Assert.IsTrue(Sees(s, SeatMetrics.FanHand), "右手"); Assert.IsTrue(Sees(s, SeatMetrics.For(SeatMetrics.FanHand, HandSide.Left)), "左手"); }
            } finally { GameSettings.Current = old; }
        }
        [Test] public void Settings_TakeEffect()
        {
            var old = GameSettings.Current; try
            {
                GameSettings.Current = new GameSettings(); var cam = (SeatCameraView)SeatCameraView.Create(new StubRig("fox", table.SeatRoot(0))); Assert.AreEqual(64, cam.Camera.fieldOfView, .01f);
                GameSettings.Current = new GameSettings { FieldOfView = 78, ReduceShake = true }; cam.UseSettings(); Assert.AreEqual(78, cam.Camera.fieldOfView, .01f); Assert.AreEqual(WorldTuning.RestPitch(78), cam.Look.Pitch, .01f);
                cam.Look.Drag(new Vector2(100, 0), 900, 1); float one = cam.Look.Yaw; cam.Recenter(); Assert.AreEqual(0, cam.Look.Yaw, "减少晃动时直接回正"); cam.Look.Drag(new Vector2(100, 0), 900, 2); Assert.AreEqual(one * 2, cam.Look.Yaw, .01f);
            }
            finally { GameSettings.Current = old; }
        }
        [Test] public void Pile_HoldsEightMessyCards()
        {
            float reach = 0; foreach (int turn in new[] { -25, 0, 25 }) { float a = turn * Mathf.Deg2Rad; reach = Mathf.Max(reach, SeatMetrics.CardWidth / 2 * Mathf.Cos(a) + SeatMetrics.CardHeight / 2 * Mathf.Abs(Mathf.Sin(a)) + .008f); }
            Assert.Less(reach, WorldTuning.TrayX - WorldTuning.TraySize, "歪 25 度的牌会压到账盘"); Assert.Less(SeatMetrics.CardHeight / 2 + .008f, WorldTuning.BellZ - .046f, "牌会压到桌铃");
            Assert.Greater(table.PlayPile.position.y, SeatMetrics.TableTop + .003f, "最底下一张要在垫子上面");
        }
    }
}
