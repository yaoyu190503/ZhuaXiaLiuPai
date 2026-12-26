using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Characters
{
    public sealed class WalkerFactory : IWalkerFactory
    {
        public IWalker Create(string animalId, Transform parent, AnimalLook look = null) => new Walker(AnimalCatalog.Find(animalId), AnimalLook.Clean(look), parent);
        public Task Warm(string animalId, AnimalLook look = null) { Backstage.Open(); var a = AnimalCatalog.Find(animalId); look = AnimalLook.Clean(look); return Task.WhenAll(AnimalRig.Warm(a, look, true), Walker.WarmLegs(a, look)); }
    }

    /// <summary>
    /// 站着走路的动物。步子跟着走过的路算：脚踩下去就钉在原地，所以快慢都不打滑；先定好脚踩哪里，再反过来算大腿和膝盖怎么弯。
    /// 站着不动时身子不跟着眼睛转，头转过去太多了才挪脚。
    /// </summary>
    public sealed class Walker : IWalker
    {
        // ---- 可调的数值 ----
        const float StrideAt0 = .30f, StridePer = .27f;                       // 一个来回跨多远：起步时、每快一米每秒多跨多少（米）
        const float FootLift = .075f, RunLift = .13f, Toe = 8f, Splay = .094f; // 抬脚多高；站着时脚尖往外撇多少度、两脚各离中间多远
        const float HeadMost = 62f, HeadRest = 6f, TurnQuick = .10f, TurnSlow = .20f; // 头最多转多少度身子才跟；身子转到多近停；转身花多久（走着、站着）
        const float Hang = 11f;                                               // 胳膊垂着时离身子多少度

        readonly AnimalRig rig; readonly Transform body; readonly Leg[] legs = new Leg[2]; readonly TailLife tail; readonly Transform skirt; readonly IGaze gaze; readonly float small;
        sealed class Leg { public Transform Hip, Knee, Foot; public float Side; }
        public ICharacterRig Rig => rig; public Transform Root { get; }
        public float Speed { get; private set; }
        /// <summary>走了几个来回。</summary>
        public float Steps { get; private set; }
        /// <summary>两只脚的脚踝，检查用。0 是左脚。</summary>
        public Transform Foot(int i) => legs[i].Foot;
        public TailLife Tail => tail;

        static string Legs(string wear) => BodyShapes.BareLegs(wear) ? "bare" : wear is "overalls" or "overtee" ? "bib" : "trousers";
        static IEnumerable<(string Key, System.Func<object> Make)> Parts(AnimalRecord a, string wear, CoatPlan coat, int q)
        {
            var b = AnimalBodies.For(a.Id); string l = Legs(wear), k = a.Id + "_" + l; yield return ("leg_" + k, () => BodyShapes.BuildLeg(b, wear)); yield return ("leg_foot_" + a.Id, () => BodyShapes.BuildFoot(b));
            yield return ("fur_leg_" + k + "_q" + q, () => BodyShapes.BuildLegCoat(coat, b, wear)); yield return ("fur_foot_" + a.Id + "_q" + q, () => BodyShapes.BuildFootCoat(coat, b));
            var t = Tails.For(a.Id); if (t != null) { yield return ("tail_" + a.Id, () => Tails.Build(t)); yield return ("fur_tail_" + a.Id + "_q" + q, () => Tails.BuildCoat(t, coat, b.Wool)); } if (BodyShapes.HasSkirt(wear)) yield return ("skirt_" + wear, () => BodyShapes.BuildSkirt(wear));
        }
        internal static Task WarmLegs(AnimalRecord a, AnimalLook look)
        {
            int q = GameSettings.Current.Quality; var all = new List<Task>(); foreach (var p in Parts(a, look.OutfitFor(a), AnimalCoats.For(a.Id).At(q), q)) all.Add(MeshBank.Warm(p.Key, p.Make)); return Task.WhenAll(all);
        }

        public Walker(AnimalRecord a, AnimalLook look, Transform parent)
        {
            Root = Prim.Node("Walker_" + a.Id, parent); body = Prim.Node("Body", Root, new Vector3(0, WalkMetrics.Rise, 0)); rig = new AnimalRig(a, look, body, true); string wear = rig.Wear; small = BodyShapes.StepOf(wear); int q = rig.Quality; string k = a.Id + "_" + Legs(wear); var b = rig.Body; var coat = rig.Hairs;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1; var l = legs[i] = new Leg { Side = s }; l.Hip = Prim.Node(i == 0 ? "HipL" : "HipR", rig.Root, new Vector3(BodyShapes.Hip.x * s, BodyShapes.Hip.y, BodyShapes.Hip.z), Quaternion.Euler(90, 0, 0)); l.Knee = Prim.Node("Knee", l.Hip, Vector3.forward * BodyShapes.Thigh); l.Foot = Prim.Node("Foot", l.Knee, Vector3.forward * BodyShapes.Shin);
                var bones = new[] { l.Hip, l.Knee }; var leg = Prim.Node("Leg", l.Hip); rig.Skin(leg, "leg_" + k, () => BodyShapes.BuildLeg(b, wear), true, bones, l.Hip, .3f); var hair = Prim.Node("Fur", leg); if (!rig.Skin(hair, "fur_leg_" + k + "_q" + q, () => BodyShapes.BuildLegCoat(coat, b, wear), false, bones, l.Hip, .3f)) Object.DestroyImmediate(hair.gameObject);
                rig.Hair(rig.Part("Paw", l.Foot, "leg_foot_" + a.Id, () => BodyShapes.BuildFoot(b)), "fur_foot_" + a.Id + "_q" + q, () => BodyShapes.BuildFootCoat(coat, b));
            }
            var plan = Tails.For(a.Id); if (plan != null)
            {
                var at = BodyShapes.Torso.Hit(new Vector3(0, .585f, -.5f), Vector3.forward); var root = Prim.Node("Tail", rig.Root, at + Vector3.forward * .012f); var joints = new TailBones(plan); var bones = new Transform[TailBones.Count]; for (int i = 0; i < bones.Length; i++) bones[i] = Prim.Node("T" + i, i == 0 ? root : bones[i - 1], i == 0 ? Vector3.zero : joints.Joint(i) - joints.Joint(i - 1));
                var skin = Prim.Node("Skin", root); rig.Skin(skin, "tail_" + a.Id, () => Tails.Build(plan), true, bones, root, .45f); var fur = Prim.Node("Fur", skin); if (!rig.Skin(fur, "fur_tail_" + a.Id + "_q" + q, () => Tails.BuildCoat(plan, coat, b.Wool), false, bones, root, .45f)) Object.DestroyImmediate(fur.gameObject);
                tail = root.gameObject.AddComponent<TailLife>(); tail.Bones = bones; tail.Plan = plan;
            }
            if (BodyShapes.HasSkirt(wear)) skirt = rig.Part("Skirt", rig.Root, "skirt_" + wear, () => BodyShapes.BuildSkirt(wear)).transform; if (skirt != null) skirt.localPosition = new Vector3(0, BodyShapes.SkirtTop, 0);
            gaze = rig.Root.GetComponentInChildren<IGaze>(true); foreach (var side in new[] { HandSide.Left, HandSide.Right }) { var arm = rig.Arm(side); float s = side == HandSide.Right ? 1 : -1; arm.Wrist.localRotation = Quaternion.Euler(4, 0, s * 62); for (int i = 0; i < arm.Fingers.Length; i++) arm.Fingers[i].localRotation = Quaternion.Euler(i == 4 ? 16 : 26, 0, 0); }
            Put(Root.position, Root.eulerAngles.y);
        }

        public void HeadLayer(int layer) { foreach (var g in rig.Covers) foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }

        Vector3 flow; float yaw, spin, going, shuffle, clock, lookYaw, lookPitch, headYaw, headPitch, vy, vp, sway; bool turning, fresh = true;
        public void Put(Vector3 ground, float to) { Root.SetPositionAndRotation(ground, Quaternion.Euler(0, to, 0)); yaw = lookYaw = to; headYaw = headPitch = 0; flow = Vector3.zero; Speed = going = shuffle = spin = 0; turning = false; fresh = true; Pose(0); }

        public void Step(Vector3 ground, float toYaw, float pitch, float dt)
        {
            var moved = ground - Root.position; moved.y = 0; if (fresh || moved.magnitude > 1.6f) { if (moved.magnitude > 1.6f) Put(ground, toYaw); fresh = false; moved = Vector3.zero; }
            if (dt <= 1e-5f) return; clock += dt; lookYaw = toYaw; lookPitch = pitch; flow = Vector3.Lerp(flow, moved / dt, 1 - Mathf.Exp(-dt * 16)); Speed = flow.magnitude; bool walks = Speed > .22f; going = Mathf.MoveTowards(going, walks ? 1 : 0, dt * (walks ? 9 : 5.5f));
            // 身子朝哪边：走着就跟着眼睛；站着时头先转，转多了才挪脚
            float off = Mathf.DeltaAngle(yaw, toYaw); if (walks) turning = true; else if (Mathf.Abs(off) > HeadMost) turning = true; else if (Mathf.Abs(off) < HeadRest) turning = false;
            float was = yaw; yaw = turning ? Mathf.SmoothDampAngle(yaw, toYaw, ref spin, walks ? TurnQuick : TurnSlow, 900, dt) : yaw; if (!turning) spin = 0; float rate = Mathf.DeltaAngle(was, yaw) / dt; shuffle = Mathf.MoveTowards(shuffle, !walks && Mathf.Abs(rate) > 30 ? 1 : 0, dt * 7);
            Steps += Speed * dt / Stride(Speed) + (walks ? 0 : Mathf.Min(Mathf.Abs(rate), 300) / 300 * 2.6f * dt); Root.SetPositionAndRotation(ground, Quaternion.Euler(0, yaw, 0));
            headYaw = Mathf.SmoothDamp(headYaw, Mathf.Clamp(Mathf.DeltaAngle(yaw, toYaw), -78, 78), ref vy, .05f, 2000, dt); headPitch = Mathf.SmoothDamp(headPitch, Mathf.Clamp(pitch, -42, 38), ref vp, .05f, 2000, dt); sway = Mathf.Lerp(sway, rate, 1 - Mathf.Exp(-dt * 8)); Pose(dt); if (tail != null) tail.Advance(dt, rate, Steps, going);
        }
        float Stride(float v) => (StrideAt0 + StridePer * v) * small;

        /// <summary>按现在的步子摆好全身。</summary>
        void Pose(float dt)
        {
            float run = Mathf.InverseLerp(WalkMetrics.Walk * .8f, WalkMetrics.Run, Speed), stride = Stride(Speed), stand = Mathf.Lerp(.52f, .38f, run), reach = stride * stand, t = Steps * Mathf.PI * 2; var way = Quaternion.Inverse(Root.rotation) * flow; way = Speed > .01f ? way / Speed : Vector3.forward;
            float low = BodyShapes.Hip.y + WalkMetrics.Rise - BodyShapes.Ankle, leg = BodyShapes.Thigh + BodyShapes.Shin, dip = Mathf.Max(0, low + .012f - Mathf.Sqrt(Mathf.Max(.1f, leg * leg - reach * reach * .15f))) * going, bob = -Mathf.Lerp(.010f, .026f, run) * Mathf.Cos(t * 2) * going, breath = .0030f * Mathf.Sin(clock * 1.8f) * (1 - going);
            float lean = Mathf.Lerp(1.5f, 8.5f, run) * going; body.localPosition = new Vector3(.012f * Mathf.Sin(t) * going, WalkMetrics.Rise - dip + bob + breath - .006f * shuffle, 0); body.localRotation = Quaternion.Euler(lean * way.z, 4.5f * Mathf.Sin(t) * going * way.z, -lean * .7f * way.x - 1.8f * Mathf.Sin(t) * going - Mathf.Clamp(sway * .012f, -4, 4) * going);
            for (int i = 0; i < 2; i++)
            {
                var l = legs[i]; float p = Steps + i * .5f; p -= Mathf.Floor(p); float s, up = 0, tip = 0; // s：脚在身子前面多少（-.5 到 .5）；up：抬多高；tip：脚尖往下多少度
                if (p < stand) { s = .5f - p / stand; tip = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.10f, -.5f, s)) * 26 - Mathf.InverseLerp(.32f, .5f, s) * 14; } else { float q = (p - stand) / (1 - stand); s = Mathf.SmoothStep(-.5f, .5f, q); up = Mathf.Sin(q * Mathf.PI); tip = Mathf.Lerp(34, -14, Mathf.SmoothStep(0, 1, q * 1.15f)); }
                float heel = Mathf.Max(0, tip) / 26 * .034f; var at = new Vector3(l.Side * Mathf.Lerp(Splay, Splay * .72f, going), BodyShapes.Ankle + (up * Mathf.Lerp(FootLift, RunLift, run) + heel) * going * small + up * .035f * shuffle * (1 - going), .012f) + way * (s * reach * going);
                Bend(l, Root.TransformPoint(at), Root.rotation * Quaternion.Euler(tip * going * Mathf.Sign(way.z + .2f), l.Side * Mathf.Lerp(Toe, 3, going), 0));
            }
            for (int i = 0; i < 2; i++)
            {
                var side = i == 0 ? HandSide.Left : HandSide.Right; var arm = rig.Arm(side); float s = i == 0 ? -1 : 1, beat = -Mathf.Cos(t + i * Mathf.PI) * going, swing = Mathf.Lerp(20, 40, run) * beat * Mathf.Sign(way.z + .3f) + 4 + 1.4f * Mathf.Sin(clock * 1.8f + i), outside = Hang + 3 * run * going;
                var dir = Quaternion.Euler(-swing, 0, s * outside) * Vector3.down; arm.Shoulder.localRotation = Quaternion.LookRotation(dir, Quaternion.Euler(-swing, -s * 18, 0) * Vector3.forward); arm.Elbow.localRotation = Quaternion.Euler(-(14 + 52 * run * going + 9 * Mathf.Max(0, beat)), 0, 0);
            }
            var still = Quaternion.Inverse(body.localRotation); rig.Head.localRotation = Quaternion.Slerp(Quaternion.identity, still, .75f) * Quaternion.Euler(headPitch * .72f, headYaw, -headYaw * .05f); if (gaze != null) gaze.Told = new Vector2(headYaw, headPitch);
            if (skirt != null) skirt.localRotation = Quaternion.Euler(-lean * way.z * .8f + 1.6f * Mathf.Sin(t * 2) * going, 0, 2.4f * Mathf.Sin(t) * going + Mathf.Clamp(sway * .015f, -5, 5));
        }

        /// <summary>脚踝要到 to，算出大腿和小腿怎么转。膝盖总是朝前弯。</summary>
        static void Bend(Leg l, Vector3 to, Quaternion foot)
        {
            var from = l.Hip.position; var d = to - from; const float A = BodyShapes.Thigh, B = BodyShapes.Shin; float len = Mathf.Clamp(d.magnitude, .12f, A + B - .0015f); var dir = d.normalized; var front = foot * Vector3.forward; front.y = 0; front = Vector3.ProjectOnPlane(front.sqrMagnitude > .01f ? front.normalized : Vector3.forward, dir).normalized;
            float cos = Mathf.Clamp((A * A + len * len - B * B) / (2 * A * len), -1, 1), sin = Mathf.Sqrt(1 - cos * cos); var thigh = dir * cos + front * sin; var knee = from + thigh * A; var shin = (from + dir * len - knee).normalized;
            l.Hip.rotation = Quaternion.LookRotation(thigh, front); l.Knee.rotation = Quaternion.LookRotation(shin, front); l.Foot.rotation = foot;
        }
    }
}
