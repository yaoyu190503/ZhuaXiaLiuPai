using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paws.Characters;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;
using Object = UnityEngine.Object;

namespace Paws.Tests.Hands
{
    /// <summary>
    /// 量测台架：一只正式动物坐在 0 号位，按别人看到的样子摆（不是本人视角）。
    /// 能量两样东西互相陷进去多深，也能从任何一个别人的眼睛打射线，看一张牌的哪几点露着。
    /// </summary>
    sealed class HandsBench : IDisposable
    {
        const int RayLayer = 29, HullLayer = 30;
        public readonly HandsController C; public readonly int Seats; readonly GameObject host;
        /// <summary>牌堆的位置，可以挪，好模拟坐在别的座位上。</summary>
        public readonly Transform Pile;
        /// <summary>每只手的凸包：手掌、四指、拇指；小臂和上臂各一个。</summary>
        public readonly MeshCollider[][] Hand = new MeshCollider[2][]; public readonly MeshCollider[] Fore = new MeshCollider[2], Upper = new MeshCollider[2];
        readonly List<MeshCollider> skull = new List<MeshCollider>(), belly = new List<MeshCollider>();
        readonly Dictionary<int, BoxCollider> cards = new Dictionary<int, BoxCollider>(), slabs = new Dictionary<int, BoxCollider>();
        public HandsModel M => C.Model;

        public HandsBench(string animal, int seats, int count = 7)
        {
            Seats = seats; host = new GameObject("Bench"); var table = StubTable.Create(host.transform, seats); var rig = new AnimalFactory().Create(animal, table.SeatRoot(0), 0);
            C = (HandsController)HandsController.Create(new HandsSetup { Rig = rig, Table = table, Seat = 0, IsLocal = false, Cards = CardCatalog.BuildDeck().Take(count).ToList(), DrawPile = Pile = Prim.Node("DrawPile", table.Root, SeatMetrics.DrawPile) }); C.AutoPerform = false;
            foreach (var f in rig.Root.GetComponentsInChildren<MeshFilter>()) if (!f.transform.IsChildOf(C.transform)) { var m = Add(f, false); if (f.transform.IsChildOf(rig.Head) && f.name != "Fur") skull.Add(m); if (!f.transform.IsChildOf(rig.Head) && !f.transform.IsChildOf(rig.Arm(HandSide.Left).Shoulder) && !f.transform.IsChildOf(rig.Arm(HandSide.Right).Shoulder)) belly.Add(m); /* 手会陷进毛里，只量头壳；别人看不看得到牌仍然算上毛 */ }
            for (int s = 0; s < 2; s++) { var a = rig.Arm((HandSide)s); Hand[s] = a.Palm.GetComponentsInChildren<MeshFilter>().Where(f => f.gameObject.layer != HullLayer && f.name != "Fur").Select(f => Add(f, true)).ToArray(); Fore[s] = Add(Own(a.Elbow), true); Upper[s] = Add(Own(a.Shoulder), true); }
            var top = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(top.GetComponent<Collider>()); top.transform.SetParent(host.transform, false); top.transform.localPosition = Vector3.up * (SeatMetrics.TableTop - SeatMetrics.TableThickness / 2); top.transform.localScale = new Vector3(SeatMetrics.TableRadius * 2, SeatMetrics.TableThickness / 2, SeatMetrics.TableRadius * 2); Add(top.GetComponent<MeshFilter>(), false);
            C.Advance(0); Sync();
        }
        static MeshFilter Own(Transform bone) => bone.Cast<Transform>().Select(t => t.GetComponent<MeshFilter>()).First(f => f != null);
        static MeshCollider Add(MeshFilter f, bool hull) { var g = new GameObject(hull ? "Hull" : "Ray") { layer = hull ? HullLayer : RayLayer }; g.transform.SetParent(f.transform, false); var m = g.AddComponent<MeshCollider>(); m.convex = hull; m.sharedMesh = f.sharedMesh; return m; }
        BoxCollider Box(int layer, float thick) { var g = new GameObject("Slab") { layer = layer }; g.transform.SetParent(host.transform, false); var b = g.AddComponent<BoxCollider>(); b.size = new Vector3(SeatMetrics.CardWidth - .004f, SeatMetrics.CardHeight - .004f, thick); return b; }
        public void Dispose() { Object.DestroyImmediate(host); }

        public void Go(float dt) => C.Advance(dt);
        /// <summary>把牌的碰撞盒挪到牌现在的位置。量之前调用。</summary>
        public void Sync()
        {
            foreach (var x in cards.Values.Concat(slabs.Values)) x.gameObject.SetActive(false);
            foreach (var c in M.Hand) if (!cards.ContainsKey(c.Id)) { cards[c.Id] = Box(RayLayer, .0002f); slabs[c.Id] = Box(HullLayer, SeatMetrics.CardThickness); }
            foreach (var c in M.Hand) {  var p = C.Fan.PoseOf(c); foreach (var b in new[] { cards[c.Id], slabs[c.Id] }) { b.gameObject.SetActive(true); b.transform.SetPositionAndRotation(p.position, p.rotation); } }
            Physics.SyncTransforms();
        }

        /// <summary>身体正面在这一点有多靠前（座位坐标系的 Z），没有身体是 -9。</summary>
        public float Front(float x, float y)
        {
            var root = C.Setup.Rig.Root; float z = -9; foreach (var m in belly) if (m.Raycast(new Ray(root.TransformPoint(new Vector3(x, y, .6f)), -root.forward), out var hit, 1)) z = Mathf.Max(z, .6f - hit.distance); return z;
        }

        // ---- 头 ----
        /// <summary>这一点离头部表面多远（座位坐标系），负数是陷进去。从外面朝头心打一条线，看表面在哪里。</summary>
        public float HeadGap(Vector3 p)
        {
            var root = C.Setup.Rig.Root; var d = p - SeatMetrics.HeadCenter; Vector3 center = root.TransformPoint(SeatMetrics.HeadCenter), dir = root.TransformDirection(d.normalized); float far = 0;
            foreach (var m in skull) if (m.Raycast(new Ray(center + dir * .7f, -dir), out var hit, .7f)) far = Mathf.Max(far, .7f - hit.distance); return d.magnitude - far;
        }

        // ---- 穿插 ----
        /// <summary>两块凸包互相陷进去多深，米。不碰就是 0。</summary>
        public static float Depth(Collider a, Collider b)
        {
            if (!a.bounds.Intersects(b.bounds)) return 0;
            return Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out float d) ? d : 0;
        }
        public static float Depth(IEnumerable<Collider> a, IEnumerable<Collider> b) { float m = 0; foreach (var x in a) foreach (var y in b) m = Mathf.Max(m, Depth(x, y)); return m; }
        public Collider Slab(CardItem c) => slabs[c.Id];

        // ---- 谁看得到什么 ----
        public Vector3 EyeOf(int seat) { var p = SeatMetrics.Seat(seat, Seats); return p.position + p.rotation * SeatMetrics.Eye; }
        static readonly Vector2[] spots = (from x in new[] { -.46f, 0, .46f } from y in new[] { -.46f, -.23f, 0, .23f, .46f } select new Vector2(x, y)).ToArray();

        /// <summary>从 eye 看这张牌，朝着 eye 的那一面有几个点没被挡住。face：看到的是牌面还是牌背。grazing 以内当作只看到牌边。</summary>
        public int Seen(CardItem c, Vector3 eye, float grazing, out bool face)
        {
            var p = C.Fan.PoseOf(c); Vector3 back = p.rotation * Vector3.forward, to = eye - p.position; float side = Vector3.Dot(back, to.normalized); face = side < 0; if (Mathf.Abs(side) < grazing) return 0; int n = 0; var lift = back * (face ? -.0012f : .0012f);
            foreach (var s in spots)
            {
                var o = p.position + p.rotation * new Vector3(s.x * SeatMetrics.CardWidth, s.y * SeatMetrics.CardHeight, 0) + lift; var d = eye - o; float far = d.magnitude;
                if (!Physics.Raycast(o, d / far, far - .13f, 1 << RayLayer)) n++;
            }
            return n;
        }
    }

    /// <summary>右手的一段戏：哪个动作、夹不夹牌、什么时候松。</summary>
    sealed class Play
    {
        public static readonly HandAction[] Acts = { HandAction.Smoke, HandAction.TouchChin };
        public HandAction Act; public bool Carry; public float Off;
        public override string ToString() => $"{(Carry ? "藏牌" : "空手")}{HandsModel.ActionName(Act)} {Off:F1} 秒松手";

        /// <summary>两个动作，空手和藏牌，几种松手的时候：刚起手、半路、快脱手、牌正在掉、做满。</summary>
        public static IEnumerable<Play> All() { foreach (var a in Acts) foreach (bool carry in new[] { false, true }) foreach (float off in new[] { .3f, .8f, 1.4f, 1.65f, 3f }) yield return new Play { Act = a, Carry = carry, Off = off }; }

        /// <summary>演一遍。look 在每个取样点被叫到；收手和掉牌很快，那时取样更密。</summary>
        public void Run(HandsBench b, int every, Action<float> look, int which = 4)
        {
            const float dt = 1f / 120; var m = b.M; b.C.ResetHands(); for (int i = 0; i < 40; i++) b.Go(dt); m.BeginTouch(m.Hand[which].Id, m.Now); m.EndTouch(false, m.Now); if (!m.Press(Act, Carry, m.Now)) throw new Exception(m.TopText()); bool let = false;
            for (int i = 0; i <= (Off + .9f) / dt; i++)
            {
                float t = i * dt; if (!let && t >= Off) { let = true; m.Release(Act, Carry, m.Now); } b.Go(dt); if (m.Hand.Count + m.Hidden.Count + m.Played.Count != m.Total) throw new Exception("牌数不守恒：" + this + " " + t);
                if (i % every == 0 || (m.Paw.Stop.HasValue || m.Falling != null) && i % 2 == 0) { b.Sync(); look(t); }
            }
        }
    }

    /// <summary>报一下动作组全部测试一共花了多久，别超过 30 秒。</summary>
    [NUnit.Framework.SetUpFixture] public class HandsTestClock
    {
        System.Diagnostics.Stopwatch clock;
        [NUnit.Framework.OneTimeSetUp] public void Begin() => clock = System.Diagnostics.Stopwatch.StartNew();
        [NUnit.Framework.OneTimeTearDown] public void End() => Debug.Log($"PAWS 动作组测试一共 {clock.Elapsed.TotalSeconds:F1} 秒");
    }
}
