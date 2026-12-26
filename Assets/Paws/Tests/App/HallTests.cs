using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Paws.App;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;
using Object = UnityEngine.Object;

namespace Paws.Tests.App
{
    /// <summary>大堂：走得到、不穿墙、看得到别人、按 E 有用。不碰真鼠标。</summary>
    public class HallTests
    {
        const float Dt = 1f / 30, R = WalkMetrics.Radius; string dir; GameObject canvas; FlowApp app; HallScene hall; LocalRoomService rooms;
        static IHallView empty; static HashSet<Vector2Int> open;
        [OneTimeTearDown] public void End() { if (empty != null) Object.DestroyImmediate(empty.Root.gameObject); empty = null; open = null; }
        [TearDown] public void Down() { if (hall != null) Object.DestroyImmediate(hall.gameObject); if (canvas != null) { app.Show(null); Object.DestroyImmediate(canvas); Directory.Delete(dir, true); } canvas = null; hall = null; GameSettings.Apply(new GameSettings()); TableSession.Current = null; TableSession.Finished = null; }

        void Enter(string animal = "fox")
        {
            PawsBootstrap.Register(); dir = Path.Combine(Path.GetTempPath(), "paws_test_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); var c = FlowRunner.MakeCanvas(null); canvas = c.gameObject; app = new FlowApp(c, new FlowStore(dir) { FirstLanguage = "zh" }, rooms = new LocalRoomService(3)) { LoadScene = _ => { } };
            app.Me.Name = "团子"; app.Me.AnimalId = animal; app.Me.Done = true; rooms.Create("团子", animal, 6, RoomAccess.Code, null, app.Me.Look); rooms.Tick(.5f); hall = new GameObject("Hall").AddComponent<HallScene>(); hall.Build(app); app.AttachHall();
        }
        void Run(float s, HallInput i = default, Action each = null) { for (int n = Mathf.RoundToInt(s / Dt); n > 0; n--) { app.Tick(Dt); hall.Step(i, false, Dt); hall.Look(); each?.Invoke(); } }

        // ---- 地图 ----
        static IHallView Place() { if (empty == null) { PawsBootstrap.Register(); empty = PawsFactories.Hall(null); } return empty; }
        static Vector3 At(Vector2Int c) => new Vector3(c.x * .1f, 0, c.y * .1f);
        /// <summary>从大门口走得到的所有地方，十厘米一格。</summary>
        static HashSet<Vector2Int> Open()
        {
            if (open != null) return open; var map = Place().Map; open = new HashSet<Vector2Int>(); var next = new Queue<Vector2Int>(); var s = Place().Spawn(1).position; next.Enqueue(new Vector2Int(Mathf.RoundToInt(s.x * 10), Mathf.RoundToInt(s.z * 10))); open.Add(next.Peek());
            while (next.Count > 0) { var c = next.Dequeue(); foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }) { var n = c + d; if (Mathf.Abs(n.x) < 90 && Mathf.Abs(n.y) < 70 && !open.Contains(n) && map.Room(At(n)) >= R) { open.Add(n); next.Enqueue(n); } } } return open;
        }
        [Test] public void Spawn_SixSpots_ClearAndApart()
        {
            var all = Enumerable.Range(0, 6).Select(i => Place().Spawn(i).position).ToList(); foreach (var p in all) Assert.Greater(Place().Map.Room(p), R + .05f, p.ToString()); for (int i = 0; i < 6; i++) for (int k = 0; k < i; k++) Assert.Greater((all[i] - all[k]).magnitude, R * 2 + .2f);
        }
        /// <summary>每一处能按 E 的东西，都走得到跟前，正对着它时提示的就是它。</summary>
        [Test] public void EverySpot_CanBeReached_AndPicked()
        {
            var v = Place(); Assert.Greater(Open().Count, 4000, "大堂里走得开的地方太少"); foreach (var s in v.Spots)
            {
                var mid = (s.A + s.B) * .5f; int n = Open().Count(c => { var p = At(c); var d = mid - p; return d.magnitude < 2.5f && HallReach.Pick(v.Spots, p, d) == s; }); Assert.Greater(n, 25, s.Do + " " + s.Id + " 站得到的地方只有 " + n + " 格");
            }
            foreach (HallDo d in Enum.GetValues(typeof(HallDo))) Assert.IsTrue(v.Spots.Any(s => s.Do == d), d.ToString()); foreach (var g in GameCatalog.All) Assert.IsTrue(v.Spots.Any(s => s.Id == g.Id), g.Id); foreach (var p in PlaceCatalog.All) Assert.IsTrue(v.Spots.Any(s => s.Id == p.Id), p.Id); Assert.IsNull(HallReach.Pick(v.Spots, new Vector3(3.6f, 0, .6f), Vector3.forward));
        }
        /// <summary>跑着到处乱撞两分钟：不穿墙，不陷进家具，也不会卡死在一个地方。</summary>
        [TestCase(1)] [TestCase(2)] [TestCase(3)] public void RunAround_NeverThroughWalls(int seed)
        {
            var map = Place().Map; var r = new System.Random(seed); var w = new HallWalk(); w.Put(Place().Spawn(seed)); var seen = new HashSet<Vector2Int>(); float dt = seed == 3 ? .1f : Dt; float turn = 0; for (float t = 0; t < 120; t += dt)
            {
                if (r.NextDouble() < dt * 1.5) turn = (float)(r.NextDouble() * 2 - 1) * 900; if (r.NextDouble() < dt * 2) turn = 0; var was = w.At; w.Step(new HallInput { Move = Vector2.up, Run = true, Look = new Vector2(turn * dt * 4, 0) }, map, null, dt);
                Assert.Greater(map.Room(w.At), R - .003f, "陷进去了 " + w.At); Assert.Less(Mathf.Abs(w.At.x), 8); Assert.Less(Mathf.Abs(w.At.z), 6); Assert.Less((w.At - was).magnitude, WalkMetrics.Run * dt * 1.6f + .01f); seen.Add(new Vector2Int(Mathf.RoundToInt(w.At.x), Mathf.RoundToInt(w.At.z)));
            }
            Assert.Greater(seen.Count, 30, "两分钟只到过 " + seen.Count + " 处，卡住了");
        }
        [Test] public void Walls_SlideAlong_CornersStop()
        {
            var map = new WalkMap().Wall(new Vector2(-5, 2), new Vector2(5, 2)).Wall(new Vector2(3, -5), new Vector2(3, 5)); var p = Vector3.zero; for (int i = 0; i < 60; i++) p = map.Move(p, new Vector3(.02f, 0, .06f)); Assert.AreEqual(1.85f - R, p.z, .01f); Assert.AreEqual(1.2f, p.x, .03f, "贴着墙还能往边上滑"); for (int i = 0; i < 200; i++) p = map.Move(p, new Vector3(.05f, 0, .05f)); Assert.AreEqual(2.85f - R, p.x, .01f); Assert.AreEqual(1.85f - R, p.z, .01f);
            var far = map.Move(Vector3.zero, new Vector3(0, 0, 40)); Assert.Less(far.z, 1.9f, "一步跨得再大也不穿墙"); Assert.Greater((map.Move(Vector3.zero, Vector3.zero, R, new[] { new Vector3(.1f, 0, 0) }) - new Vector3(.1f, 0, 0)).magnitude, .12f, "和别人叠在一起时慢慢让开");
        }
        [Test] public void Walk_SpeedAndLook()
        {
            var map = new WalkMap(); var w = new HallWalk(); void Go(float s, HallInput i) { for (int n = Mathf.RoundToInt(s / Dt); n > 0; n--) w.Step(i, map, null, Dt); } Go(1, new HallInput { Move = Vector2.up }); var a = w.At; Go(1, new HallInput { Move = Vector2.up }); Assert.AreEqual(WalkMetrics.Walk, w.At.z - a.z, .03f); a = w.At; Go(1, new HallInput { Move = Vector2.up, Run = true }); Assert.Greater(w.At.z - a.z, WalkMetrics.Run * .85f);
            Go(1, default); a = w.At; Go(1, default); Assert.Less((w.At - a).magnitude, .005f, "松手就停"); Go(1, new HallInput { Move = new Vector2(1, 1) }); Assert.AreEqual(WalkMetrics.Walk, (w.At - a).magnitude, .35f, "斜着走不会更快");
            Go(1, new HallInput { Look = new Vector2(0, 500) }); Assert.That(w.Pitch, Is.InRange(-75, -60)); Go(2, new HallInput { Look = new Vector2(37, -500) }); Assert.That(w.Pitch, Is.InRange(60, 75)); Assert.That(w.Yaw, Is.InRange(-180, 180)); Assert.IsTrue(w.Spot.Same(new WalkSpot(w.At.x, w.At.z, w.Yaw, w.Pitch)));
        }

        // ---- 大堂里的人 ----
        /// <summary>虚拟玩家踱步的圈子：不碰家具，走得到。</summary>
        [Test] public void Strangers_StrollWhereThereIsRoom()
        {
            Enter(); Run(30); Assert.AreEqual(6, rooms.Room.Players.Count); var low = new Dictionary<int, float>(); for (float t = 0; t < 8; t += .1f) { rooms.Tick(.1f); foreach (var p in rooms.Room.Players.Where(p => !p.IsLocal)) { rooms.Where(p.Peer, out var s, out _); float room = hall.View.Map.Room(new Vector3(s.X, 0, s.Z)); low[p.Peer] = Mathf.Min(low.TryGetValue(p.Peer, out float l) ? l : 9, room); Assert.IsTrue(Open().Contains(new Vector2Int(Mathf.RoundToInt(s.X * 10), Mathf.RoundToInt(s.Z * 10))) || room >= R, "走不到 " + s.X + "," + s.Z); } } foreach (var l in low) Assert.Greater(l.Value, R, l.Key + " 号踱步时撞东西");
        }
        [Test] public void Friends_ComeIn_Walk_AndLeave()
        {
            Enter(); Assert.AreEqual(0, hall.Folk.Count()); float worst = 0; var was = new Dictionary<int, Vector3>(); Run(20, default, () => { foreach (var f in hall.Folk) { if (was.TryGetValue(f.Peer, out var w)) worst = Mathf.Max(worst, (f.At - w).magnitude); was[f.Peer] = f.At; } });
            Assert.AreEqual(rooms.Room.Players.Count - 1, hall.Folk.Count()); Assert.Greater(hall.Folk.Count(), 2); Assert.Less(worst, .06f, "走得一跳一跳的"); foreach (var f in hall.Folk) { Assert.AreEqual(f.Player.AnimalId, f.Walker.Rig.AnimalId); Assert.Greater(f.Walker.Speed, .2f); Assert.IsNotNull(hall.Voice.Speakers[f.Player.Seat]); } var names = hall.Hud.Canvas.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t => t.text).ToList(); foreach (var f in hall.Folk) CollectionAssert.Contains(names, f.Player.Name);
            var gone = rooms.Room.Players.First(p => !p.IsLocal); int before = hall.Folk.Count(); rooms.Kick(gone.Seat); Run(.2f); Assert.AreEqual(before - 1, hall.Folk.Count()); Assert.AreEqual(before - 1, hall.Voice.Speakers.Count); Assert.AreEqual(before, hall.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Walker_")), "走了的人要收干净，自己还在");
        }
        /// <summary>一秒来十五次、早一点晚一点到，看上去还是匀着走；站久了再起步也不会闪一下。</summary>
        [Test] public void Others_MoveSmoothly_ThroughUnevenNews()
        {
            PawsBootstrap.Register(); var root = new GameObject("Folk"); try
            {
                var f = new HallFolk(new SeatPlayer { Peer = 4, Seat = 1, AnimalId = "cat", Name = "猫" }); var r = new System.Random(5); float now = 0; WalkSpot At(float t) => new WalkSpot(t < 2 ? 0 : (t - 2) * WalkMetrics.Run, 0, 90); f.Hear(At(0), 1, 0); double stamp = 1; float next = 2; var last = Vector3.zero; float most = 0, least = 9; const float d = 1f / 60;
                for (; now < 4; now += d) { if (now >= next) { f.Hear(At(next), ++stamp, now); next += 1 / 15f + (float)(r.NextDouble() - .5) * .04f; } f.Step(root.transform, now, d); float step = (f.At - last).magnitude; last = f.At; most = Mathf.Max(most, step); if (now > 2.8f) least = Mathf.Min(least, step); }
                Assert.Less(most, WalkMetrics.Run * d * 1.55f, "一下子窜太远"); Assert.Greater(least, WalkMetrics.Run * d * .5f, "中间顿了一下"); Assert.Greater(f.At.x, 2 * WalkMetrics.Run - 1.0f, "落后太多");
                f.Hear(new WalkSpot(-6, 2, 0), ++stamp, now); f.Hear(new WalkSpot(-6, 2, 0), ++stamp, now + .01f); f.Step(root.transform, now + .2f, d); Assert.Less((f.At - new Vector3(-6, 0, 2)).magnitude, .01f, "隔得太远就直接过去，不滑一大段"); f.Remove(); Assert.IsFalse(f.Here); Assert.AreEqual(0, root.transform.childCount);
            }
            finally { Object.DestroyImmediate(root); }
        }

        // ---- 自己 ----
        [Test] public void Me_SeeMyBodyNotMyHead_MirrorShowsBoth()
        {
            Enter("rabbit"); Run(.2f); Assert.AreEqual(0, hall.Camera.cullingMask & 1 << 8); var head = hall.Body.Rig.Head.GetComponentsInChildren<Renderer>(); Assert.IsNotEmpty(head); Assert.IsTrue(head.All(r => r.gameObject.layer == 8), "自己的头不能挡住视线"); Assert.IsTrue(hall.Body.Root.GetComponentsInChildren<Renderer>().Any(r => r.gameObject.layer == 0), "低头看得到身子");
            Assert.AreEqual(WalkMetrics.EyeHeight, hall.Camera.transform.position.y, .02f); Assert.AreEqual(1, hall.GetComponentsInChildren<AudioListener>().Length); var mirror = hall.GetComponentsInChildren<Camera>(true).Where(c => c != hall.Camera).ToList(); Assert.IsTrue(mirror.All(c => (c.cullingMask & 1 << 8) != 0));
        }
        [Test] public void Me_ChangeOutfit_StaysInPlace()
        {
            Enter(); Run(1, new HallInput { Move = Vector2.up }); var at = hall.Me.At; var old = hall.Body; app.Use(HallDo.Mirror, ""); rooms.ChangeProfile("团子", "panda", new AnimalLook { Hat = "crown" }); Run(.1f); Assert.AreNotSame(old, hall.Body); Assert.AreEqual("panda", hall.Body.Rig.AnimalId); Assert.Less((hall.Body.Root.position - at).magnitude, .2f); Assert.AreEqual(1 + hall.Folk.Count(), hall.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Walker_"))); Assert.IsTrue(hall.Body.Rig.Head.GetComponentsInChildren<Renderer>().All(r => r.gameObject.layer == 8));
        }
        /// <summary>走到每一处跟前按 E，打开的是对的那一页。提示写的也是它。</summary>
        [Test] public void PressE_AtEverySpot()
        {
            Enter(); foreach (var s in hall.View.Spots.ToList())
            {
                var mid = (s.A + s.B) * .5f; var c = Open().Where(x => (At(x) - mid).magnitude < 2.4f && HallReach.Pick(hall.View.Spots, At(x), mid - At(x)) == s).OrderBy(x => (At(x) - mid).magnitude).First(); var d = mid - At(c); hall.Me.Put(new Pose(At(c), Quaternion.LookRotation(d))); Run(.4f); Assert.AreSame(s, hall.Spot, s.Do + s.Id); Assert.AreEqual(HallHud.Say(s), hall.Hud.Said);
                hall.Step(default, true, Dt); Assert.IsFalse(app.Walking, s.Do + s.Id); switch (s.Do) { case HallDo.Game: case HallDo.Place: Assert.IsInstanceOf<GamePage>(app.Page); break; case HallDo.Desk: Assert.IsInstanceOf<DeskPage>(app.Page); break; case HallDo.Mirror: Assert.IsInstanceOf<ProfilePage>(app.Page); break; default: Assert.IsTrue(app.DialogOpen); break; }
                Run(.1f); Assert.IsNull(hall.Spot, "开着页面时没有提示"); for (int i = 0; i < 3 && !app.Walking; i++) app.Escape(); Assert.IsTrue(app.Walking, s.Do + s.Id);
            }
        }
        [Test] public void Language_RewritesSignsAndHints()
        {
            Enter(); app.SetLanguage("de"); Run(.1f); hall.Me.Put(new Pose(new Vector3(0, 0, -5.1f), Quaternion.Euler(0, 180, 0))); Run(.3f); Assert.AreEqual(Lang.T("推门离开大酒店"), hall.Hud.Said); StringAssert.DoesNotContain("推门", hall.Hud.Said); var left = hall.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t => t.text).Where(t => t != "团子" && t.Any(c => c >= 0x3001 && c <= 0x9FFF)).ToList(); CollectionAssert.IsEmpty(left); app.SetLanguage("zh");
        }
        /// <summary>脚步声：每走一步响一次，站着不响。</summary>
        [Test] public void Footsteps_OnePerStep()
        {
            Enter(); hall.Me.Put(new Pose(new Vector3(5.5f, 0, 3.2f), Quaternion.Euler(0, 180, 0))); hall.Body.Put(hall.Me.At, 180); var s = hall.Body.Root.GetComponent<StepSounds>(); Run(1); Assert.AreEqual(0, s.Count); float from = hall.Body.Steps; Run(1.6f, new HallInput { Move = Vector2.up }); int n = s.Count; Assert.That(n, Is.InRange(4, 12)); Assert.AreEqual((hall.Body.Steps - from) * 2, n, 1.6f); Run(1); Assert.That(s.Count - n, Is.LessThan(2));
        }

        // ---- 走路的样子 ----
        static string[] Ids => AnimalCatalog.All.Select(a => a.Id).ToArray();
        /// <summary>每只动物都站得起来、走得动：踩着地的那只脚不打滑，两只脚都不会陷到地下，膝盖不散架。</summary>
        [Test] public void EveryAnimal_WalksWithoutSliding([ValueSource(nameof(Ids))] string id)
        {
            PawsBootstrap.Register(); foreach (float speed in new[] { WalkMetrics.Walk, WalkMetrics.Run })
            {
                var w = PawsFactories.Walkers.Create(id, null); try
                {
                    w.Put(Vector3.zero, 0); const float d = 1f / 60; var feet = w.Root.GetComponentsInChildren<Transform>().Where(t => t.name == "Foot").ToArray(); Assert.AreEqual(2, feet.Length); var last = feet.Select(f => f.position).ToArray(); float slip = 0, low = 9; int planted = 0;
                    for (int i = 0; i < 150; i++) { w.Step(new Vector3(0, 0, speed * i * d), 0, 0, d); for (int k = 0; k < 2; k++) { var p = feet[k].position; low = Mathf.Min(low, p.y); if (i > 60 && p.y < .085f && last[k].y < .085f) { planted++; slip += Mathf.Abs(p.z - last[k].z); } last[k] = p; } }
                    Assert.Greater(low, .035f, id + " 脚陷到地下 " + low); Assert.Greater(planted, 20, id); Assert.Less(slip / planted, speed * d * .35f, id + " 脚在打滑"); Assert.AreEqual(speed, w.Speed, .1f);
                }
                finally { Object.DestroyImmediate(w.Root.gameObject); }
            }
        }
        /// <summary>每套衣服站起来都做得出，没有空的零件。</summary>
        [Test] public void EveryOutfit_Stands()
        {
            PawsBootstrap.Register(); foreach (string animal in new[] { "fox", "penguin", "bear" }) foreach (var o in LookCatalog.Outfits) { var w = PawsFactories.Walkers.Create(AnimalCatalog.Find(animal).Id, null, new AnimalLook { Outfit = o.Id }); w.Step(Vector3.forward * .03f, 10, 5, Dt); foreach (var f in w.Root.GetComponentsInChildren<MeshFilter>(true)) Assert.IsNotNull(f.sharedMesh, animal + " " + o.Id + " " + f.name); Object.DestroyImmediate(w.Root.gameObject); }
        }
        /// <summary>六只动物加整个大堂，要画的面数不能太多。</summary>
        [Test] public void Budget()
        {
            Enter(); int Tris(Transform t) => t.GetComponentsInChildren<Renderer>().Sum(r => { var m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh; return m == null ? 0 : Enumerable.Range(0, m.subMeshCount).Sum(i => (int)m.GetIndexCount(i) / 3); }); int place = Tris(hall.View.Root), me = Tris(hall.Body.Root); Debug.Log($"PAWS 大堂 {place / 1000}k 面，一只动物 {me / 1000}k 面"); Assert.Less(place, 700000); Assert.Less(me, 450000);
        }
    }
}
