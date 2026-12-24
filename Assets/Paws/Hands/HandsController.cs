using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>
    /// 一位玩家的双手：把 HandsModel 的状态变成手臂、手指、牌和烟的样子。
    /// 本人由键鼠操作，其他座位由 HandsPerformer 随机按键，走的是同一套逻辑和动画。
    /// 截图和测试不等真实时间，直接调用 Advance。
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class HandsController : MonoBehaviour, IHandsDriver
    {
        public static readonly List<HandsController> All = new List<HandsController>();

        sealed class Arm
        {
            public HandSide Side; public ArmRig Rig; public Quaternion[] Fingers; public int Index = 0, Middle = 1, Thumb = -1; public HandPoses.CigGrip Grip;
            public HandPose Now, PlayFrom, ResetFrom; public Vector3 OwnShift; public float Heat; public bool Lit; public float Out, Reset, Lungs, Curl, CigHold; public bool Playing;
        }

        public HandsSetup Setup { get; private set; }
        public HandsModel Model { get; private set; }
        public FanView Fan { get; private set; }
        public CigaretteView Cigarette { get; private set; }
        /// <summary>关掉后其他座位不再自己表演，截图时用。</summary>
        public bool AutoPerform = true;
        /// <summary>拖牌时牌要去的位置（世界坐标），由输入部分每帧给。</summary>
        public Pose DragTarget;

        readonly Arm[] arms = new Arm[2]; HandsPerformer performer; HandsInput input; HandsHud hud; HandsDevPanel dev;
        int generation, litSide = -1; float drag, width = 1; Pose card, flightFrom; CardItem flight; Quaternion headBase; bool blocked, publicView;

        public static IHandsDriver Create(HandsSetup s)
        {
            var c = new GameObject("Hands").AddComponent<HandsController>(); c.transform.SetParent(s.Rig.Root, false); c.Init(s); return c;
        }

        void Init(HandsSetup s)
        {
            Setup = s; Model = new HandsModel(s.Cards); generation = Model.Generation; headBase = s.Rig.Head.localRotation; All.RemoveAll(x => x == null); All.Add(this);
            for (int i = 0; i < 2; i++) arms[i] = MakeArm((HandSide)i);
            Fan = new FanView(Model, s, transform); Cigarette = new CigaretteView(s, transform);
            if (!s.IsLocal) performer = new HandsPerformer(Model, s.Seat * 7919 + 17);
            else if (s.Camera != null) { hud = new HandsHud(this, s.Camera, transform); dev = new HandsDevPanel(this, hud); input = new HandsInput(this, hud, dev); }
            Advance(0);
        }

        Arm MakeArm(HandSide side)
        {
            var a = new Arm { Side = side, Rig = Setup.Rig.Arm(side) }; var f = a.Rig.Fingers; float s = side == HandSide.Right ? 1 : -1; a.Fingers = new Quaternion[f.Length];
            for (int i = 0; i < f.Length; i++) a.Fingers[i] = f[i].localRotation;
            float X(int i) => a.Rig.Palm.InverseTransformPoint(f[i].position).x * s;   // 最小的是食指一侧
            var order = new List<int>(); int four = Mathf.Min(4, f.Length); if (f.Length > 4) a.Thumb = 4; for (int i = 0; i < four; i++) order.Add(i); order.Sort((p, q) => X(p).CompareTo(X(q)));
            if (f.Length > 1) { a.Index = order[0]; a.Middle = order[1]; var m = (a.Rig.Palm.InverseTransformPoint(f[a.Index].position) + a.Rig.Palm.InverseTransformPoint(f[a.Middle].position)) / 2; a.Grip = new HandPoses.CigGrip { Point = new Vector3(m.x * s, m.y, m.z + .036f), Dir = Vector3.up }; }
            else a.Grip = new HandPoses.CigGrip { Point = new Vector3(0, 0, .07f), Dir = Vector3.up };
            return a;
        }

        // ================= IHandsDriver =================
        public void ResetHands() => Model.Reset(Model.Now);
        public TableResult Stats() => Model.Stats();
        public bool InputBlocked { get => blocked; set { if (value && !blocked) Model.CancelAll(Model.Now); blocked = value; hud?.Show(!value); } }

        /// <summary>读一次键鼠。测试也用它。</summary>
        public void ReadInput() => input?.Tick();
        public void ToggleDevPanel() => dev?.Toggle();
        /// <summary>打开“从对座看自己”的镜头。</summary>
        public Camera ShowOther(bool fullScreen) => dev?.ShowOther(fullScreen);

        void LateUpdate() { if (Model == null) return; float dt = Mathf.Min(Time.deltaTime, .1f) * HandsClock.Scale; ReadInput(); Advance(dt); dev?.Tick(); }
        void OnApplicationFocus(bool on) { if (!on && Setup != null && Setup.IsLocal) Model.CancelAll(Model.Now); }
        void OnDestroy() { All.Remove(this); Cigarette?.Dispose(); dev?.Dispose(); Fan?.Clear(); }

        /// <summary>推进逻辑时间并摆好姿势。</summary>
        public void Advance(float dt)
        {
            double now = Model.Now + dt; if (performer != null && AutoPerform) performer.Tick(now); else Model.Step(now);
            Animate(dt); hud?.Refresh(dt);
        }

        // ================= 动画 =================
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        Vector3 ToSeat(Transform t) => Setup.Rig.Root.InverseTransformPoint(t.position);
        Pose World(Vector3 p, Quaternion r) => new Pose(Setup.Rig.Root.TransformPoint(p), Setup.Rig.Root.rotation * r);

        BodyPoints Points(HandSide side)
        {
            var r = Setup.Rig; Vector3 S(Vector3 v) => SeatMetrics.For(v, side);   // 换到右手一侧
            return new BodyPoints { Fan = S(ToSeat(r.Anchor(RigAnchor.Fan))) - Vector3.forward * Fan.TuckIn, Mouth = S(ToSeat(r.Anchor(RigAnchor.Mouth))), Chin = S(ToSeat(r.Anchor(RigAnchor.Chin))), Nape = S(ToSeat(r.Anchor(side == HandSide.Right ? RigAnchor.NapeRight : RigAnchor.NapeLeft))), Ashtray = SeatMetrics.Ashtray };
        }

        void Animate(float dt)
        {
            if (generation != Model.Generation) { generation = Model.Generation; flight = null; drag = 0; litSide = -1; foreach (var a in arms) { a.ResetFrom = a.Now; a.Reset = 1; a.Lungs = 0; } }
            if (performer != null) SwayHead();
            width = Mathf.MoveTowards(width, Mathf.Min(3f, Mathf.Max(0, (Model.Hand.Count - 1) / 2f)) / 3f, dt * 2.5f);
            float gone0 = Ease(arms[0].Out * 9), gone1 = Ease(arms[1].Out * 9), both = Mathf.Min(gone0, gone1), step = dt / HandsTuning.FanOpenSeconds;
            Fan.Lean = Mathf.MoveTowards(Fan.Lean, HandsTuning.FanLean * (gone0 - gone1), HandsTuning.FanLean * step);   // 左手离开就靠向右手
            Fan.Gather = Mathf.MoveTowards(Fan.Gather, both, both > Fan.Gather ? step * 2 : step); Fan.Arrange(dt); MoveDraggedCard(dt);
            foreach (var a in arms) { var p = PoseOf(a, dt); if (a.Reset > 0) { a.Reset = Mathf.Max(0, a.Reset - dt / .15f); p = HandPose.Lerp(p, a.ResetFrom, Ease(a.Reset)); } a.Now = p; Apply(a); }
            foreach (var a in arms) { CarryCard(a); MoveCigarette(a, dt); }
            Cigarette.Tick(dt);
        }

        /// <summary>临时换成别人眼里的样子（牌面盖住、选中不抬高、烟正好在嘴边），画完再换回来。</summary>
        public void ShowPublic(bool on)
        {
            Fan.ShowPublic(on); publicView = on;
            foreach (var a in arms)
            {
                if (a.OwnShift == Vector3.zero) continue; var palm = a.Rig.Palm; Vector3 from = palm.position; var turn = palm.rotation; Apply(a); PlaceCigarette(a);
                var held = Model[a.Side].Card; if (held == null) continue; var c = Fan.PoseOf(held); turn = palm.rotation * Quaternion.Inverse(turn); Fan.Attach(held, new Pose(palm.position + turn * (c.position - from), turn * c.rotation), 1);   // 手里的牌跟着手走
            }
        }

        /// <summary>其他座位的头轻轻转动，看起来像活的。本人的头由镜头管。</summary>
        void SwayHead()
        {
            float t = (float)Model.Now, k = HandsTuning.HeadSway, s = Setup.Seat * 13.7f;
            Setup.Rig.Head.localRotation = headBase * Quaternion.Euler((Mathf.PerlinNoise(t * .21f, s) - .5f) * k, (Mathf.PerlinNoise(t * .16f, s + 40) - .5f) * 2 * k, (Mathf.PerlinNoise(t * .13f, s + 80) - .5f) * k * .6f);
        }

        /// <summary>这只手此刻的姿势，座位坐标系。</summary>
        HandPose PoseOf(Arm a, float dt)
        {
            var side = a.Side; var h = Model[side]; var b = Points(side); a.OwnShift = Vector3.zero; var rest = HandPoses.Rest(b, Mathf.Clamp01(Fan.Lean * (side == HandSide.Right ? 1 : -1) / HandsTuning.FanLean), width);   // 跟着牌扇实际靠过来多少，手和牌不会错开
            HandPose p; a.Lungs = h.Action == HandAction.Smoke ? a.Lungs : 0;
            if (h.Action != HandAction.None)
            {
                float q = Model.Progress(side), over = Model.HeldSeconds(side) - HandTiming.ActionSeconds; a.Out = q; var mate = Model[(HandSide)(1 - (int)side)].Action; float crowd = mate == HandAction.TouchChin || mate == HandAction.Smoke ? Ease(Model.Progress((HandSide)(1 - (int)side)) * 1.4f) : 0; p = HandPoses.Evaluate(h.Action, q, b, rest, a.Grip, crowd);
                if (over > 0) Linger(h.Action, over, q, ref p);
                if (Setup.IsLocal && h.Action == HandAction.Smoke) a.OwnShift = SeatMetrics.For(HandsTuning.OwnSmokeShift * Ease((q - .55f) / .45f), side);
                if (Setup.IsLocal && h.Action == HandAction.TouchChin) a.OwnShift = SeatMetrics.For(HandsTuning.OwnChinShift * Ease((q - .15f) / .5f), side);
                return p.For(side);
            }
            if ((Model.Dragging && Model.TouchSide == side) || (Model.Flight != null && Model.FlightSide == side && !Model.FlightPlay))
            {
                float w = Ease((float)(Model.Now - Model.DragStart) / .10f); if (Model.Flight != null) w *= 1 - Ease(((float)(Model.Now - Model.FlightStart) - .235f) / .15f); a.Out = w;
                var q = Quaternion.Inverse(Setup.Rig.Root.rotation); return HandPose.Lerp(rest.For(side), HandPoses.Holding(Setup.Rig.Root.InverseTransformPoint(card.position), q * card.rotation, side), w);
            }
            if (h.Playing && !a.Playing) a.PlayFrom = a.Now;
            a.Playing = h.Playing;
            if (h.Playing)
            {
                float t = (float)(Model.Now - h.Start), back = Ease((t - .50f) / .80f); a.Out = 1 - back;
                return HandPose.Lerp(HandPose.Lerp(a.PlayFrom, HandPoses.Push(b).For(side), Ease(t / .30f)), rest.For(side), back);
            }
            a.Out = 0; return rest.For(side);
        }

        /// <summary>到位以后保持活着：摸下巴、摸后颈轻轻蹭，抽烟一口一口来。空手和带牌一样。</summary>
        static void Linger(HandAction action, float over, float q, ref HandPose p)
        {
            float w = Ease(over / .5f) * q;
            if (action == HandAction.TouchChin) { p.Pos += new Vector3(.004f, .008f, 0) * (Mathf.Sin(over * 4.2f) * w); p.Curl += 3 * Mathf.Sin(over * 4.2f - .6f) * w; }
            else if (action == HandAction.TouchNape) { p.Pos += new Vector3(.006f, .006f, 0) * (Mathf.Sin(over * 3.6f) * w); p.Curl += 3 * Mathf.Sin(over * 3.6f) * w; }
            else if (action == HandAction.Smoke) p = HandPoses.Away(p, AwayAt(over) * q);
        }
        static float AwayAt(float over) { float t = over % HandsTuning.SmokeLoop; return Ease((t - HandsTuning.Inhale) / .5f) * (1 - Ease((t - HandsTuning.SmokeLoop + .75f) / .75f)); }

        void Apply(Arm a)
        {
            var w = World(a.Now.Pos + (publicView ? Vector3.zero : a.OwnShift), a.Now.Rot); ArmIk.Solve(a.Rig, w.position, w.rotation, Setup.Rig.Root.rotation * a.Now.Pole);
            float q = Model.Progress(a.Side); a.CigHold = Model.IsSmoking(a.Side) ? Ease((q - HandsTuning.CigFrom) / (HandsTuning.CigTo - HandsTuning.CigFrom)) : 0;
            for (int i = 0; i < a.Fingers.Length; i++)
            {
                float smoke = i == a.Index ? 5 : i == a.Middle ? 9 : 52, c = Mathf.Lerp(a.Now.Curl * (i == a.Index ? .85f : 1f), smoke, Model.IsSmoking(a.Side) ? Ease(q / HandsTuning.CigFrom) : 0);
                if (i == a.Thumb) c = Mathf.Lerp(HandsTuning.ThumbRest, Model.IsSmoking(a.Side) ? HandsTuning.ThumbSmoke : HandsTuning.ThumbPinch, Ease(a.Out / HandsTuning.GrabFrom));
                a.Rig.Fingers[i].localRotation = a.Fingers[i] * Quaternion.Euler(c, 0, 0);
            }
        }

        Pose GripOf(Arm a)
        {
            var root = Setup.Rig.Root; var t = a.Rig.Palm; var p = HandPoses.HeldCard(root.InverseTransformPoint(t.position), Quaternion.Inverse(root.rotation) * t.rotation, a.Side, Model[a.Side].Action, Model.Progress(a.Side)); return World(p.position, p.rotation);
        }

        /// <summary>做动作时牌夹在指间；快到位时塞进领口后面或桌下腿边。</summary>
        void CarryCard(Arm a)
        {
            var h = Model[a.Side]; if (h.Card == null) return; float q = Model.Progress(a.Side);
            Fan.Attach(h.Card, GripOf(a), Ease((q - HandsTuning.GrabFrom) / (HandsTuning.GrabTo - HandsTuning.GrabFrom)));
            float tuck = h.Hides ? Ease((q - HandsTuning.TuckFrom) / (1 - HandsTuning.TuckFrom)) : 0; if (tuck <= 0) return;
            if (h.Action == HandAction.LowerHand) Fan.Attach(h.Card, World(SeatMetrics.For(new Vector3(.20f, .50f, .12f), a.Side), Quaternion.LookRotation(Vector3.up, Vector3.back)), tuck);   // 牌背朝上，塞进腿边时也不露牌面
            else { var nape = Setup.Rig.Anchor(a.Side == HandSide.Right ? RigAnchor.NapeRight : RigAnchor.NapeLeft); Fan.Attach(h.Card, new Pose(nape.position - Setup.Rig.Root.up * .085f + Setup.Rig.Root.forward * .015f, Setup.Rig.Root.rotation * Quaternion.LookRotation(Vector3.forward, Vector3.up)), tuck); }
        }

        void MoveDraggedCard(float dt)
        {
            if (Model.Dragging)
            {
                drag = Mathf.MoveTowards(drag, 1, dt / .12f); var slot = Fan.PoseOf(Model.Touch); float w = Ease(drag);
                card = Reach(new Pose(Vector3.Lerp(slot.position, DragTarget.position, w), Quaternion.Slerp(slot.rotation, DragTarget.rotation, w)), Model.TouchSide); Fan.Attach(Model.Touch, card, 1); return;
            }
            drag = 0;
            if (Model.Flight != null && Model.Flight != flight) flightFrom = card;
            flight = Model.Flight;
            if (flight != null && !Model.FlightPlay) { var slot = Fan.PoseOf(flight); float t = Ease((float)(Model.Now - Model.FlightStart) / .235f); card = new Pose(Vector3.Lerp(flightFrom.position, slot.position, t), Quaternion.Slerp(flightFrom.rotation, slot.rotation, t)); Fan.Attach(flight, card, 1); }
        }

        /// <summary>牌拖得太远时停在手够得着的地方，手不会和牌分开。</summary>
        Pose Reach(Pose c, HandSide side)
        {
            var h = HandPoses.Holding(c.position, c.rotation, side); var hand = h.Pos - h.Rot * Setup.Rig.Arm(side).Palm.localPosition; var root = Setup.Rig.Arm(side).Shoulder.position; var d = hand - root; if (d.magnitude <= HandsTuning.MaxReach) return c;
            c.position += root + d.normalized * HandsTuning.MaxReach - hand; return c;
        }

        void MoveCigarette(Arm a, float dt)
        {
            var side = a.Side; bool smoking = Model.IsSmoking(side); float q = smoking ? Model.Progress(side) : 0, over = Model.HeldSeconds(side) - HandTiming.ActionSeconds, heat = 0; bool stopped = Model[side].Stop.HasValue;
            if (smoking && over > 0)
            {
                litSide = (int)side; float t = over % HandsTuning.SmokeLoop; bool inhaling = t < HandsTuning.Inhale && !stopped; heat = inhaling ? Ease(t / .25f) * (1 - Ease((t - HandsTuning.Inhale + .15f) / .15f) * .5f) : 0; if (inhaling) a.Lungs += dt;
                if (a.Lungs > .25f && (stopped || (t > HandsTuning.Inhale + .40f))) { a.Lungs = 0; var m = Setup.Rig.Anchor(RigAnchor.Mouth); Cigarette.Exhale(m.position + Setup.Rig.Root.forward * .012f, Setup.Rig.Head.rotation * Quaternion.Inverse(headBase) * new Vector3(0, .06f, 1).normalized); }
            }
            a.Heat = heat; a.Lit = litSide == (int)side; PlaceCigarette(a);
        }

        void PlaceCigarette(Arm a)
        {
            var side = a.Side; float s = side == HandSide.Right ? 1 : -1; var g = a.Grip; var palm = a.Rig.Palm; var inHand = new Pose(palm.position + palm.rotation * new Vector3(g.Point.x * s, g.Point.y, g.Point.z), palm.rotation * Quaternion.LookRotation(g.Dir, Vector3.back));
            Cigarette.Set(side, Cigarette.Resting(Setup.Rig, side), inHand, a.CigHold, a.Lit, a.Heat);
        }
    }
}
