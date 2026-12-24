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
            public HandPose Now, Own, PlayFrom, ResetFrom; public Vector3 OwnShift; public HandPose? OwnPoint; public float Heat; public bool Lit; public float Out, Reset, Lungs, Curl, CigHold, Point; public Vector3 PointTo; public bool Playing;
        }

        public HandsSetup Setup { get; private set; }
        public HandsModel Model { get; private set; }
        public FanView Fan { get; private set; }
        public CigaretteView Cigarette { get; private set; }
        /// <summary>关掉后其他座位不再自己表演，截图时用。</summary>
        public bool AutoPerform = true;
        /// <summary>拖牌时牌要去的位置（世界坐标），由输入部分每帧给。</summary>
        public Pose DragTarget;
        /// <summary>警长指人时，对方脸的位置（世界坐标）。null 是放下手。</summary>
        public Vector3? PointAt;
        float slap = 99;
        /// <summary>抢铃：右手往桌上拍一下。</summary>
        public void Slap() => slap = 0;
        /// <summary>其他座位的陪练，本人和联机的真人是 null。</summary>
        public HandsPerformer Performer => performer;
        /// <summary>联机时，这双手的钟由谁说了算。null 就是跟着画面走。</summary>
        public System.Func<float, double> Clock;
        /// <summary>联机时别处的人发来的样子：头朝哪边、牌拖到哪里。</summary>
        public SeatPose Seen; Vector2 seenTurn;

        readonly Arm[] arms = new Arm[2]; HandsPerformer performer; HandsInput input; HandsHud hud; HandsDevPanel dev;
        int generation, litSide = -1; float drag, width = 1; Pose card, flightFrom; CardItem flight; Quaternion headBase; IGaze gaze; float free = 1; Pose ownPlace = Pose.identity; bool blocked, publicView;

        public static IHandsDriver Create(HandsSetup s)
        {
            var c = new GameObject("Hands").AddComponent<HandsController>(); c.transform.SetParent(s.Rig.Root, false); c.Init(s); return c;
        }

        void Init(HandsSetup s)
        {
            Setup = s; Model = new HandsModel(s.Cards); generation = Model.Generation; headBase = s.Rig.Head.localRotation; gaze = s.Rig.Head.GetComponentInChildren<IGaze>(true); All.RemoveAll(x => x == null); All.Add(this);
            for (int i = 0; i < 2; i++) arms[i] = MakeArm((HandSide)i);
            Fan = new FanView(Model, s, transform); Cigarette = new CigaretteView(s);
            if (s.Online) HandsClock.Scale = 1; if (s.Remote) { } else if (!s.IsLocal) performer = new HandsPerformer(Model, s.Seat * 7919 + 17);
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
        /// <summary>把牌收回来重新练。正式开局时不行。</summary>
        public void ResetHands() { if (Model.Rule == null && !Setup.Online) Model.Reset(Model.Now); }
        public TableResult Stats() => Model.Stats();
        public bool InputBlocked { get => blocked; set { if (value && !blocked) Model.CancelAll(Model.Now); blocked = value; } }

        /// <summary>联机的真人走了，电脑接着打。</summary>
        public HandsPerformer TakeOver() { if (performer != null || Setup.IsLocal) return performer; Setup.Remote = false; Clock = null; Seen = default; return performer = new HandsPerformer(Model, Setup.Seat * 7919 + 17); }
        /// <summary>自己这一刻的样子，发给别人看的。位置按身体算，不受自己转头影响。</summary>
        public SeatPose Show(float yaw, float pitch)
        {
            var p = new SeatPose { Yaw = yaw, Pitch = pitch, Drag = Model.Dragging }; if (!p.Drag) return p; var root = Setup.Rig.Root; var at = root.InverseTransformPoint(DragTarget.position); var q = Quaternion.Inverse(root.rotation) * DragTarget.rotation; p.X = at.x; p.Y = at.y; p.Z = at.z; p.Qx = q.x; p.Qy = q.y; p.Qz = q.z; p.Qw = q.w; return p;
        }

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
            double now = Clock != null ? Clock(dt) : Model.Now + dt; if (performer != null && AutoPerform) performer.Tick(now); else Model.Step(now);
            Animate(dt); if (hud == null) return;
            bool show = !blocked && !Model.Frozen; if (hud.Canvas.gameObject.activeSelf != show) hud.Show(show); if (show) hud.Refresh(dt);   // 开着菜单、被警长叫停时不显示按键面板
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
            if (performer != null || Setup.Remote) SwayHead(dt);
            RaiseToPoint(dt); width = Mathf.MoveTowards(width, Mathf.Min(3f, Mathf.Max(0, (Model.Hand.Count - 1) / 2f)) / 3f, dt * 2.5f);
            float gone0 = Ease(arms[0].Out * 9), gone1 = Ease(arms[1].Out * 9), both = Mathf.Min(gone0, gone1), step = dt / HandsTuning.FanOpenSeconds;
            Fan.Lean = Mathf.MoveTowards(Fan.Lean, HandsTuning.FanLean * (gone0 - gone1), HandsTuning.FanLean * step);   // 左手离开就靠向右手
            Fan.Gather = Mathf.MoveTowards(Fan.Gather, both, both > Fan.Gather ? step * 2 : step); Fan.Arrange(dt); MoveDraggedCard(dt);
            slap += dt; foreach (var a in arms) { var p = PoseOf(a, dt); if (a.Side == HandSide.Right && slap < HandsTuning.SlapBack) p = Slapping(a, p); if (a.Reset > 0) { a.Reset = Mathf.Max(0, a.Reset - dt / .15f); p = HandPose.Lerp(p, a.ResetFrom, Ease(a.Reset)); } a.Own = a.OwnPoint.HasValue && a.Reset <= 0 ? a.OwnPoint.Value : p; a.Own.Pos += a.OwnShift; a.Now = p; Apply(a); }
            foreach (var a in arms) { CarryCard(a); MoveCigarette(a, dt); }
            Cigarette.Tick(dt);
        }

        /// <summary>
        /// 临时换成别人眼里的样子（身体正对桌子、牌面盖住、选中不抬高、烟正好在嘴边），画完再换回来。
        /// 联机时要发给别人的也是这个样子：座位坐标系里的 Now，不是本人画面里的 Own。
        /// </summary>
        public void ShowPublic(bool on)
        {
            Fan.ShowPublic(on); publicView = on; var root = Setup.Rig.Root;
            if (on) { ownPlace = new Pose(root.localPosition, root.localRotation); root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); } else root.SetLocalPositionAndRotation(ownPlace.position, ownPlace.rotation);
            foreach (var a in arms)
            {
                if (a.OwnShift == Vector3.zero && !a.OwnPoint.HasValue) { PlaceCigarette(a); continue; } var palm = a.Rig.Palm; Vector3 from = palm.position; var turn = palm.rotation; Apply(a); PlaceCigarette(a);
                var held = Model[a.Side].Card; if (held == null) continue; var c = Fan.PoseOf(held); turn = palm.rotation * Quaternion.Inverse(turn); Fan.Attach(held, new Pose(palm.position + turn * (c.position - from), turn * c.rotation), 1);   // 手里的牌跟着手走
            }
        }

        /// <summary>其他座位的头轻轻转动，看谁就朝谁转一点。手正摸着脸或后颈时少转。本人的头由镜头管。</summary>
        void SwayHead(float dt)
        {
            float t = (float)Model.Now, k = HandsTuning.HeadSway, s = Setup.Seat * 13.7f;
            var look = gaze != null ? gaze.Turn : Vector2.zero; bool busy = Model[HandSide.Left].Action != HandAction.None || Model[HandSide.Right].Action != HandAction.None; free = Mathf.MoveTowards(free, busy ? .3f : 1, dt * 1.6f);
            if (Setup.Remote && Seen.Person) { seenTurn = Vector2.Lerp(seenTurn, new Vector2(Seen.Yaw * HandsTuning.SeenYaw, -Seen.Pitch * HandsTuning.SeenPitch), 1 - Mathf.Exp(-dt * 12)); look = seenTurn; k *= .35f; }   // 真人的头跟着他自己的镜头转
            Setup.Rig.Head.localRotation = headBase * Quaternion.Euler(-look.y * free, look.x * free, 0) * Quaternion.Euler((Mathf.PerlinNoise(t * .21f, s) - .5f) * k, (Mathf.PerlinNoise(t * .16f, s + 40) - .5f) * 2 * k, (Mathf.PerlinNoise(t * .13f, s + 80) - .5f) * k * .6f);
        }

        /// <summary>这只手此刻的姿势，座位坐标系。</summary>
        HandPose PoseOf(Arm a, float dt)
        {
            var side = a.Side; var h = Model[side]; var b = Points(side); a.OwnShift = Vector3.zero; a.OwnPoint = null; var rest = HandPoses.Rest(b, Mathf.Clamp01(Fan.Lean * (side == HandSide.Right ? 1 : -1) / HandsTuning.FanLean), width);   // 跟着牌扇实际靠过来多少，手和牌不会错开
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
            a.Out = 0; if (a.Point <= 0) return rest.For(side);
            float up = Ease(a.Point); a.Out = up; if (Setup.IsLocal) a.OwnPoint = OwnPoint(a, rest, up); return Reaching(rest, HandPoses.Point(a.PointTo), up).For(side);
        }
        /// <summary>拍桌：先抬一点，再拍下去，停一下，收回来。牌由另一只手托着。</summary>
        HandPose Slapping(Arm a, in HandPose rest)
        {
            float back = Ease((slap - HandsTuning.SlapHold) / (HandsTuning.SlapBack - HandsTuning.SlapHold)), go = Mathf.Clamp01(slap / (HandsTuning.SlapDown * .7f)) * (1 - back), lift = HandsTuning.SlapHigh * Mathf.Max(1 - Mathf.Clamp01((slap - HandsTuning.SlapDown * .45f) / (HandsTuning.SlapDown * .55f)), back); a.Out = Mathf.Max(a.Out, go); return HandPose.Lerp(rest, HandPoses.Slap(lift).For(a.Side), go);
        }
        /// <summary>伸手去指，从牌扇外侧绕出去，不扫到牌。</summary>
        static HandPose Reaching(in HandPose rest, in HandPose there, float up) { var p = HandPose.Lerp(rest, there, up); p.Pos += new Vector3(.055f, 0, .030f) * (4 * up * (1 - up)); return p; }

        /// <summary>自己镜头里指人的手：身体跟着镜头转了，所以按转过以后的方向伸，再往画面中间收，手指仍然对准那个人。别人看到的是 Now。</summary>
        HandPose OwnPoint(Arm a, in HandPose rest, float up)
        {
            var to = SeatMetrics.For(Setup.Rig.Root.InverseTransformPoint(Setup.Rig.Seat().TransformPoint(SeatMetrics.For(a.PointTo, a.Side))), a.Side); var there = HandPoses.Point(to); var shift = HandPoses.PointOwnShift(to); var turn = Quaternion.FromToRotation(to - there.Pos, to - there.Pos - shift);
            return Reaching(rest, new HandPose(there.Pos + shift, turn * there.Fwd, turn * there.Back, there.Pole, there.Curl), up).For(a.Side);
        }

        /// <summary>哪只手去指人：目标在左边用左手，其余用右手。换手时先放下一只，再抬另一只，牌扇一直有手托着。</summary>
        void RaiseToPoint(float dt)
        {
            int want = -1; var to = Vector3.zero; if (PointAt.HasValue) { to = Setup.Rig.Seat().InverseTransformPoint(PointAt.Value); want = to.x < HandsTuning.PointLeftFrom ? 0 : 1; }
            for (int i = 0; i < 2; i++)
            {
                var a = arms[i]; var t = SeatMetrics.For(to, a.Side); bool clear = arms[1 - i].Point <= 0 && Fan.Lean * (i == 0 ? -1 : 1) < .004f;   // 等另一只手回来、牌扇也不再靠着这只手
                bool go = want == i && (a.Point > 0 || clear) && Model[a.Side].Action == HandAction.None;
                if (go) a.PointTo = a.Point <= 0 ? t : Vector3.Lerp(t, a.PointTo, Mathf.Exp(-dt * 14)); a.Point = Mathf.MoveTowards(a.Point, go ? 1 : 0, dt / HandsTuning.PointSeconds);
            }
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
            var p = publicView ? a.Now : a.Own; var w = World(p.Pos, p.Rot); ArmIk.Solve(a.Rig, w.position, w.rotation, Setup.Rig.Root.rotation * p.Pole);
            float q = Model.Progress(a.Side); a.CigHold = Model.IsSmoking(a.Side) ? Ease((q - HandsTuning.CigFrom) / (HandsTuning.CigTo - HandsTuning.CigFrom)) : 0;
            for (int i = 0; i < a.Fingers.Length; i++)
            {
                float smoke = i == a.Index ? 5 : i == a.Middle ? 9 : 52, c = Mathf.Lerp(a.Now.Curl * (i == a.Index ? .85f : 1f), smoke, Model.IsSmoking(a.Side) ? Ease(q / HandsTuning.CigFrom) : 0);
                if (i == a.Thumb) c = Mathf.Lerp(HandsTuning.ThumbRest, Model.IsSmoking(a.Side) ? HandsTuning.ThumbSmoke : HandsTuning.ThumbPinch, Ease(a.Out / HandsTuning.GrabFrom));
                if (a.Point > 0) c = Mathf.Lerp(c, i == a.Index ? HandsTuning.PointIndex : i == a.Thumb ? HandsTuning.PointThumb : HandsTuning.PointCurl, Ease(a.Point));
                a.Rig.Fingers[i].localRotation = a.Fingers[i] * Quaternion.Euler(c, 0, 0);
                if (i == a.Index) a.Rig.Fingers[i].localScale = new Vector3(1, 1, Mathf.Lerp(1, HandsTuning.PointLong, Ease(a.Point)));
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
                bool pull = performer != null && (AutoPerform || performer.ToPlay != null); if (pull) DragTarget = World(SeatMetrics.For(HandsTuning.PullAt, Model.TouchSide), Quaternion.Euler(HandsTuning.PullTilt, 0, 0));   // 陪练抽出一张，举到桌子上方
                var slot = Fan.PoseOf(Model.Touch); if (Setup.Remote) { var to = Seen.Drag ? World(new Vector3(Seen.X, Seen.Y, Seen.Z), new Quaternion(Seen.Qx, Seen.Qy, Seen.Qz, Seen.Qw).normalized) : slot; float s = drag <= 0 || !Seen.Drag ? 1 : 1 - Mathf.Exp(-dt * 20); DragTarget = new Pose(Vector3.Lerp(DragTarget.position, to.position, s), Quaternion.Slerp(DragTarget.rotation, to.rotation, s)); pull = !Seen.Person; }
                drag = Mathf.MoveTowards(drag, 1, dt / (pull ? .24f : .12f)); float w = Ease(drag);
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
