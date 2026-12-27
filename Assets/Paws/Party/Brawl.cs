using System;
using System.Collections.Generic;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;
using UnityEngine;

namespace Paws.Party
{
    /// <summary>
    /// 互相揍人：大堂、二十一点、接进来的小游戏都用这一份。对着谁按右键，右手就伸过去打一拳；他头一歪，脸上青一块，3 秒后消失。
    /// 只是好玩，不碰牌、不碰筹码。外面要做三件事：说清楚有哪些人（Put），大家的身子都摆好以后叫 Step，别人出拳了叫 Punch。
    /// 《爪下留牌》牌桌上的那一套跟着双手走，见 PunchDirector。
    /// </summary>
    public sealed class Brawl
    {
        /// <summary>手还没空时，这一下记多久，秒。</summary>
        const float Want = .6f;
        sealed class One { public ICharacterRig Rig; public PunchArm Arm; public IBruise Face; public bool Head; public int To = -1, Next = -1, Cheek, Side; public float For, Knocked = 9; }
        readonly Dictionary<int, One> all = new Dictionary<int, One>(); readonly List<int> gone = new List<int>(); readonly Func<Camera> eye; readonly PunchBurst burst;
        /// <summary>我是几号。</summary>
        public int Me { get; set; }
        /// <summary>我出拳了，告诉大家。</summary>
        public Action<int> Tell = _ => { };
        /// <summary>打中了：谁揍谁，打在哪边脸上，-1 是左脸。</summary>
        public event Action<int, int, int> Landed;
        /// <summary>打中过几拳，检查用。</summary>
        public int Hits { get; private set; }

        public Brawl(Transform parent, Func<Camera> camera) { eye = camera; burst = new PunchBurst(Prim.Node("Brawl", parent)); }

        /// <summary>有这么一个人。换了打扮、身子重做了，再叫一次就行。head：挨打时头要不要歪，本人的头归镜头管就不用。</summary>
        public void Put(int peer, ICharacterRig rig, bool head)
        {
            if (all.TryGetValue(peer, out var o) && o.Rig == rig) return; all[peer] = new One { Rig = rig, Arm = new PunchArm(rig), Face = rig.Head.GetComponentInChildren<IBruise>(true), Head = head };
        }
        /// <summary>只留下这些人，别的都走了。</summary>
        public void Keep(Func<int, bool> here) { gone.Clear(); foreach (int id in all.Keys) if (!here(id)) gone.Add(id); foreach (int id in gone) all.Remove(id); }
        public bool Busy(int peer) => all.TryGetValue(peer, out var o) && o.Arm.Busy;
        /// <summary>这个人脸上还青着几秒，检查用。</summary>
        public float Blue(int peer) => all.TryGetValue(peer, out var o) && o.Face != null ? Mathf.Max(o.Face.Left(-1), o.Face.Left(1)) : 0;

        /// <summary>from 揍 to。手还没空就记着，一有空就打。</summary>
        public void Punch(int from, int to) { if (from == to || !all.TryGetValue(from, out var o) || !all.ContainsKey(to)) return; o.Next = to; o.For = Want; }
        /// <summary>at（画面坐标，左下 0、右上 1）指着哪位，没有是 -1。far 是最远能揍多远（米），slack 放宽几倍。</summary>
        public int At(Vector2 at, float far = 99, float slack = 1)
        {
            var cam = eye(); int best = -1; float near = slack; if (cam == null) return -1;
            foreach (var x in all)
            {
                if (x.Key == Me) continue; var root = x.Value.Rig.Root; Vector3 On(float y) => root.TransformPoint(new Vector3(0, y, .04f)); var core = On(1.12f); var c = cam.WorldToViewportPoint(core); if (c.z < .25f || (core - cam.transform.position).magnitude > far) continue;
                Vector3 top = cam.WorldToViewportPoint(On(1.42f)), low = cam.WorldToViewportPoint(On(.84f)), side = cam.WorldToViewportPoint(core + cam.transform.right * .245f); float d = new Vector2((at.x - c.x) / Mathf.Max(.001f, Mathf.Abs(side.x - c.x)), (at.y - (top.y + low.y) / 2) / Mathf.Max(.001f, Mathf.Abs(top.y - low.y) / 2)).magnitude; if (d < near) { near = d; best = x.Key; }
            }
            return best;
        }

        /// <summary>打在 to 的哪边脸：离谁的右手近就是哪边，那边已经青了就换一边。一拳打出去以后不再变。</summary>
        int Cheek(One from, One to)
        {
            int side = to.Rig.Root.InverseTransformPoint(from.Rig.Root.TransformPoint(SeatMetrics.Shoulder)).x < 0 ? -1 : 1; if (to.Face != null && to.Face.Left(side) > 0 && to.Face.Left(-side) <= 0) side = -side; return side;
        }
        Vector3 Spot(One from, int id)
        {
            if (!all.TryGetValue(id, out var to) || to.Rig.Head == null) return from.Rig.Root.TransformPoint(new Vector3(0, 1.1f, 1.2f)); if (id == Me && eye() is Camera cam && cam != null) { var e = cam.transform; return e.position + e.forward * .46f + e.right * (.15f * from.Cheek) - e.up * .03f; }   // 在自己的画面里拳头停在眼前，不然整个屏幕都是毛
            return to.Face != null ? to.Face.Spot(from.Cheek) : to.Rig.Head.TransformPoint(new Vector3(.05f * from.Cheek, 0, .10f));
        }

        /// <summary>推进一帧。要在大家的身子、抽烟的手都摆好以后叫。</summary>
        public void Step(float dt)
        {
            burst.Advance(dt); foreach (var x in all)
            {
                var o = x.Value; if (o.Next >= 0 && !o.Arm.Busy) { int to = o.Next; o.Next = -1; if (all.TryGetValue(to, out var him)) { o.To = to; o.Cheek = Cheek(o, him); o.Arm.Throw(() => Spot(o, o.To)); if (x.Key == Me) Tell(to); } } else if (o.Next >= 0 && (o.For -= dt) <= 0) o.Next = -1;
                if (o.Arm.Step(dt)) Land(x.Key, o); if (o.Knocked > 1.2f) continue; o.Knocked += dt; if (!o.Head) continue; float hit = Mathf.Clamp01(o.Knocked / .05f) * Mathf.Exp(-o.Knocked * 5) * Mathf.Cos(o.Knocked * 12); var tilt = HandsTuning.KnockHead * hit; o.Rig.Head.localRotation *= Quaternion.Euler(-tilt.y, -o.Side * tilt.x, o.Side * tilt.z);
            }
            foreach (var o in all.Values) o.Face?.Advance(dt); var cam = eye(); if (cam != null) burst.Face(cam.transform.position);
        }
        void Land(int from, One o)
        {
            if (!all.TryGetValue(o.To, out var him)) return; Hits++; him.Face?.Hit(o.Cheek); him.Side = o.Cheek; him.Knocked = 0; burst.Hit(Spot(o, o.To), o.Rig.Root.TransformPoint(SeatMetrics.Shoulder), from == Me || o.To == Me, o.To == Me); Landed?.Invoke(from, o.To, o.Cheek);
        }
        /// <summary>自己挨了一拳，镜头该歪多少度：左右、上下。交给 IKnock，或者自己晃。</summary>
        public static Vector2 Jolt(int side) => new Vector2(-side * HandsTuning.KnockEye.x, HandsTuning.KnockEye.y);
        /// <summary>挨打以后 t 秒，镜头还歪着几成。</summary>
        public static float Sway(float t) => t > 1 ? 0 : Mathf.Clamp01(t / .04f) * Mathf.Exp(-t * 6.5f) * Mathf.Cos(t * 13);
    }
}
