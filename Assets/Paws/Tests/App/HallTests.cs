using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Paws.App;
using Paws.Core;
using Paws.Flow;
using Paws.Hands;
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
            if (open == null) open = Flood(Place()); return open;
        }
        static HashSet<Vector2Int> Flood(IHallView v)
        {
            var map = v.Map; var open = new HashSet<Vector2Int>(); var next = new Queue<Vector2Int>(); var s = v.Spawn(1).position; next.Enqueue(new Vector2Int(Mathf.RoundToInt(s.x * 10), Mathf.RoundToInt(s.z * 10))); open.Add(next.Peek());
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
            foreach (HallDo d in Enum.GetValues(typeof(HallDo))) Assert.IsTrue(v.Spots.Any(s => s.Do == d), d.ToString()); Assert.AreEqual(2, v.Spots.Where(s => s.Do == HallDo.Game).Select(s => s.Id).Distinct().Count(), "大堂里只有两张桌：二十一点，和别的游戏都在上面开的大桌"); Assert.IsTrue(v.Spots.Any(s => s.Id == GameCatalog.Blackjack)); Assert.GreaterOrEqual(v.Spots.Count(s => s.Do == HallDo.Game && s.Id == ""), 3, "大桌两条、黑板一条"); foreach (var p in PlaceCatalog.All) Assert.IsTrue(v.Spots.Any(s => s.Id == p.Id), p.Id); Assert.IsNull(HallReach.Pick(v.Spots, new Vector3(3.6f, 0, .6f), Vector3.forward));
        }
        /// <summary>接进来再多小游戏，大堂也还是那两张桌：路不会少，大桌上最多摊开八份牌，没有自己的牌的摊扑克牌。</summary>
        [Test] public void ManyPluggedGames_AllShareTheBigTable()
        {
            int before = Open().Count, spots = Place().Spots.Count; using (new ExtraGames(9))
            {
                PawsBootstrap.Register(); var v = PawsFactories.Hall(null); try
                {
                    Assert.AreEqual(before, Flood(v).Count, "多了游戏，路却变了"); Assert.AreEqual(spots, v.Spots.Count); var spread = v.Root.Find("Spread"); Assert.AreEqual(8, spread.childCount); var on = GameCatalog.All.Where(g => g.Id != GameCatalog.Blackjack).Take(8).ToList(); for (int i = 0; i < 8; i++)
                    {
                        Assert.AreEqual("Game_" + on[i].Id, spread.GetChild(i).name); var cards = spread.GetChild(i).GetComponentsInChildren<MeshRenderer>(); Assert.GreaterOrEqual(cards.Length, 3); foreach (var c in cards) { var p = c.transform.position; Assert.That(p.y, Is.InRange(SeatMetrics.TableTop, SeatMetrics.TableTop + .02f), "要平放在桌面上"); Assert.Less(new Vector2(p.x + 4.3f, p.z - 1.2f).magnitude, 1.12f, "不能搭到桌边外面"); }
                    }
                }
                finally { Object.DestroyImmediate(v.Root.gameObject); }
            }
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
            var gone = rooms.Room.Players.First(p => !p.IsLocal); int before = hall.Folk.Count(); rooms.Kick(gone.Seat); Run(.2f); Assert.AreEqual(before - 1, hall.Folk.Count()); Assert.AreEqual(before - 1, hall.Voice.Speakers.Count); Assert.AreEqual(before + 1, hall.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Walker_")), "走了的人要收干净，自己和庄家还在");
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
            Enter(); Run(1, new HallInput { Move = Vector2.up }); var at = hall.Me.At; var old = hall.Body; app.Use(HallDo.Mirror, ""); rooms.ChangeProfile("团子", "panda", new AnimalLook { Hat = "crown" }); Run(.1f); Assert.AreNotSame(old, hall.Body); Assert.AreEqual("panda", hall.Body.Rig.AnimalId); Assert.Less((hall.Body.Root.position - at).magnitude, .2f); Assert.AreEqual(2 + hall.Folk.Count(), hall.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Walker_"))); Assert.IsTrue(hall.Body.Rig.Head.GetComponentsInChildren<Renderer>().All(r => r.gameObject.layer == 8));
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
            Enter(); app.SetLanguage("de"); Run(.1f); hall.Me.Put(new Pose(new Vector3(0, 0, -5.1f), Quaternion.Euler(0, 180, 0))); Run(.3f); Assert.AreEqual(Lang.T("推门离开大酒店"), hall.Hud.Said); StringAssert.DoesNotContain("推门", hall.Hud.Said); var left = hall.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t => t.text).Where(t => t != "团子" && t.Any(c => c >= 0x3001 && c <= 0x9FFF)).ToList(); CollectionAssert.IsEmpty(left); foreach (string l in new[] { "de", "en", "zh" }) { app.SetLanguage(l); Run(.1f); Assert.That(hall.Hud.KeysWide, Is.InRange(200, HallHud.KeysMost), l + " 左下角的按键排不下"); }
        }
        /// <summary>脚步声：每走一步响一次，站着不响。</summary>
        [Test] public void Footsteps_OnePerStep()
        {
            Enter(); hall.Me.Put(new Pose(new Vector3(5.5f, 0, 3.2f), Quaternion.Euler(0, 180, 0))); hall.Body.Put(hall.Me.At, 180); var s = hall.Body.Root.GetComponent<StepSounds>(); Run(1); Assert.AreEqual(0, s.Count); float from = hall.Body.Steps; Run(1.6f, new HallInput { Move = Vector2.up }); int n = s.Count; Assert.That(n, Is.InRange(4, 12)); Assert.AreEqual((hall.Body.Steps - from) * 2, n, 1.6f); Run(1); Assert.That(s.Count - n, Is.LessThan(2));
        }

        // ---- 坐下 ----
        static readonly HallInput Space = new HallInput { Space = true };
        HallSeat Beside(HallSeat s) { hall.Me.Put(new Pose(s.Out, Quaternion.LookRotation(s.At - s.Out))); Run(.2f); return s; }
        /// <summary>每个位子站起来都有地方站，走得到大门口；编号从 1 接着排，前六个是二十一点的吧凳。</summary>
        [Test] public void EverySeat_HasRoomToGetUp()
        {
            var v = Place(); Assert.AreEqual(8 + 8 + Felt21.Chairs, v.Seats.Count); for (int i = 0; i < v.Seats.Count; i++)
            {
                var s = v.Seats[i]; Assert.AreEqual(i + 1, s.No); Assert.AreEqual(i < WalkSpot.Stools, s.Game == GameCatalog.Blackjack); if (s.Game != "") Assert.AreEqual(i, s.Chair); Assert.GreaterOrEqual(v.Map.Room(s.Out), R - .001f, i + " 站起来会陷进家具"); Assert.Less((s.Out - s.At).magnitude, 1.4f, i.ToString());
                Assert.IsTrue(Open().Any(c => (At(c) - s.Out).magnitude < .16f), $"{i} 站起来走不出去：坐 {s.At}，站 {s.Out}，最近的走道 {Open().Select(At).OrderBy(p => (p - s.Out).sqrMagnitude).First()}"); Assert.AreSame(s, HallReach.Sit(v.Seats, s.Out, s.At - s.Out), i + " 站在旁边看着它，按空格应该坐它");
            }
        }
        /// <summary>圆沙发、桌边的椅子：按空格坐下，眼睛低一点，还能转头看；一走就站起来，站在空地上。</summary>
        [Test] public void Space_SitsDown_WalkingGetsUp()
        {
            Enter(); foreach (var s in new[] { hall.View.Seats.First(x => x.Game == "" && x.RestZ <= 0), hall.View.Seats.First(x => x.Game == "" && x.RestZ > 0) })
            {
                Beside(s); Assert.AreSame(s, hall.Near); Assert.AreEqual("坐下", hall.Hud.SitSaid); float high = hall.Camera.transform.position.y; hall.Step(Space, false, Dt); Run(1); Assert.AreSame(s, hall.Me.Seat); Assert.AreEqual("站起来", hall.Hud.SitSaid); Assert.Less((hall.Me.At - s.At).magnitude, .02f); Assert.Greater(hall.Body.Sat, .97f); Assert.Less(hall.Camera.transform.position.y, high - .05f); Assert.AreEqual(s.No, hall.Me.Spot.Seat); Assert.IsNull(hall.Spot, "坐着时不提示按 E");
                Run(.3f); Assert.Less(Mathf.Abs(Mathf.DeltaAngle(s.Yaw, hall.Me.Yaw)), 6, "坐下以后自己转到朝外"); float yaw = hall.Me.Yaw; Run(.5f, new HallInput { Look = new Vector2(30, 0) }); Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(yaw, hall.Me.Yaw)), 10); Run(6, new HallInput { Look = new Vector2(60, 0) }); Assert.Less(Mathf.Abs(Mathf.DeltaAngle(s.Yaw, hall.Me.Yaw)), 118, "头不会拧到背后去"); Assert.AreSame(s, hall.Me.Seat);
                Run(.1f, new HallInput { Move = Vector2.up }); Assert.IsNull(hall.Me.Seat); Run(.8f); Assert.GreaterOrEqual(hall.View.Map.Room(hall.Me.At), R - .01f); Assert.Less(hall.Body.Sat, .02f); Assert.AreEqual(0, hall.Me.Spot.Seat);
            }
        }

        // ---- 跳、抽烟 ----
        void Clear() { hall.Me.Put(new Pose(new Vector3(0, 0, -4.2f), Quaternion.identity)); Run(.3f); Assert.IsNull(hall.Near, "这里不该有位子"); }
        /// <summary>跟前没有位子，空格就是跳：跳得起来、落得下来、在空中不能再跳，快落地时按的那一下算数。</summary>
        [Test] public void Space_Jumps_WhereNoSeat()
        {
            Enter(); Clear(); var at = hall.Me.At; float eye = hall.Camera.transform.position.y, top = 0, air = 0; var feet = hall.Body.Root.GetComponentsInChildren<Transform>().Where(t => t.name == "Foot").ToArray(); var steps = hall.Body.Root.GetComponent<StepSounds>(); void Watch() { top = Mathf.Max(top, hall.Me.At.y); if (!hall.Me.Grounded) air += Dt; foreach (var x in feet) Assert.Greater(x.position.y, .035f, "脚陷到地下"); }
            hall.Step(Space, false, Dt); hall.Look(); Watch(); Assert.IsFalse(hall.Me.Grounded); Run(.2f, default, Watch); Assert.Greater(hall.Camera.transform.position.y, eye + .25f, "眼睛跟着上去"); Assert.Greater(hall.Me.Spot.High, .25f); hall.Step(Space, false, Dt); Watch(); Run(1, default, Watch);
            Assert.AreEqual(WalkMetrics.JumpHigh, top, .02f, "在空中又跳了一次"); Assert.That(air, Is.InRange(.45f, .65f)); Assert.IsTrue(hall.Me.Grounded); Assert.AreEqual(at, hall.Me.At); Assert.AreEqual(1, hall.Body.Landings); Assert.AreEqual(1, steps.Thuds); Assert.AreEqual(eye, hall.Camera.transform.position.y, .01f); Assert.Less(Mathf.Abs(hall.Body.Dip), .003f);
            hall.Step(Space, false, Dt); for (int i = 0; i < 9 || i < 60 && hall.Me.At.y > .24f; i++) hall.Step(default, false, Dt); Assert.IsFalse(hall.Me.Grounded); hall.Step(Space, false, Dt); Run(.35f); Assert.IsFalse(hall.Me.Grounded, "快落地时按的空格，落地就该再跳"); Run(1); Assert.AreEqual(3, hall.Body.Landings);
        }
        /// <summary>一边跑一边乱跳，也穿不过墙和家具；从椅子上按空格是站起来，不会弹起来。</summary>
        [Test] public void Jumping_NeverThroughWalls_AndNotFromChairs()
        {
            var map = Place().Map; var me = new HallWalk(); me.Put(empty.Spawn(0)); var r = new System.Random(8); var none = new Vector3[0]; int jumps = 0; for (int i = 0; i < 9000; i++) { bool hop = r.Next(12) == 0; if (hop && me.Grounded) jumps++; me.Step(new HallInput { Move = Vector2.up, Run = true, Space = hop, Look = new Vector2((float)(r.NextDouble() - .47) * 90, 0) }, map, none, 1 / 60f); Assert.GreaterOrEqual(map.Room(me.At), R - .02f, me.At.ToString()); Assert.That(me.At.y, Is.InRange(0, WalkMetrics.JumpHigh + .01f)); } Assert.Greater(jumps, 50);
            Enter(); var s = Beside(hall.View.Seats.First(x => x.Game == "")); hall.Step(Space, false, Dt); Run(1); Assert.AreSame(s, hall.Me.Seat); hall.Step(Space, false, Dt); float top = 0; Run(1, default, () => top = Mathf.Max(top, hall.Me.At.y)); Assert.IsNull(hall.Me.Seat); Assert.AreEqual(0, top); Assert.AreEqual(0, hall.Body.Landings);
        }
        GameObject Stick => hall.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Cigarette")?.gameObject;
        /// <summary>按住 Q 一口一口抽；走着、坐着、换衣服都接着抽；松开就收起来。</summary>
        [Test] public void Q_SmokesWhileHeld()
        {
            Enter(); Clear(); var q = new HallInput { Smoke = true }; Run(1); Assert.IsNull(Stick, "没抽过就不该有烟"); Run(3, q); Assert.IsTrue(hall.Me.Spot.Smoke); Assert.IsTrue(hall.Smoke.Out); Assert.IsTrue(Stick.activeSelf); Assert.AreEqual(1, hall.Body.Smoke.Puffs); Assert.Greater(hall.Smoke.Live, 0, "吐出来的烟"); Run(11, new HallInput { Move = new Vector2(.4f, 0), Smoke = true }); Assert.That(hall.Body.Smoke.Puffs, Is.InRange(3, 4));
            Beside(hall.View.Seats.First(x => x.Game == "")); hall.Step(new HallInput { Space = true, Smoke = true }, false, Dt); Run(1.5f, q); Assert.IsNotNull(hall.Me.Seat); Assert.IsTrue(hall.Smoke.Out, "坐着也能抽"); rooms.ChangeProfile("团子", "panda", new AnimalLook { Hat = "crown" }); Run(1.2f, q); Assert.IsTrue(hall.Smoke.Out, "换了打扮，烟还在"); Assert.AreEqual(1, hall.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Cigarette"), "换下来的那支要收干净");
            Run(1.1f); Assert.IsFalse(hall.Me.Spot.Smoke); Assert.IsFalse(hall.Smoke.Out, "松开一秒就收好了"); Run(2); Assert.IsFalse(Stick.activeSelf); Run(2); Assert.AreEqual(0, hall.Smoke.Live); Run(.1f, q); Run(.5f); Assert.IsFalse(hall.Smoke.Out, "碰一下就松开，不会拿着一支");
        }
        /// <summary>每只动物嘴长得不一样，头还会转：吸的时候烟嘴都要碰着嘴，烟头朝外，手不会从脸里穿过去。</summary>
        [Test] public void EveryAnimal_CigaretteMeetsTheMouth([ValueSource(nameof(Ids))] string id)
        {
            PawsBootstrap.Register(); foreach (bool sits in new[] { false, true }) foreach (float yaw in new[] { -60f, 0, 60 })
            {
                var w = PawsFactories.Walkers.Create(id, null); try
                {
                    if (sits) w.Seat = new HallSeat(); w.Put(Vector3.zero, 0); w.Smoking = true; float near = 9, off = 0; for (float t = 0; t < 1.7f; t += 1 / 60f) { w.Step(Vector3.zero, yaw, 0, 1 / 60f); var s = w.Smoke; if (s.Heat < .9f) continue; near = Mathf.Min(near, (s.At.position - s.At.rotation * Vector3.forward * HandsTuning.CigHold - w.Rig.Anchor(RigAnchor.Mouth).position).magnitude); off = Vector3.Angle(s.At.rotation * Vector3.forward, s.Way); }
                    Assert.Less(near, .03f, id + (sits ? " 坐着" : " 站着") + "头转 " + yaw + " 度时烟没碰到嘴"); Assert.Less(off, 40, id + " 烟头歪到一边去了");
                }
                finally { Object.DestroyImmediate(w.Root.gameObject); }
            }
        }
        /// <summary>朋友那边：一秒只来十几次消息，早一点晚一点，看上去照样是跳了一下；手里的烟也看得到。</summary>
        [Test] public void Others_SeeMeJumpAndSmoke()
        {
            PawsBootstrap.Register(); var root = new GameObject("Folk"); try
            {
                var f = new HallFolk(new SeatPlayer { Peer = 4, Seat = 1, AnimalId = "cat", Name = "猫" }); var r = new System.Random(3); const float d = 1f / 60, from = 2.03f; WalkSpot At(float t) { float u = t - from; return new WalkSpot(0, 0, 90, 0, 0, u < 0 ? 0 : Mathf.Max(0, WalkMetrics.JumpSpeed * u - .5f * WalkMetrics.Gravity * u * u), t > 3); }
                f.Hear(At(0), 1, 0); double stamp = 1; float next = 1.9f, top = 0, most = 0, last = 0; for (float now = 0; now < 7; now += d) { if (now >= next) { f.Hear(At(next), ++stamp, now); next += 1 / 15f + (float)(r.NextDouble() - .5) * .04f; } f.Step(root.transform, now, d); f.Puff(d); top = Mathf.Max(top, f.At.y); most = Mathf.Max(most, Mathf.Abs(f.At.y - last)); last = f.At.y; if (now < 3) Assert.IsFalse(f.Walker.Smoke.Out); }
                Assert.That(top, Is.InRange(.35f, .43f)); Assert.Less(most, WalkMetrics.JumpSpeed * d * 1.9f, "上下一顿一顿的"); Assert.AreEqual(0, f.At.y); Assert.AreEqual(1, f.Walker.Landings); Assert.IsTrue(f.Walker.Smoke.Out); Assert.GreaterOrEqual(f.Walker.Smoke.Puffs, 1); Assert.IsTrue(root.GetComponentsInChildren<Transform>().Any(t => t.name == "Cigarette")); f.Remove(); Assert.AreEqual(0, root.transform.childCount, "人走了，烟也要收干净");
            }
            finally { Object.DestroyImmediate(root); }
        }

        // ---- 互相揍人 ----
        int NearFriend() { var f = hall.Folk.First(x => x.Seat == null); var p = f.At; for (int i = 0; i < 36; i++) { var d = Quaternion.Euler(0, i * 10, 0) * Vector3.forward; var at = p + d * 1.3f; if (hall.View.Map.Room(at) < R + .05f) continue; hall.Me.Put(new Pose(at, Quaternion.LookRotation(-d))); Run(.1f); if (hall.Near == null) return f.Peer; } Assert.Fail("旁边没有空地"); return 0; }
        static readonly HallInput Fist = new HallInput { Punch = true };
        /// <summary>大堂里走近一位看着他按右键：揍得到，脸上青 3 秒就没了，手臂变回来；太远、没对着人就不打，说一声。</summary>
        [Test] public void Punch_InTheLobby()
        {
            Enter(); Clear(); hall.Step(Fist, false, Dt); Run(.4f); Assert.AreEqual(0, hall.Fight.Hits); for (float t = 0; t < 60 && !hall.Folk.Any(f => f.Seat == null); t += 1) Run(1); int who = NearFriend(); var body = hall.Folk.First(f => f.Peer == who).Walker; hall.Step(Fist, false, Dt); Assert.IsTrue(hall.Fight.Busy(Peer)); Run(.45f); Assert.AreEqual(1, hall.Fight.Hits); Assert.Greater(hall.Fight.Blue(who), 2);
            Run(.8f); Assert.AreEqual(Vector3.one, hall.Body.Rig.Arm(HandSide.Right).Elbow.localScale); Run(3.2f); Assert.AreEqual(0, hall.Fight.Blue(who)); Assert.AreEqual(Chips.Start, rooms.Room.Me.Chips);
            int hits = hall.Fight.Hits; hall.Fight.Punch(who, Peer); Run(.4f); Assert.Greater(hall.Fight.Hits, hits); Assert.Greater(hall.Fight.Blue(Peer), 2, "朋友也揍得到我"); foreach (var film in hall.Body.Rig.Head.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Bruise")) Assert.AreEqual(film.parent.gameObject.layer, film.gameObject.layer, "自己的镜头不该看到自己脸上的淤青");
        }
        /// <summary>抽着烟、坐在二十一点桌边也能揍，鼠标指着谁揍谁；牌和注都不动。</summary>
        [Test] public void Punch_AtTheTwentyTable_WhileSmoking()
        {
            Enter(); for (float t = 0; t < 60 && !hall.Folk.Any(); t += 1) Run(1); int who = hall.Folk.First().Peer; SitAt(1); rooms.SeatFriend(who, 4); Run(1.5f); Assert.IsTrue(At21(hall.Folk.First(f => f.Peer == who).Seat)); int bet = T.Of(Peer).Bet;
            Vector2 aim = default; var q = new HallInput { Smoke = true }; bool Seek() { if (hall.Fight.At((aim + Vector2.one) * .5f, 5) == who) return true; for (float x = -1; x <= 1; x += .05f) for (float y = -1; y <= 1; y += .05f) if (hall.Fight.At((new Vector2(x, y) + Vector2.one) * .5f, 5) == who) { aim = new Vector2(x, y); return false; } return false; }
            for (int n = 0; n < 60 && !Seek(); n++) { q.Aim = aim; Run(.1f, q); } Run(1.5f, q); if (!Seek()) { q.Aim = aim; Run(.03f, q); } Assert.AreEqual(who, hall.Fight.At((aim + Vector2.one) * .5f, 5), "坐在一桌该指得到");   // 鼠标一动镜头也跟着转，来回找几次
            Assert.IsTrue(hall.Smoke.Out); hall.Step(new HallInput { Smoke = true, Aim = aim, Punch = true }, false, Dt); Run(.45f, q); Assert.AreEqual(1, hall.Fight.Hits); Assert.Greater(hall.Fight.Blue(who), 2); Run(1.2f, q); Assert.IsTrue(hall.Smoke.Out, "打完接着抽"); Assert.AreEqual(bet, T.Of(Peer).Bet);
        }
        static bool At21(HallSeat s) => s != null && s.Game == GameCatalog.Blackjack;

        // ---- 二十一点 ----
        TwentyTable T => rooms.Twenty; int Peer => rooms.Room.Me.Peer; HallSeat Stool(int c) => hall.View.Seats.First(s => s.Game == GameCatalog.Blackjack && s.Chair == c);
        void SitAt(int chair) { Beside(Stool(chair)); Assert.AreSame(Stool(chair), hall.Near); Assert.AreEqual("坐下玩二十一点", hall.Hud.SitSaid); hall.Step(Space, false, Dt); Run(.8f); Assert.AreEqual(chair, T.ChairOf(Peer)); Assert.AreSame(Stool(chair), hall.Me.Seat); }
        bool MyTurn => T.Phase == TwentyPhase.Turns && !T.Busy && T.Turn == T.ChairOf(Peer) && T.Now != null && !T.Now.Done;
        /// <summary>只按底下的按钮，打到 done 为止。每一步都看看桌上摆的牌和名单对不对得上。</summary>
        void ByButtons(Func<bool> done, float most = 200)
        {
            for (float t = 0; t < most && !done(); t += .2f)
            {
                if (T.Phase == TwentyPhase.Bets && !T.Of(Peer).Ready) Assert.IsTrue(hall.Table.Press('E'), hall.Table.Status); else if (T.Phase == TwentyPhase.Insurance && !T.Of(Peer).Asked) Assert.IsTrue(hall.Table.Press('2')); else if (MyTurn) Assert.IsTrue(hall.Table.Press(T.Now.Total < 15 ? '1' : '2'), hall.Table.Keys);
                Run(.2f); Assert.AreEqual(T.House.Count + T.Seats.Sum(s => s.Hands.Sum(h => h.Cards.Count)), hall.Desk.CardsOut);
            }
            Assert.IsTrue(done(), T.Phase + " 等不到");
        }
        [Test] public void Twenty_FiveHands_ByButtons()
        {
            Enter(); SitAt(2); var me = rooms.Room.Me; var ui = hall.Table; Assert.IsTrue(ui.Open); Assert.AreEqual("9,500", ui.Money, "先替你摆好 500"); Assert.AreEqual(1, hall.Desk.PilesOut); Assert.IsTrue(ui.Press('C')); Run(.1f); Assert.AreEqual(0, T.Of(Peer).Bet); StringAssert.DoesNotContain("E", ui.Keys, "一个都没押，不能按好了"); Assert.IsFalse(ui.Press('E'));
            Assert.IsTrue(ui.Press('3')); Assert.IsTrue(ui.Press('2')); Assert.IsTrue(ui.Press('1')); Run(.1f); Assert.AreEqual(1600, T.Of(Peer).Bet, "连着点，一个都不漏"); Assert.AreEqual("8,400", ui.Money); Assert.IsTrue(ui.Press('V')); Run(.1f); Assert.AreEqual(10000, T.Of(Peer).Bet); Assert.IsTrue(ui.Press('C')); Run(.1f); Assert.IsTrue(ui.Press('3')); Run(.1f); Assert.AreEqual("elephant", hall.Desk.Dealer.Rig.AnimalId);
            int hands = 0; var was = T.Phase; ByButtons(() => { if (T.Phase == TwentyPhase.Pay && was != TwentyPhase.Pay) hands++; was = T.Phase; return T.Phase == TwentyPhase.Report; }); Run(.2f); Assert.AreEqual(TwentyTable.Hands, hands); Assert.IsTrue(ui.Ranking); Assert.AreEqual(Chips.Start + T.Of(Peer).Net, me.Worth); Assert.AreEqual("ER", new string(ui.Keys.OrderBy(c => c).ToArray()));
            Run(2.5f); Assert.AreEqual((0, 0, 0), (hall.Desk.CardsOut, hall.Desk.PilesOut, hall.Desk.Leaving), "桌上收干净"); Assert.IsTrue(ui.Press('E')); Run(.3f); Assert.AreEqual(TwentyPhase.Bets, T.Phase); Assert.IsFalse(ui.Ranking); Run(3, new HallInput { Smoke = true }); Assert.IsTrue(hall.Smoke.Out, "在牌桌边也能抽"); Assert.GreaterOrEqual(T.ChairOf(Peer), 0, "按 Q 不会下桌"); Run(.1f); Assert.AreEqual(TwentyPhase.Bets, T.Phase); hall.Step(Space, false, Dt); Run(1); Assert.IsNull(hall.Me.Seat); Assert.Less(T.ChairOf(Peer), 0); Assert.AreEqual(TwentyPhase.Idle, T.Phase); Assert.IsFalse(ui.Open); Assert.GreaterOrEqual(hall.View.Map.Room(hall.Me.At), R - .01f); Assert.AreEqual(Chips.Say(me.Chips), ui.Money.Replace("欠酒店 2,000", ""));
        }
        /// <summary>打到一半起身：那手自动停在那里打完，打完位子空出来；这期间不能换坐别的凳子，坐回原来那张可以。</summary>
        [Test] public void Twenty_LeaveMidHand_FinishesForMe()
        {
            Enter(); SitAt(1); ByButtons(() => MyTurn); int bet = T.Of(Peer).Hands[0].Bet, had = rooms.Room.Me.Chips + bet; hall.Step(Space, false, Dt); Run(.6f); Assert.IsNull(hall.Me.Seat); Assert.IsTrue(T.Seats[1].Gone); Assert.AreEqual(had - bet, rooms.Room.Me.Chips); Beside(Stool(3)); Assert.AreNotSame(Stool(3), hall.Near, "上一手还没打完"); Beside(Stool(1)); Assert.AreSame(Stool(1), hall.Near);
            float t = 0; for (; t < 40 && T.Phase != TwentyPhase.Idle; t += .5f) Run(.5f); Assert.AreEqual(TwentyPhase.Idle, T.Phase); Assert.IsTrue(T.Seats[1].Empty); Assert.That(rooms.Room.Me.Chips, Is.EqualTo(had - bet).Or.EqualTo(had).Or.EqualTo(had + bet)); SitAt(3);
        }
        /// <summary>有人叫大家来玩二十一点：数完都坐到吧凳上，还在大堂里；有人的凳子坐不了。</summary>
        [Test] public void Twenty_CalledTogether_EveryoneSits()
        {
            Enter(); Run(8); int n = rooms.Room.Players.Count; Assert.Greater(n, 2); Assert.IsTrue(rooms.Call(GameCatalog.Blackjack, "hotel", 6, true).Ok); Run(RoomState.CallSeconds + 1.2f); Assert.IsTrue(app.AtHall); Assert.AreEqual(RoomPhase.Lobby, rooms.Room.Phase); Assert.AreEqual(n, T.Seats.Count(s => !s.Empty)); Assert.AreEqual(T.ChairOf(Peer), hall.Me.Seat.Chair); Assert.IsTrue(hall.Table.Open);
            foreach (var f in hall.Folk) { Assert.IsNotNull(f.Seat, f.Player.Name); Assert.AreEqual(T.ChairOf(f.Peer), f.Seat.Chair); Assert.Greater(f.Walker.Sat, .9f); } Assert.AreEqual(n, hall.Folk.Select(f => f.Seat.Chair).Append(hall.Me.Seat.Chair).Distinct().Count()); hall.Step(Space, false, Dt); Run(.8f); Assert.IsNull(hall.Me.Seat, "不想玩，按空格就起来，不会又被按回去"); var taken = hall.Folk.First().Seat; Assert.IsTrue(hall.Taken(taken));
        }
        /// <summary>没有人时庄家也站在桌子后面，手和脚都不碰桌子外面的人；走近了打声招呼。</summary>
        [Test] public void Dealer_StandsBehindTheTable()
        {
            Enter(); Run(.3f); var d = hall.Desk.Dealer; Assert.IsNotNull(d); var at = hall.View.Table21.InverseTransformPoint(d.Root.position); Assert.Less(at.z, -Felt21.Back - .2f); Assert.GreaterOrEqual(hall.View.Map.Room(d.Root.position), -R, "站在桌子里面了"); Assert.AreEqual("", hall.Desk.Line); hall.Me.Put(new Pose(new Vector3(-4.9f, 0, -3.35f), Quaternion.Euler(0, -90, 0))); Run(.4f); Assert.AreEqual("来玩两手？", hall.Desk.Line); Run(4); Assert.AreEqual("", hall.Desk.Line);
            Assert.IsFalse(Open().Any(c => (At(c) - d.Root.position).magnitude < .45f), "客人走不到庄家身上");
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
            Enter(); int Tris(Transform t) => t.GetComponentsInChildren<Renderer>().Sum(r => { var m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh; return m == null ? 0 : Enumerable.Range(0, m.subMeshCount).Sum(i => (int)m.GetIndexCount(i) / 3); }); int place = Tris(hall.View.Root), me = Tris(hall.Body.Root); Run(.2f); int dealer = Tris(hall.Desk.Dealer.Root); Debug.Log($"PAWS 大堂 {place / 1000}k 面，一只动物 {me / 1000}k 面，大象 {dealer / 1000}k 面"); Assert.Less(dealer, 200000); Assert.Less(place, 700000); Assert.Less(me, 450000);
        }
    }
}
