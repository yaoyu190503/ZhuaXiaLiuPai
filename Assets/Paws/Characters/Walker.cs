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
        const float StrideAt0 = .21f, StridePer = .484f;                      // 一个来回跨多远：起步时、每快一米每秒多跨多少（米）。大约一秒迈三步半，和人一样
        const float StandWalk = .57f, StandRun = .35f;                        // 一只脚踩着地的时间占一个来回的几成。跑的时候两只脚会同时离地
        const float HeelWalk = .062f, HeelRun = .205f, Toe = 8f, Splay = .094f; // 走、跑时脚往后抬多高；站着时脚尖往外撇多少度、两脚各离中间多远
        const float HeadMost = 62f, HeadRest = 6f, TurnQuick = .10f, TurnSlow = .20f; // 头最多转多少度身子才跟；身子转到多近停；转身花多久（走着、站着）
        const float Hang = 9f, Palm = 76f;                                    // 胳膊垂着时离身子多少度；掌心朝里转多少度
        const float SitTime = .42f, SitHip = .072f;                           // 坐下、站起来要多久；胯比坐面高多少
        const float Tuck = .135f, Spread = 20f, Knees = .72f;                 // 跳到最高时脚往上收多少；胳膊往两边张多少度；落地时膝盖弯得多深
        const float Fetch = .34f, Lift = .42f, Inhale = 1.0f, Blow = .42f, Between = 3.4f, Shy = 32f; // 抽烟：伸手到怀里摸烟、举到嘴边、吸一口、拿开多久后吐出来、隔多久再吸下一口；头往右最多转多少度手还够得着嘴（再转嘴就贴着肩膀了）

        readonly AnimalRig rig; readonly Transform body; readonly Leg[] legs = new Leg[2]; readonly TailLife tail, trunk; readonly Transform skirt, lap; readonly List<GameObject> under = new List<GameObject>(); readonly IGaze gaze; readonly float small;
        sealed class Leg { public Transform Hip, Knee, Foot; public float Side; }
        sealed class Hand { public Vector3 Goal, At, Speed; public float Until, On; }
        readonly Hand[] hands = { new Hand(), new Hand() };
        public ICharacterRig Rig => rig; public Transform Root { get; }
        public float Speed { get; private set; }
        /// <summary>走了几个来回。</summary>
        public float Steps { get; private set; }
        /// <summary>两只脚的脚踝，检查用。0 是左脚。</summary>
        public Transform Foot(int i) => legs[i].Foot;
        public TailLife Tail => tail;
        /// <summary>大象才有的长鼻子。</summary>
        public TailLife Trunk => trunk;
        /// <summary>坐在哪里。填上就坐下去，null 是站起来。人在哪里、看着哪边还是由 Step 告诉它。</summary>
        public HallSeat Seat { get; set; }
        HallSeat perch; float sat;
        /// <summary>坐稳了几成；眼睛比站着时低多少（坐吧凳会高一点，就是负的）。</summary>
        public float Sat => sat * sat * (3 - 2 * sat);
        public float Lower => perch == null ? 0 : (WalkMetrics.Rise - (perch.High + SitHip - BodyShapes.Hip.y)) * Sat;
        /// <summary>伸手去够 to（世界坐标，手掌落在那里），够 seconds 秒再收回来。发牌、敲桌子、摆手都用它。</summary>
        public void Reach(HandSide side, Vector3 to, float seconds) { var h = hands[(int)side]; if (h.On <= .02f) h.At = rig.Arm(side).Palm.position; h.Goal = to; h.Until = clock + seconds; }

        /// <summary>抽不抽烟。</summary>
        public bool Smoking { get; set; }
        SmokeLook smoke; /* 烟在哪里等到要画的时候再照着手掌算：揍人时手会再伸出去 */ public SmokeLook Smoke { get { var s = smoke; var arm = rig.Arm(HandSide.Right); s.At = new Pose(arm.Palm.TransformPoint(Pinch(arm)), arm.Palm.rotation * Quaternion.LookRotation(Vector3.up, Vector3.back)); return s; } }
        public float Dip { get; private set; } public int Landings { get; private set; }
        /// <summary>离地了几成，检查用。</summary>
        public float Air => air;
        enum Drag { None, Fetch, Mouth, Down, Away } Drag drag; float dragT, breath, arms, held, lips; int puffs;
        float air, high, climb, sink; bool flying;

        /// <summary>抽烟走到哪一步：摸出来、举到嘴边吸、拿开（这时吐）、收回怀里。arms 是胳膊归抽烟管几成，held 是从怀里拿出来几成，lips 是举到嘴边几成。</summary>
        void Puffing(float dt)
        {
            dragT += dt; bool inhaling = false; switch (drag)
            {
                case Drag.None: if (Smoking) { drag = Drag.Fetch; dragT = 0; } break;
                case Drag.Fetch: if (!Smoking) { drag = Drag.None; dragT = 0; } else if (dragT > Fetch) { drag = Drag.Mouth; dragT = breath = 0; } break;   // 刚按就松开，手马上收
                case Drag.Mouth: if (lips >= 1) { inhaling = true; breath += dt; } if (!Smoking && breath <= .25f) { drag = Drag.Away; dragT = 0; } else if (!Smoking || breath > Inhale) { drag = Drag.Down; dragT = 0; } break;
                case Drag.Down: if (breath > .25f && dragT > Blow) { breath = 0; puffs++; } if (!Smoking && dragT > Blow + .1f) { drag = Drag.Away; dragT = 0; } else if (Smoking && dragT > Between) { drag = Drag.Mouth; dragT = breath = 0; } break;
                case Drag.Away: if (Smoking && held > .12f) { drag = Drag.Mouth; dragT = breath = 0; } else if (dragT > Fetch) { drag = Drag.None; dragT = 0; } break;
            }
            arms = Mathf.MoveTowards(arms, drag != Drag.None ? 1 : 0, dt / .28f); held = Mathf.MoveTowards(held, drag is Drag.Mouth or Drag.Down ? 1 : 0, dt / Fetch); lips = Mathf.MoveTowards(lips, drag == Drag.Mouth ? 1 : 0, dt / Lift);
            glow = Mathf.MoveTowards(glow, inhaling ? 1 : .12f, dt * (inhaling ? 4 : 2));
        }
        float glow;
        static float Soft(float x) => x * x * (3 - 2 * x);
        /// <summary>抽烟时右手放哪、怎么摆，世界坐标。烟夹在食指和中指根上，从手背那边伸出去，所以先定烟嘴碰着嘴，再反推手掌。</summary>
        (Vector3 At, Quaternion Hand, Vector3 Pole) SmokeHand(ArmRig arm, float beat)
        {
            var b = body.rotation; float k = Sat; bool table = perch != null && perch.RestZ > 0;
            var chest = rig.Root.TransformPoint(BodyShapes.Torso.Hit(new Vector3(.035f, .865f, .5f), Vector3.back) + new Vector3(.030f, -.045f, .048f)); var chestHand = b * Quaternion.LookRotation(new Vector3(-.62f, .76f, -.12f), new Vector3(.10f, .12f, .98f));
            var easy = rig.Root.TransformPoint(new Vector3(.272f, .835f + .010f * beat * going, .215f + .050f * beat * going)); var easyHand = b * Quaternion.LookRotation(new Vector3(-.16f, .52f, .84f), new Vector3(.72f, .52f, -.20f));
            if (table) { easy = Vector3.Lerp(easy, Root.TransformPoint(new Vector3(.250f, perch.RestY + .150f, perch.RestZ - .010f)), k); easyHand = Quaternion.Slerp(easyHand, Root.rotation * Quaternion.LookRotation(new Vector3(-.18f, .88f, .44f), new Vector3(.62f, .30f, -.40f)), k); }
            var mouth = rig.Anchor(RigAnchor.Mouth); var face = rig.Head.rotation; var lipHand = face * Quaternion.LookRotation(new Vector3(-.82f, .50f, .22f), new Vector3(.27f, .02f, .96f)); var lip = mouth.position - lipHand * (Pinch(arm) - Vector3.up * .033f);
            float h = Soft(held), m = Soft(lips); var at = Vector3.Lerp(Vector3.Lerp(chest, easy, h), lip, m) + b * new Vector3(.045f, 0, .040f) * (4 * m * (1 - m)); return (at, Quaternion.Slerp(Quaternion.Slerp(chestHand, easyHand, h), lipHand, m), b * Vector3.Lerp(new Vector3(.80f, -.52f, -.30f), new Vector3(.78f, -.62f, .06f), m));
        }
        /// <summary>烟夹在手掌的哪一点（手掌坐标）：食指和中指根中间，再往指尖去一点。</summary>
        static Vector3 Pinch(ArmRig arm) { var p = arm.Palm; var m = (p.InverseTransformPoint(arm.Fingers[0].position) + p.InverseTransformPoint(arm.Fingers[1].position)) / 2; m.z += .036f; return m; }

        static string Legs(string wear) => BodyShapes.BareLegs(wear) ? "bare" : wear is "overalls" or "overtee" ? "bib" : "trousers";
        static IEnumerable<(string Key, System.Func<object> Make)> Parts(AnimalRecord a, string wear, CoatPlan coat, int q)
        {
            var b = AnimalBodies.For(a.Id); string l = Legs(wear), k = a.Id + "_" + l; yield return ("leg_" + k, () => BodyShapes.BuildLeg(b, wear)); yield return ("leg_foot_" + a.Id, () => BodyShapes.BuildFoot(b));
            yield return ("fur_leg_" + k + "_q" + q, () => BodyShapes.BuildLegCoat(coat, b, wear)); yield return ("fur_foot_" + a.Id + "_q" + q, () => BodyShapes.BuildFootCoat(coat, b));
            var t = Tails.For(a.Id); if (t != null) { yield return ("tail_" + a.Id, () => Tails.Build(t)); yield return ("fur_tail_" + a.Id + "_q" + q, () => Tails.BuildCoat(t, coat, b.Wool)); } if (BodyShapes.HasSkirt(wear)) yield return ("skirt_" + wear, () => BodyShapes.BuildSkirt(wear)); if (wear == "gown") yield return ("skirt_lap", BodyShapes.BuildLap);
            var nose = Trunks.For(a.Id); if (nose != null) yield return ("trunk_" + a.Id, () => Tails.Build(nose));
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
            TailLife Grow(string name, string key, TailPlan plan, Transform on, Vector3 at, bool hairy)
            {
                var root = Prim.Node(name, on, at); var joints = new TailBones(plan); var bones = new Transform[TailBones.Count]; for (int i = 0; i < bones.Length; i++) bones[i] = Prim.Node("T" + i, i == 0 ? root : bones[i - 1], i == 0 ? Vector3.zero : joints.Joint(i) - joints.Joint(i - 1));
                var skin = Prim.Node("Skin", root); rig.Skin(skin, key, () => Tails.Build(plan), true, bones, root, .45f); if (hairy) { var fur = Prim.Node("Fur", skin); if (!rig.Skin(fur, "fur_" + key + "_q" + q, () => Tails.BuildCoat(plan, coat, b.Wool), false, bones, root, .45f)) Object.DestroyImmediate(fur.gameObject); }
                var life = root.gameObject.AddComponent<TailLife>(); life.Bones = bones; life.Plan = plan; return life;
            }
            var back = Tails.For(a.Id); if (back != null) tail = Grow("Tail", "tail_" + a.Id, back, rig.Root, BodyShapes.Torso.Hit(new Vector3(0, .585f, -.5f), Vector3.forward) + Vector3.forward * .012f, true);
            var nose = Trunks.For(a.Id); if (nose != null) trunk = Grow("Trunk", "trunk_" + a.Id, nose, rig.Head, Trunks.Root, false);
            if (wear == "gown") { foreach (var l in legs) under.Add(l.Hip.Find("Leg").gameObject); lap = rig.Part("Lap", rig.Root, "skirt_lap", BodyShapes.BuildLap).transform; lap.gameObject.SetActive(false); }
            if (BodyShapes.HasSkirt(wear)) skirt = rig.Part("Skirt", rig.Root, "skirt_" + wear, () => BodyShapes.BuildSkirt(wear)).transform; if (skirt != null) skirt.localPosition = new Vector3(0, BodyShapes.SkirtTop, 0);
            gaze = rig.Root.GetComponentInChildren<IGaze>(true); foreach (var side in new[] { HandSide.Left, HandSide.Right }) { var arm = rig.Arm(side); float s = side == HandSide.Right ? 1 : -1; arm.Wrist.localRotation = Quaternion.Euler(4, 0, -s * Palm); }
            Put(Root.position, Root.eulerAngles.y);
        }

        public void HeadLayer(int layer) { foreach (var g in rig.Covers) foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }

        Vector3 flow; float yaw, spin, going, shuffle, clock, lookYaw, lookPitch, headYaw, headPitch, vy, vp, sway, wasHead; bool turning, fresh = true;
        public void Put(Vector3 ground, float to) { Root.SetPositionAndRotation(ground, Quaternion.Euler(0, to, 0)); yaw = lookYaw = wasHead = to; headYaw = headPitch = 0; flow = Vector3.zero; Speed = going = shuffle = spin = 0; turning = false; fresh = true; air = climb = sink = Dip = 0; flying = false; high = ground.y; perch = Seat; sat = Seat != null ? 1 : 0; if (perch != null) yaw = perch.Yaw; Root.rotation = Quaternion.Euler(0, yaw, 0); foreach (var h in hands) { h.On = 0; h.Until = 0; } Pose(0); }

        public void Step(Vector3 ground, float toYaw, float pitch, float dt)
        {
            var moved = ground - Root.position; moved.y = 0; if (fresh || moved.magnitude > 1.6f) { if (moved.magnitude > 1.6f) Put(ground, toYaw); fresh = false; moved = Vector3.zero; }
            if (dt <= 1e-5f) return; clock += dt; lookYaw = toYaw; lookPitch = pitch; flow = Vector3.Lerp(flow, moved / dt, 1 - Mathf.Exp(-dt * 16)); Speed = flow.magnitude; if (Seat != null) perch = Seat; sat = Mathf.MoveTowards(sat, Seat != null ? 1 : 0, dt / SitTime); if (sat <= 0) perch = null; Puffing(dt); Fly(ground.y, dt); bool walks = Speed > .22f && Seat == null; going = Mathf.MoveTowards(going, walks ? 1 : 0, dt * (walks ? 9 : 5.5f));
            // 身子朝哪边：走着就跟着眼睛；站着时头先转，转多了才挪脚
            float face = Seat != null ? Seat.Yaw : toYaw, off = Mathf.DeltaAngle(yaw, face); if (walks || Seat != null) turning = true; else if (Mathf.Abs(off) > HeadMost || Smoking && off > Shy) turning = true; else if (Mathf.Abs(off) < HeadRest) turning = false;
            float was = yaw; yaw = turning ? Mathf.SmoothDampAngle(yaw, face, ref spin, walks ? TurnQuick : Seat != null ? .13f : TurnSlow, 900, dt) : yaw; if (!turning) spin = 0; float rate = Mathf.DeltaAngle(was, yaw) / dt; shuffle = Mathf.MoveTowards(shuffle, !walks && Seat == null && Mathf.Abs(rate) > 30 ? 1 : 0, dt * 7);
            Steps += Speed * dt / Stride(Speed) * (1 - Sat) * (1 - air) + (walks || Seat != null ? 0 : Mathf.Min(Mathf.Abs(rate), 300) / 300 * 2.6f * dt); Root.SetPositionAndRotation(ground, Quaternion.Euler(0, yaw, 0));
            headYaw = Mathf.SmoothDamp(headYaw, Mathf.Clamp(Mathf.DeltaAngle(yaw, toYaw), -78, 78), ref vy, .05f, 2000, dt); headPitch = Mathf.SmoothDamp(headPitch, Mathf.Clamp(pitch, -42, 38), ref vp, .05f, 2000, dt); sway = Mathf.Lerp(sway, rate, 1 - Mathf.Exp(-dt * 8)); Pose(dt); if (tail != null) tail.Advance(dt, rate, Steps, going); if (trunk != null) trunk.Advance(dt, Mathf.DeltaAngle(wasHead, yaw + headYaw) / dt, Steps, going * .6f); wasHead = yaw + headYaw;
        }
        /// <summary>离没离地、正往上还是往下，都从高度看出来，所以朋友那边只要传高度。落地那一下按掉下来多快弯膝盖，像弹簧一样弹回来。</summary>
        void Fly(float y, float dt)
        {
            float v = Mathf.Clamp((y - high) / dt / WalkMetrics.JumpSpeed, -1.2f, 1.2f); bool up = y > .012f && Seat == null; if (flying && !up) { if (Seat == null) { Landings++; sink = Mathf.Clamp(-climb, .3f, 1) * Knees * WalkMetrics.JumpSpeed; } climb = 0; } else climb = Mathf.Lerp(climb, up ? v : 0, 1 - Mathf.Exp(-dt * 26));
            flying = up; high = y; air = Mathf.MoveTowards(air, up ? 1 : 0, dt * (up ? 13 : 18)); for (int i = 0; i < 2; i++) { float d = dt / 2; sink += (-430 * Dip - 27 * sink) * d; Dip += sink * d; }
        }
        /// <summary>一个来回跨多远（米）。</summary>
        public static float StrideOf(float v) => StrideAt0 + StridePer * v;
        float Stride(float v) => StrideOf(v) * small;

        // 脚底怎么滚：脚尖往下 tip 度时踮着脚掌，往上时用脚跟撑着。返回脚踝比平踩时往前、往上多少
        const float Ball = .085f, Heel = .050f;
        static Vector2 Roll(float tip)
        {
            float a = Mathf.Abs(tip) * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a), h = BodyShapes.Ankle; return tip >= 0 ? new Vector2(Ball - Ball * c + h * s, Ball * s + h * c - h) : new Vector2(Heel * c - h * s - Heel, Heel * s + h * c - h);
        }
        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        /// <summary>按现在的步子摆好全身。p 是一条腿走到哪了：0 脚跟着地，到 stand 蹬离地面，剩下的在空中往前荡。左腿在前时右手在前，肩膀反着胯拧一点。</summary>
        void Pose(float dt)
        {
            float run = Mathf.InverseLerp(WalkMetrics.Walk * 1.08f, WalkMetrics.Run * .92f, Speed), stride = Stride(Speed), stand = Mathf.Lerp(StandWalk, StandRun, run), reach = stride * stand, t = Steps * Mathf.PI * 2, k = Sat; var way = Quaternion.Inverse(Root.rotation) * flow; way = Speed > .01f ? way / Speed : Vector3.forward;
            float fore = Mathf.Clamp(way.z * 1.6f + .45f, -1, 1), roll = way.z > 0 ? Mathf.Lerp(.30f, 1, way.z) : Mathf.Lerp(.30f, -.45f, -way.z);   // 往前走多少算往前；横着、倒着走时脚跟脚掌滚得少
            // 身子：走路时脚着地那一下最低，跑步时踩实了最低；重心往踩着的那只脚偏一点
            float strike = reach * .5f - .02f, dip = Mathf.Max(.012f, WalkMetrics.Rise + BodyShapes.Hip.y - (.070f + Mathf.Sqrt(Mathf.Max(.09f, .385f - strike * strike))) - .010f), beat2 = -Mathf.Cos(t * 2 - Mathf.Lerp(.5f, Mathf.PI * 2 * stand, run)), bob = Mathf.Lerp(.010f, .027f, run) * beat2 * Mathf.Min(1, .4f + small * .6f), breath = .0030f * Mathf.Sin(clock * 1.8f) * (1 - going);
            float lean = Mathf.Lerp(2f, 10f, run) * going, side = Mathf.Sin(t), across = Mathf.Cos(t); float seatY = perch != null ? perch.High + SitHip - BodyShapes.Hip.y : 0, seatLean = perch != null ? perch.Lean : 0;
            body.localPosition = new Vector3(-Mathf.Lerp(.014f, .006f, run) * side * going, Mathf.Lerp(WalkMetrics.Rise + (bob - Mathf.Lerp(dip, dip * .75f + .012f, run)) * going - .006f * shuffle, seatY, k) + breath - Dip * (1 - k), 0);
            body.localRotation = Quaternion.Euler(Mathf.Lerp(lean * way.z, seatLean, k), -Mathf.Lerp(5f, 9f, run) * across * going * fore, -lean * .6f * way.x + Mathf.Lerp(1.2f, .6f, run) * side * going - Mathf.Clamp(sway * .012f, -4, 4) * going) * Quaternion.Euler(Dip * 130 - 5 * climb * air, 0, 0);
            float turned = Mathf.Lerp(headYaw, Mathf.Min(headYaw, Shy), Soft(lips)); var still = Quaternion.Inverse(body.localRotation); rig.Head.localRotation = Quaternion.Slerp(Quaternion.identity, still, .75f) * Quaternion.Euler(headPitch * .72f, turned, -turned * .05f); if (gaze != null) gaze.Told = new Vector2(headYaw, headPitch);   // 头先摆好，抽烟的手才找得准嘴
            float top = 1 - Mathf.Min(1, climb * climb), rise = Mathf.Clamp01(climb), fall = Mathf.Clamp01(-climb);   // 跳：到最高点几成、正往上几成、正往下几成

            float push = Mathf.Lerp(42, 54, run), land = Mathf.Lerp(-17, -5, run); Vector2 off = Roll(push * roll), on = Roll(land * roll);
            for (int i = 0; i < 2; i++)
            {
                var l = legs[i]; float p = Steps + i * .5f; p -= Mathf.Floor(p); float z, y, tip;   // z：脚踝在胯前面多少；y：比平踩高多少；tip：脚尖往下多少度
                if (p < stand) { float u = p / stand; tip = (u < .16f ? land * (1 - Smooth(0, .16f, u)) : push * Mathf.Pow(Mathf.InverseLerp(Mathf.Lerp(.46f, .40f, run), 1, u), 1.5f)) * roll; var r = Roll(tip); z = (.5f - u) * reach + r.x; y = r.y; }
                else
                {
                    float q = (p - stand) / (1 - stand), a = -.5f * reach + off.x, b = .5f * reach + on.x, m = -reach / stand * (1 - stand) * .62f, q2 = q * q, q3 = q2 * q; z = a * (2 * q3 - 3 * q2 + 1) + m * (q3 - 2 * q2 + q) + b * (3 * q2 - 2 * q3) + m * (q3 - q2);
                    y = Mathf.Lerp(off.y, on.y, Smooth(0, 1, q)) + Mathf.Lerp(HeelWalk, HeelRun, run) * Mathf.Sin(Mathf.Pow(q, .78f) * Mathf.PI) * small; tip = Mathf.Lerp(push, land, Smooth(Mathf.Lerp(.02f, .16f, run), Mathf.Lerp(.80f, .92f, run), q)) * roll + Mathf.Lerp(6, 26, run) * Mathf.Sin(Mathf.Clamp01(q * 1.7f) * Mathf.PI) * Mathf.Max(0, roll);
                }
                float turn = shuffle * (1 - going) * .045f * Mathf.Max(0, Mathf.Sin((Steps + i * .5f) * Mathf.PI * 2)), wide = Mathf.Lerp(Splay, Mathf.Lerp(Splay * .72f, Splay * .50f, run), going * Mathf.Max(0, fore));
                var at = new Vector3(l.Side * wide, BodyShapes.Ankle + y * going + turn, .012f) + way * (z * going); var foot = Quaternion.Euler(tip * going, l.Side * Mathf.Lerp(Toe, 3, going), 0);
                if (air > 0)
                {   // 离地：脚尖先往下蹬直，到顶上膝盖一收，左脚收得多一点，往下掉时脚再伸平去够地
                    float lead = i == 0 ? 1 : .62f, split = (i == 0 ? 1 : -1) * (.035f + .115f * going); at = Vector3.Lerp(at, new Vector3(l.Side * Splay * .92f, BodyShapes.Ankle + .018f + (Tuck * top * lead + .030f * fall * lead) * small, .012f + split * (1 - .35f * fall) - .055f * top), air); foot = Quaternion.Slerp(foot, Quaternion.Euler(44 * rise + 24 * top - 6 * fall, l.Side * 6, 0), air);
                }
                if (k > 0) { at = Vector3.Lerp(at, new Vector3(l.Side * .112f, BodyShapes.Ankle + perch.Foot, perch.Knee), k); foot = Quaternion.Slerp(foot, Quaternion.Euler(perch.Foot > 0 ? 12 : 0, l.Side * 9, 0), k); } Bend(l, Root.TransformPoint(at), Root.rotation * foot);
            }
            for (int i = 0; i < 2; i++)
            {
                var which = i == 0 ? HandSide.Left : HandSide.Right; var arm = rig.Arm(which); float s = i == 0 ? -1 : 1, beat = -Mathf.Cos(t - .30f + i * Mathf.PI) * going * fore; // 正数是手在前面，比腿慢一点点
                float swing = Mathf.Lerp(3, Mathf.Lerp(3, -9, run), going) + Mathf.Lerp(18, 36, run) * beat + 1.2f * Mathf.Sin(clock * 1.8f + i) * (1 - going), bend = Mathf.Lerp(15, Mathf.Lerp(21, 88, run), going) + Mathf.Lerp(9, 15, run) * beat, out_ = Hang + Mathf.Lerp(0, 5, run) * going, inward = 16 + Mathf.Lerp(4, 15 + 9 * beat, run) * going;
                if (air > 0 || Dip > .002f) { swing = Mathf.Lerp(swing, swing * .5f + 30 * rise + 16 * top - 6 * fall, air) - Dip * 160; bend = Mathf.Lerp(bend, 26 + 26 * top, air) + Dip * 260; out_ += Spread * (.35f + .65f * Mathf.Max(top, fall)) * air; }
                var dir = Quaternion.Euler(-swing, 0, s * out_) * Vector3.down; arm.Shoulder.localRotation = Quaternion.LookRotation(dir, Quaternion.Euler(-swing, -s * inward * .8f, 0) * Vector3.forward); arm.Elbow.localRotation = Quaternion.Euler(-bend, 0, 0); arm.Wrist.localRotation = Quaternion.Euler(4, 0, -s * Palm);
                var h = hands[i]; h.On = Mathf.MoveTowards(h.On, clock < h.Until ? 1 : 0, dt * 6.5f); h.At = dt > 0 ? Vector3.SmoothDamp(h.At, h.Goal, ref h.Speed, .055f, Mathf.Infinity, dt) : h.Goal; float curl = Mathf.Lerp(24, Mathf.Lerp(28, 58, run), going), grip = h.On * h.On * (3 - 2 * h.On);
                if (k > 0)
                {   // 手搭在桌沿上；没有桌子就放在大腿上，穿晚礼裙时放在裙面上
                    bool rest = perch.RestZ > 0; var to = rest ? Root.TransformPoint(new Vector3(s * .185f, perch.RestY + .026f, perch.RestZ)) : lap != null ? lap.TransformPoint(new Vector3(s * .105f, .686f, .200f)) : Vector3.Lerp(legs[i].Hip.position, legs[i].Knee.position, .74f) + Vector3.up * .088f;
                    Lay(arm, s, to, Root.rotation * Quaternion.Euler(rest ? 4 : lap != null ? 10 : 22, -s * (rest ? 16 : 10), -s * 6), k); curl = Mathf.Lerp(curl, rest ? 17 : 21, k); }
                float puff = i == 1 ? Soft(arms) : 0; if (puff > 0) { var (to, hand, pole) = SmokeHand(arm, beat); Lay(arm, s, to, hand, puff, pole); }
                if (grip > 0) { var flat = h.At - arm.Shoulder.position; flat.y = 0; Lay(arm, s, h.At, Quaternion.LookRotation(flat.sqrMagnitude > .001f ? flat : Root.forward) * Quaternion.Euler(14, 0, 0), grip); curl = Mathf.Lerp(curl, 14, grip); }
                for (int n = 0; n < arm.Fingers.Length; n++) arm.Fingers[n].localRotation = Quaternion.Euler(Mathf.Lerp(n == 4 ? curl * .62f : curl, n switch { 0 => 5, 1 => 9, 4 => 14, _ => 52 }, puff), 0, 0);
            }
            {   // 烟：从怀里拿出来以后就一直夹在指间
                var mouth = rig.Anchor(RigAnchor.Mouth).position; var way2 = rig.Head.rotation * new Vector3(0, .06f, 1).normalized;
                smoke = new SmokeLook { Out = drag is Drag.Mouth or Drag.Down || drag == Drag.Away && held > .12f, Heat = glow, Puffs = puffs, Mouth = mouth + way2 * .012f, Way = way2 };
            }
            if (lap != null) { bool down = k > .55f; if (skirt.gameObject.activeSelf == down) { lap.gameObject.SetActive(down); skirt.gameObject.SetActive(!down); } foreach (var g in under) if (g.activeSelf != down) g.SetActive(down); }   // 长裙站着时把腿全盖住了，里面那截不画，迈大步、跳起来膝盖就不会顶破裙子
            if (skirt != null) { skirt.localPosition = new Vector3(0, BodyShapes.SkirtTop - .055f * k, .01f * k); skirt.localRotation = Quaternion.Slerp(Quaternion.Euler(-lean * way.z * .8f + 1.6f * Mathf.Sin(t * 2) * going, 0, 2.4f * Mathf.Sin(t) * going + Mathf.Clamp(sway * .015f, -5, 5)), Quaternion.Euler(-78, 0, 0), k); skirt.localScale = Vector3.Lerp(new Vector3(1 + .10f * fall * air, 1 - .05f * fall * air, 1 + .10f * fall * air), new Vector3(.98f, .58f, .50f), k); }
        }

        /// <summary>手掌放到 to，手朝 hand 那样摆（+Z 指尖，+Y 手背），w 是放过去几成。胳膊肘往外、往下。</summary>
        void Lay(ArmRig arm, float s, Vector3 to, Quaternion hand, float w, Vector3? pole = null)
        {
            Quaternion a = arm.Shoulder.rotation, b = arm.Elbow.rotation, c = arm.Wrist.rotation; var from = arm.Shoulder.position; to -= hand * Vector3.forward * .045f; var d = to - from; float A = arm.UpperLength, B = arm.ForeLength, len = Mathf.Clamp(d.magnitude, .10f, A + B - .002f); var dir = d.normalized;
            var hint = Vector3.ProjectOnPlane(pole ?? body.rotation * new Vector3(s * .75f, -1, -.35f), dir).normalized; float cos = Mathf.Clamp((A * A + len * len - B * B) / (2 * A * len), -1, 1); var elbow = from + (dir * cos + hint * Mathf.Sqrt(1 - cos * cos)) * A; var wrist = from + dir * len;
            arm.Shoulder.rotation = Quaternion.Slerp(a, Quaternion.LookRotation(elbow - from, wrist - elbow), w); arm.Elbow.rotation = Quaternion.Slerp(b, Quaternion.LookRotation(wrist - elbow, from - elbow), w); arm.Wrist.rotation = Quaternion.Slerp(c, hand, w);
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
