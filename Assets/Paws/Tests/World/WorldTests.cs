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
        /// <summary>每个地方：外壳在、桌子和座位一模一样、主灯一样亮、没有碰撞体挡鼠标、零件数量有数、拆掉不留东西。</summary>
        [Test] public void EveryPlace_SameTable_DifferentRoom([Values("diner", "train", "terrace", "hotel")] string id)
        {
            var other = new GameObject("Other"); try
            {
                var t = TableView.Create(other.transform, 6, id); table.SetSeatCount(6); for (int i = 0; i < 6; i++) Assert.Less((t.SeatRoot(i).localPosition - table.SeatRoot(i).localPosition).magnitude, 1e-5f); Assert.Less((t.PlayPile.localPosition - table.PlayPile.localPosition).magnitude, 1e-5f);
                string shell = new[] { "Diner", "Train", "Terrace", "Hotel" }.Single(n => t.Root.Find(n) != null); Assert.AreEqual(id, shell.ToLower()); Assert.AreEqual(0, other.GetComponentsInChildren<Collider>(true).Length);
                Light Key(GameObject g) => g.GetComponentsInChildren<Light>().Single(l => l.name == "Key"); var a = Key(host); var b = Key(other); Assert.AreEqual(a.intensity, b.intensity); Assert.AreEqual(a.color, b.color); Assert.AreEqual(a.shadows, b.shadows); Assert.LessOrEqual(other.GetComponentsInChildren<Light>().Length, 9);
                var all = other.GetComponentsInChildren<MeshFilter>(); int tris = all.Sum(m => (int)m.sharedMesh.GetIndexCount(0) / 3); Debug.Log($"PAWS 场景 {id} {tris} 个三角形 {all.Length} 个零件"); Assert.Less(tris, 260000); Assert.Less(all.Length, 230); foreach (var m in all) foreach (var v in m.sharedMesh.vertices) Assert.IsFalse(float.IsNaN(v.x + v.y + v.z), m.name + " 有坏点");
            }
            finally { Object.DestroyImmediate(other); }
        }
        /// <summary>每个地方有自己的桌子。花样随便换，但桌面一样高、是平的、不漏光，桌边不出格，桌腿不戳动物的膝盖和脚。</summary>
        [Test] public void EveryPlace_HasItsOwnTable()
        {
            const float Top = SeatMetrics.TableTop, R = SeatMetrics.TableRadius; var looks = new System.Collections.Generic.HashSet<string>();
            foreach (var id in PlaceCatalog.All.Select(p => p.Id))
            {
                var o = new GameObject("Other"); try
                {
                    var t = TableView.Create(o.transform, 4, id).Root.Find("RoundTable"); var parts = t.GetComponentsInChildren<MeshFilter>(); int tris = 0; float solid = 0;
                    foreach (var f in parts)
                    {
                        var m = f.sharedMesh; var v = m.vertices; var x = m.triangles; tris += x.Length / 3; bool shades = f.GetComponent<MeshRenderer>().shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On; for (int i = 0; i < v.Length; i++) v[i] = f.transform.TransformPoint(v[i]);
                        foreach (var p in v)
                        {
                            float r = new Vector2(p.x, p.z).magnitude; string at = $"{id} {f.name} 离桌心 {r:F3} 高 {p.y:F3}"; Assert.LessOrEqual(r, R + .002f, at); Assert.GreaterOrEqual(p.y, -.0005f, at); Assert.LessOrEqual(p.y, Top + (r < WorldTuning.MatOuter ? .0012f : .0135f), at + "：高出桌面，牌会穿过去");
                            if (p.y < .10f) Assert.LessOrEqual(r, .58f, at + "：碰到脚"); if (p.y > .44f && p.y < .59f) Assert.LessOrEqual(r, .62f, at + "：碰到膝盖");
                        }
                        if (shades) for (int i = 0; i < x.Length; i += 3) { var n = Vector3.Cross(v[x[i + 1]] - v[x[i]], v[x[i + 2]] - v[x[i]]) / 2; if (n.y > 0 && v[x[i]].y > Top - .002f) solid += n.y; }
                    }
                    Assert.Greater(solid, Mathf.PI * R * R * .94f, id + " 的桌面有洞，灯光会漏到桌下"); Debug.Log($"PAWS 桌子 {id} {tris} 个三角形 {parts.Length} 块"); Assert.Less(tris, 40000, id); Assert.LessOrEqual(parts.Length, 10, id);
                    Assert.IsTrue(looks.Add(string.Join(" ", parts.Select(p => p.GetComponent<MeshRenderer>().sharedMaterial.name).OrderBy(n => n))), id + " 的桌子和别处一样");
                }
                finally { Object.DestroyImmediate(o); }
            }
        }
        [Test] public void UnknownPlace_IsTheDiner() { var o = new GameObject("Other"); try { Assert.IsNotNull(TableView.Create(o.transform, 4, "月球").Root.Find("Diner")); Assert.IsNotNull(table.Root.Find("Diner")); } finally { Object.DestroyImmediate(o); } }
        [Test] public void LongName_ShrinksToFit() { table.SetNamePlate(0, "一二三四五六七八九十甲乙"); var x = table.SeatRoot(0).GetComponentInChildren<Text>(); Assert.LessOrEqual(x.preferredWidth, ((RectTransform)x.transform.parent).sizeDelta.x * 1.03f); }

        [Test] public void Look_FollowsTheMouse_AndStaysInsideLimits()
        {
            const float Rest = 17; var a = new LookAngles(Rest); void Go(float x, float y, float speed = 1, bool calm = false) { a.Aim(new Vector2(x, y), speed, calm); for (int i = 0; i < 90; i++) { a.Tick(1 / 60f); Assert.LessOrEqual(Mathf.Abs(a.Yaw), WorldTuning.YawMax + .01f); } }
            Go(1, 1); Assert.AreEqual(WorldTuning.YawMax, a.Yaw, .05f); Assert.AreEqual(Rest - WorldTuning.LookUp, a.Pitch, .05f); Go(-5, -5); Assert.AreEqual(-WorldTuning.YawMax, a.Yaw, .05f); Assert.AreEqual(Rest + WorldTuning.LookDown, a.Pitch, .05f);
            a.Aim(Vector2.zero); a.Tick(1 / 60f); Assert.Greater(Mathf.Abs(a.Yaw), WorldTuning.YawMax * .7f, "转头应该是平滑的"); Go(0, 0); Assert.AreEqual(0, a.Yaw, .05f); Assert.AreEqual(Rest, a.Pitch, .05f);
            float last = 0; for (float x = .1f; x <= 1; x += .1f) { Go(x, 0); Assert.Greater(a.Yaw, last, "越靠边转得越多"); last = a.Yaw; }
            Go(.5f, 0); float one = a.Yaw; Go(.5f, 0, 2); Assert.Greater(a.Yaw, one * 1.5f, "调快以后转得更多"); Go(.5f, 0, 1, true); Assert.AreEqual(0, a.Yaw, .05f, "减少晃动时，中间一大块不转头"); Go(1, 0, 1, true); Assert.AreEqual(WorldTuning.YawMax, a.Yaw, .05f, "移到边上仍然看得到邻座");
        }
        [Test] public void MouseTurnsTheView_CardsStayPut_MenuHoldsStill()
        {
            var mouse = InputSystem.AddDevice<Mouse>("PawsTestMouse");
            try
            {
                var rig = new StubRig("fox", table.SeatRoot(1)); var cam = (SeatCameraView)SeatCameraView.Create(rig); var c = cam.Camera; Vector3 eye = c.transform.position; Vector3 Fan() => c.transform.InverseTransformPoint(rig.Anchor(RigAnchor.Fan).position); var fan = Fan();
                void Go(float x, float y, int n = 90) { for (int i = 0; i < n; i++) { InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width * x, Screen.height * y) }); InputSystem.Update(); cam.Step(mouse, 1 / 60f); } }
                InputSystem.QueueStateEvent(mouse, new MouseState()); InputSystem.Update(); cam.Step(mouse, 1); Assert.AreEqual(0, cam.Look.Yaw, 1e-3f, "鼠标还没动过，不该看向左下角");
                foreach (var p in new[] { new Vector2(.95f, .5f), new Vector2(.05f, .9f), new Vector2(.4f, .02f), new Vector2(.5f, .98f) })
                {
                    Go(p.x, p.y); if (p.x != .5f) Assert.Greater((p.x - .5f) * cam.Look.Yaw, 0, "鼠标在右边就往右转"); Assert.Less(Vector3.Distance(fan, Fan()), 1e-4f, "手牌在画面里的位置不能变"); Assert.Less(Vector3.Distance(eye, c.transform.position), 1e-4f, "眼睛不挪地方");
                    Assert.Less(Quaternion.Angle(c.transform.rotation, table.SeatRoot(1).rotation * cam.Look.Rotation), .01f);
                }
                Go(.9f, .5f); float y = cam.Look.Yaw; cam.InputBlocked = true; Go(.1f, .5f); Assert.AreEqual(y, cam.Look.Yaw, .05f, "菜单打开时停在原处"); cam.InputBlocked = false; Go(.5f, .5f); Assert.AreEqual(0, cam.Look.Yaw, .05f);
            }
            finally { InputSystem.RemoveDevice(mouse); }
        }
        /// <summary>鼠标一直往一边移，总能指到两边的邻座：头转过去以后，他落在画面里。</summary>
        [Test] public void Neighbours_CanBeReachedWithTheMouse([Values(4, 5, 6)] int n, [Values(50f, 64f, 80f)] float fov)
        {
            var old = GameSettings.Current; GameSettings.Current = new GameSettings { FieldOfView = fov }; try
            {
                table.SetSeatCount(n); var cam = (SeatCameraView)SeatCameraView.Create(new StubRig("fox", table.SeatRoot(0))); cam.Camera.aspect = 16f / 9f;
                for (int i = 1; i < n; i++)
                {
                    float best = 9; for (float x = -.96f; x <= .96f; x += .01f) { cam.LookNow(x, 0); var v = cam.Camera.WorldToViewportPoint(table.SeatRoot(i).TransformPoint(SeatMetrics.HeadCenter)); if (v.z > 0) best = Mathf.Min(best, Mathf.Abs(v.x * 2 - 1 - x)); }
                    Assert.Less(best, .05f, n + " 人桌，鼠标够不到座位 " + i);
                }
            } finally { GameSettings.Current = old; }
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
            }
            finally { GameSettings.Current = old; }
        }
        [Test] public void Pile_HoldsEightMessyCards()
        {
            float reach = 0; foreach (int turn in new[] { -25, 0, 25 }) { float a = turn * Mathf.Deg2Rad; reach = Mathf.Max(reach, SeatMetrics.CardWidth / 2 * Mathf.Cos(a) + SeatMetrics.CardHeight / 2 * Mathf.Abs(Mathf.Sin(a)) + .008f); }
            Assert.Less(reach, WorldTuning.ClothRadius, "歪 25 度的牌会伸出圆布"); Assert.Less(SeatMetrics.CardHeight / 2 + .008f, WorldTuning.BellZ - .046f, "牌会压到桌铃");
            Assert.Greater(table.PlayPile.position.y, SeatMetrics.TableTop + .003f, "最底下一张要在垫子上面");
        }
    }
}
