using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>
    /// 一位玩家的双手：把 HandsModel 的状态变成手臂、手指、牌和烟的样子。左手一直拿着牌扇，会动的是右手。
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
            public HandPose Now, Own, Rest, PlayFrom, ResetFrom; public Vector3 OwnShift; public HandPose? OwnPoint; public float Heat; public bool Long; public float Out, Reset, Lungs, CigHold, Point, Rubber, Big = 1; public Vector3 PointTo, Aim, OwnAim; public bool Playing;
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
        /// <summary>正在把警徽交给别人：这一步过了多久；自己胸口和对方胸口在哪里（世界坐标）。null 是没在交。由 SheriffDirector 每帧给。</summary>
        public (float Clock, Vector3 From, Vector3 To)? Handing;
        /// <summary>指尖捏着东西的地方（世界坐标），这一帧画面里手在哪里就是哪里。</summary>
        public Vector3 Fingertips => right.Rig.Palm.TransformPoint(HandsTuning.BadgeGrip);
        float slap = 99;
        /// <summary>抢铃：右手往桌上拍一下。</summary>
        public void Slap() => slap = 0;
        /// <summary>其他座位的陪练，本人和联机的真人是 null。</summary>
        public HandsPerformer Performer => performer;
        /// <summary>联机时，这双手的钟由谁说了算。null 就是跟着画面走。</summary>
        public System.Func<float, double> Clock;
        /// <summary>联机时别处的人发来的样子：头朝哪边、牌拖到哪里。</summary>
        public SeatPose Seen;
        /// <summary>陪练盯着谁看，头会转过去。null 是随便看。</summary>
        public void StareAt(Transform who) { if (gaze != null && !Setup.IsLocal) gaze.Focus = who; }
        /// <summary>他现在看着哪个方向，联机时发给别人。</summary>
        public Vector2? LooksAt => gaze != null ? gaze.Toward : (Vector2?)null;

        /// <summary>这一拳往哪打：给座位号，返回他脸上那一点（世界坐标）。由 PunchDirector 接上。</summary>
        public System.Func<int, Vector3> FaceOf;
        /// <summary>挨了一拳，头往一边歪，再晃回来。side 是挨打的那边脸，-1 是自己的左脸。本人的镜头由 PunchDirector 去晃。</summary>
        public void Knock(int side) { knockSide = side; knocked = 0; }
        int knockSide; float knocked = 9;
        Arm left, right; HandsPerformer performer; HandsInput input; HandsHud hud; HandsDevPanel dev;
        int generation; bool lit; float drag, width = 1, full = 1, rescue; Pose card, flightFrom, fellAt; CardItem flight, fell; Quaternion headBase; IGaze gaze; float free = 1; Pose ownPlace = Pose.identity; bool blocked, publicView;

        public static IHandsDriver Create(HandsSetup s)
        {
            var c = new GameObject("Hands").AddComponent<HandsController>(); c.transform.SetParent(s.Rig.Root, false); c.Init(s); return c;
        }

        void Init(HandsSetup s)
        {
            Setup = s; Model = new HandsModel(s.Cards); generation = Model.Generation; headBase = s.Rig.Head.localRotation; gaze = s.Rig.Head.GetComponentInChildren<IGaze>(true); All.RemoveAll(x => x == null); All.Add(this);
            left = MakeArm(HandSide.Left); right = MakeArm(HandSide.Right);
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
        public SeatPose Show(Vector2? look)
        {
            var p = new SeatPose { Eyes = look.HasValue, Yaw = look.GetValueOrDefault().x, Pitch = look.GetValueOrDefault().y, Drag = Model.Dragging }; if (!p.Drag) return p; var root = Setup.Rig.Root; var at = root.InverseTransformPoint(DragTarget.position); var q = Quaternion.Inverse(root.rotation) * DragTarget.rotation; p.X = at.x; p.Y = at.y; p.Z = at.z; p.Qx = q.x; p.Qy = q.y; p.Qz = q.z; p.Qw = q.w; return p;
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

        /// <summary>身上的点，座位坐标系，换到 side 那只手自己看出去的左右。</summary>
        BodyPoints Points(HandSide side)
        {
            var rig = Setup.Rig; Vector3 S(Vector3 v) => SeatMetrics.For(v, side); return new BodyPoints { Fan = S(ToSeat(rig.Anchor(RigAnchor.Fan)) + new Vector3(-HandsTuning.FanLeft, 0, -Fan.TuckIn)), Mouth = S(ToSeat(rig.Anchor(RigAnchor.Mouth))), Chin = S(ToSeat(rig.Anchor(RigAnchor.Chin))), Ashtray = SeatMetrics.Ashtray };
        }
        /// <summary>这么多张牌的牌扇有多宽，0–1。</summary>
        static float Wide(int cards) => Mathf.Clamp01((cards - 1) / 6f);
        /// <summary>手走了几成。</summary>
        float Way => HandPoses.Way(Model.Progress);
        /// <summary>手到位以后又过了多久，没到位是负的。</summary>
        float Over => Model.HeldSeconds - HandTiming.DropAt;

        void Animate(float dt)
        {
            if (generation != Model.Generation) { generation = Model.Generation; flight = fell = null; drag = 0; lit = false; right.ResetFrom = right.Now; right.Reset = 1; right.Lungs = 0; }
            if (performer != null || Setup.Remote) SwayHead(dt);
            RaiseToPoint(dt); var held = Model.Paw.Card; var away = held != null && Way > HandsTuning.GrabTo ? held : Model.Falling ?? (Model.Dragging ? Model.Touch : null); width = Mathf.MoveTowards(width, Wide(Model.Hand.Count - (away != null ? 1 : 0)), dt * 2.5f); full = Mathf.MoveTowards(full, Wide(Model.Hand.Count), dt * 2.5f);   // 右手按没抽走时的牌扇算，这样夹不夹牌路线都一样
            Fan.Out = away; Fan.Arrange(dt); MoveDraggedCard(dt); slap += dt;
            left.Own = left.Now = HandPoses.Rest(Points(HandSide.Left), 1, width).For(HandSide.Left); Apply(left);
            var a = right; var p = PoseOf(a, dt); if (slap < HandsTuning.SlapBack) p = Slapping(a, p); if (a.Reset > 0) { a.Reset = Mathf.Max(0, a.Reset - dt / .15f); p = HandPose.Lerp(p, a.ResetFrom, Ease(a.Reset)); }
            a.Own = a.OwnPoint.HasValue && a.Reset <= 0 ? a.OwnPoint.Value : p; a.Own.Pos += a.OwnShift; a.Now = p; Apply(a);
            CarryCard(); DropCard(dt); MoveCigarette(dt); Cigarette.Tick(dt);
        }

        /// <summary>
        /// 临时换成别人眼里的样子（身体正对桌子、牌面盖住、选中不抬高、烟正好在嘴边），画完再换回来。
        /// 联机时要发给别人的也是这个样子：座位坐标系里的 Now，不是本人画面里的 Own。
        /// </summary>
        public void ShowPublic(bool on)
        {
            Fan.ShowPublic(on); publicView = on; var root = Setup.Rig.Root;
            if (on) { ownPlace = new Pose(root.localPosition, root.localRotation); root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); } else root.SetLocalPositionAndRotation(ownPlace.position, ownPlace.rotation);
            var a = right; if (Model.Falling != null) Fan.Attach(Model.Falling, Falling(on), 1); if (a.OwnShift == Vector3.zero && !a.OwnPoint.HasValue) { PlaceCigarette(); return; }
            var palm = a.Rig.Palm; Vector3 from = palm.position; var turn = palm.rotation; Apply(a); PlaceCigarette();
            var held = Model.Paw.Card; if (held == null) return; var c = Fan.PoseOf(held); turn = palm.rotation * Quaternion.Inverse(turn); Fan.Attach(held, new Pose(palm.position + turn * (c.position - from), turn * c.rotation), 1);   // 手里的牌跟着手走
        }

        /// <summary>其他座位的头轻轻转动，看谁就朝谁转。手正在脸旁边时少转。本人的头由镜头管。</summary>
        void SwayHead(float dt)
        {
            knocked += dt; float hit = knocked > 1.2f ? 0 : Mathf.Clamp01(knocked / .05f) * Mathf.Exp(-knocked * 5) * Mathf.Cos(knocked * 12); var tilt = HandsTuning.KnockHead * hit;
            float t = (float)Model.Now, k = HandsTuning.HeadSway, s = Setup.Seat * 13.7f;
            var look = gaze != null ? gaze.Turn : Vector2.zero; bool busy = Model.Paw.Action != HandAction.None; free = Mathf.MoveTowards(free, busy ? .3f : 1, dt * 1.6f);
            if (gaze != null) gaze.Told = Setup.Remote && Seen.Eyes ? new Vector2(Seen.Yaw, Seen.Pitch) : (Vector2?)null; if (Setup.Remote && Seen.Person) k *= .35f;   // 他看着哪边由他自己的电脑说了算
            Setup.Rig.Head.localRotation = headBase * Quaternion.Euler(-look.y * free, look.x * free, 0) * Quaternion.Euler((Mathf.PerlinNoise(t * .21f, s) - .5f) * k, (Mathf.PerlinNoise(t * .16f, s + 40) - .5f) * 2 * k, (Mathf.PerlinNoise(t * .13f, s + 80) - .5f) * k * .6f) * Quaternion.Euler(-tilt.y, -knockSide * tilt.x, knockSide * tilt.z);
        }

        /// <summary>右手此刻的姿势，座位坐标系。</summary>
        HandPose PoseOf(Arm a, float dt)
        {
            var h = Model.Paw; var b = Points(HandSide.Right); a.OwnShift = Vector3.zero; a.OwnPoint = null; var rest = HandPoses.Rest(b, 0, full);
            if (h.Action != HandAction.Smoke) a.Lungs = 0;
            if (h.Action != HandAction.None)
            {
                float way = Way; a.Out = way; var p = HandPoses.Evaluate(h.Action, way, b, rest, a.Grip); if (Over > 0) Linger(h.Action, Over, way, ref p); if (Setup.IsLocal) a.OwnShift = OwnShift(h.Action, way); return p;
            }
            if (Model.Dragging || (Model.Flight != null && !Model.FlightPlay))
            {
                float w = Ease((float)(Model.Now - Model.DragStart) / .10f); if (Model.Flight != null) w *= 1 - Ease(((float)(Model.Now - Model.FlightStart) - .235f) / .15f); a.Out = w;
                var q = Quaternion.Inverse(Setup.Rig.Root.rotation); return HandPose.Lerp(rest, HandPoses.Holding(Setup.Rig.Root.InverseTransformPoint(card.position), q * card.rotation), w);
            }
            bool sent = h.Playing || h.Punching; if (sent && !a.Playing) a.PlayFrom = a.Now; a.Playing = sent; a.Rubber = 0; a.Big = HandsTuning.PunchBig; if (h.Punching) return Punching(a, rest, (float)(Model.Now - h.Start));
            if (Handing.HasValue && !h.Playing) return GivingBadge(a, rest, Handing.Value.Clock, Handing.Value.From, Handing.Value.To);
            if (h.Playing)
            {
                float t = (float)(Model.Now - h.Start), back = Ease((t - .40f) / .58f); a.Out = 1 - back;
                return HandPose.Lerp(HandPose.Lerp(a.PlayFrom, HandPoses.Push(b), Ease(t / .28f)), rest, back);
            }
            a.Out = 0; if (a.Point <= 0) return rest;
            float up = Ease(a.Point); a.Out = up; if (Setup.IsLocal) a.OwnPoint = OwnPoint(a, rest, up); return HandPoses.Reaching(rest, HandPoses.Point(a.PointTo), a.PointTo, up);
        }
        /// <summary>揍人：收拳，打出去，停一下，收回来。别人看到的按座位算，自己看到的按转过去的身体算，两边都正好打在他脸上。</summary>
        HandPose Punching(Arm a, in HandPose rest, float t)
        {
            var to = FaceOf != null ? FaceOf(Model.Paw.Target) : Setup.Rig.Seat().TransformPoint(new Vector3(0, 1.1f, 1.6f)); float wind = Ease(t / HandsTuning.PunchWind), go = Mathf.Clamp01((t - HandsTuning.PunchWind) / (HandTiming.PunchHit - HandsTuning.PunchWind)), back = Ease((t - HandsTuning.PunchHold) / (HandsTuning.PunchBack - HandsTuning.PunchHold)), home = Ease((t - HandsTuning.PunchBack + .06f) / (HandTiming.PunchSeconds - HandsTuning.PunchBack));
            float out1 = go * go * (1 - back); a.Out = wind * (1 - home); a.Rubber = Mathf.Clamp01(go * 4) * (1 - Ease((back - .8f) / .2f)); var from = a.PlayFrom;
            HandPose Way(Vector3 p) { var q = HandPose.Lerp(HandPose.Lerp(from, HandPoses.Punch(p, out1), wind), a.Rest, home); q.Pos += HandsTuning.PunchArc * (4 * (wind * (1 - wind) + home * (1 - home))); return q; }
            a.Rest = rest; var seat = Setup.Rig.Seat().InverseTransformPoint(to); a.Aim = HandPoses.PunchAim(seat); if (Setup.IsLocal) { var own = Setup.Rig.Root.InverseTransformPoint(to); a.OwnAim = HandPoses.PunchAim(own); a.OwnPoint = Way(own); } return Way(seat);
        }

        /// <summary>交接警徽：手先摸到自己胸口，把警徽拿起来，伸到对方胸前，按一下别好，再收回来。</summary>
        HandPose GivingBadge(Arm a, in HandPose rest, float t, Vector3 mine, Vector3 his)
        {
            float take = Ease(t / HandsTuning.BadgeTake), go = Mathf.Clamp01((t - HandsTuning.BadgeLift) / (HandsTuning.BadgeReach - HandsTuning.BadgeLift)), up = Ease(go / .45f), out1 = Ease((go - .20f) / .80f), press = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - HandsTuning.BadgeReach) / (HandsTuning.BadgePin - HandsTuning.BadgeReach))), back = Ease((t - HandsTuning.BadgePin) / (HandsTuning.BadgeHome - HandsTuning.BadgePin) / .75f), home = Ease((t - HandsTuning.BadgeHome + .22f) / .22f);
            out1 *= 1 - back; a.Out = take * (1 - home); a.Big = HandsTuning.BadgeBig; a.Rubber = Mathf.Clamp01(out1 * 5); a.Rest = rest;
            HandPose Way(Vector3 from, Vector3 to) { var chest = HandPoses.OnChest(from); chest.Pos += new Vector3(.01f, .015f, .05f) * Ease((t - HandsTuning.BadgeTake) / (HandsTuning.BadgeLift - HandsTuning.BadgeTake)) * (1 - up); var give = HandPoses.Give(to, out1); give.Pos += give.Fwd * (HandsTuning.BadgePress * press); var p = HandPose.Lerp(HandPose.Lerp(HandPose.Lerp(a.Rest, chest, take), give, up), a.Rest, home); p.Pos += HandsTuning.PunchArc * (4 * (.8f * take * (1 - take) + home * (1 - home))); return p; }
            var seat = Setup.Rig.Seat(); var root = Setup.Rig.Root; Vector3 near = root.InverseTransformPoint(mine), far = seat.InverseTransformPoint(his); a.Aim = HandPoses.PunchAim(far); if (Setup.IsLocal) { var own = root.InverseTransformPoint(his); a.OwnAim = HandPoses.PunchAim(own); a.OwnPoint = Way(near, own); } return Way(near, far);
        }

        /// <summary>只在自己的镜头里，把手往外下方挪这么多，不挡手牌。</summary>
        static Vector3 OwnShift(HandAction action, float way) => action == HandAction.Smoke ? HandsTuning.OwnSmokeShift * Ease((way - .55f) / .45f) : HandsTuning.OwnChinShift * Ease((way - .15f) / .5f);
        /// <summary>拍桌：先抬一点，再拍下去，停一下，收回来。牌由左手拿着。</summary>
        HandPose Slapping(Arm a, in HandPose rest)
        {
            float back = Ease((slap - HandsTuning.SlapHold) / (HandsTuning.SlapBack - HandsTuning.SlapHold)), go = Mathf.Clamp01(slap / (HandsTuning.SlapDown * .7f)) * (1 - back), lift = HandsTuning.SlapHigh * Mathf.Max(1 - Mathf.Clamp01((slap - HandsTuning.SlapDown * .45f) / (HandsTuning.SlapDown * .55f)), back); a.Out = Mathf.Max(a.Out, go); return HandPose.Lerp(rest, HandPoses.Slap(lift), go);
        }
        /// <summary>自己镜头里指人的手：身体跟着镜头转了，所以按转过以后的方向伸，再往画面中间收，手指仍然对准那个人。别人看到的是 Now。</summary>
        HandPose OwnPoint(Arm a, in HandPose rest, float up)
        {
            var to = Setup.Rig.Root.InverseTransformPoint(Setup.Rig.Seat().TransformPoint(a.PointTo)); var there = HandPoses.Point(to); var shift = HandPoses.PointOwnShift(to); var turn = Quaternion.FromToRotation(to - there.Pos, to - there.Pos - shift);
            return HandPoses.Reaching(rest, new HandPose(there.Pos + shift, turn * there.Fwd, turn * there.Back, there.Pole, there.Curl), to, up);
        }

        /// <summary>抬起右手去指人，或者放下。</summary>
        void RaiseToPoint(float dt)
        {
            var a = right; bool go = PointAt.HasValue && Model.Paw.Action == HandAction.None; if (go) { var t = Setup.Rig.Seat().InverseTransformPoint(PointAt.Value); a.PointTo = a.Point <= 0 ? t : Vector3.Lerp(t, a.PointTo, Mathf.Exp(-dt * 14)); }
            a.Point = Mathf.MoveTowards(a.Point, go ? 1 : 0, dt / HandsTuning.PointSeconds);
        }

        /// <summary>到位以后保持活着：摸下巴轻轻蹭，抽烟一口一口来。空手和藏牌一样。</summary>
        static void Linger(HandAction action, float over, float way, ref HandPose p)
        {
            float w = Ease(over / .5f) * way;
            if (action == HandAction.TouchChin) { p.Pos += new Vector3(.004f, .008f, 0) * (Mathf.Sin(over * 4.2f) * w); p.Curl += 3 * Mathf.Sin(over * 4.2f - .6f) * w; } else p = HandPoses.Away(p, AwayAt(over) * way);
        }
        static float AwayAt(float over) { float t = over % HandsTuning.SmokeLoop; return Ease((t - HandsTuning.Inhale) / .5f) * (1 - Ease((t - HandsTuning.SmokeLoop + .75f) / .75f)); }

        void Apply(Arm a)
        {
            var p = publicView ? a.Now : a.Own; var w = World(p.Pos, p.Rot); var body = Setup.Rig.Root.rotation; bool hitting = a.Rubber > 0; if (hitting) ArmIk.Rubber(a.Rig, w.position, w.rotation, body * p.Pole, body * (publicView || !Setup.IsLocal ? a.Aim : a.OwnAim), a.Rubber, Mathf.Lerp(1, a.Big, a.Rubber)); else { if (a.Long) ArmIk.Relax(a.Rig); ArmIk.Solve(a.Rig, w.position, w.rotation, body * p.Pole); } a.Long = hitting; float fist = a == right && Model.Paw.Punching ? Ease(a.Out * 2 - .8f) : 0;
            bool smoking = a == right && Model.IsSmoking; float way = Way; a.CigHold = smoking ? Ease((way - HandsTuning.CigFrom) / (HandsTuning.CigTo - HandsTuning.CigFrom)) : 0;
            for (int i = 0; i < a.Fingers.Length; i++)
            {
                float smoke = i == a.Index ? 5 : i == a.Middle ? 9 : 52, c = Mathf.Lerp(a.Now.Curl * (i == a.Index ? .85f : 1f), smoke, smoking ? Ease(way / HandsTuning.CigFrom) : 0);
                if (i == a.Thumb) c = Mathf.Lerp(HandsTuning.ThumbRest, smoking ? HandsTuning.ThumbSmoke : HandsTuning.ThumbPinch, Ease(a.Out / HandsTuning.GrabFrom));
                if (a.Point > 0) c = Mathf.Lerp(c, i == a.Index ? HandsTuning.PointIndex : i == a.Thumb ? HandsTuning.PointThumb : HandsTuning.PointCurl, Ease(a.Point));
                if (fist > 0) c = Mathf.Lerp(c, i == a.Thumb ? HandsTuning.FistThumb : HandsTuning.FistCurl, fist);
                a.Rig.Fingers[i].localRotation = a.Fingers[i] * Quaternion.Euler(c, 0, 0);
                if (i == a.Index) a.Rig.Fingers[i].localScale = new Vector3(1, 1, Mathf.Lerp(1, HandsTuning.PointLong, Ease(a.Point)));
            }
        }

        /// <summary>夹着牌：从牌扇里抽出来，跟着手走。</summary>
        void CarryCard()
        {
            var c = Model.Paw.Card; if (c == null) return; float way = Way; var root = Setup.Rig.Root; var t = right.Rig.Palm; var p = HandPoses.HeldCard(root.InverseTransformPoint(t.position), Quaternion.Inverse(root.rotation) * t.rotation, Model.Paw.Action, way);
            Fan.Attach(c, World(p.position, p.rotation), Ease((way - HandsTuning.GrabFrom) / (HandsTuning.GrabTo - HandsTuning.GrabFrom)));
        }

        /// <summary>脱手的牌掉到哪里了。脱手那一刻手正好停在嘴边或下巴，所以位置算得出来，不用另外记。</summary>
        Pose Falling(bool seenByOthers)
        {
            var act = Model.FallFrom; var b = Points(HandSide.Right); var p = HandPoses.Evaluate(act, 1, b, HandPoses.Rest(b, 0, full), right.Grip); if (Setup.IsLocal && !seenByOthers) p.Pos += OwnShift(act, 1);
            var at = HandPoses.Dropped(HandPoses.HeldCard(p.Pos, p.Rot, act, 1), Mathf.Clamp01((float)(Model.Now - Model.FallStart) / HandTiming.DropSeconds)); return World(at.position, at.rotation);
        }
        /// <summary>牌往下掉。掉到一半被哨声叫停，就飞回牌扇里。</summary>
        void DropCard(float dt)
        {
            if (Model.Falling != null) { fell = Model.Falling; rescue = 1; fellAt = Falling(publicView); Fan.Attach(fell, fellAt, 1); return; }
            if (fell == null) return; rescue -= dt / .22f; bool back = false; foreach (var c in Model.Hand) back |= c == fell; if (rescue <= 0 || !back) { fell = null; return; } Fan.Attach(fell, fellAt, Ease(rescue));
        }

        void MoveDraggedCard(float dt)
        {
            if (Model.Dragging)
            {
                bool pull = performer != null && (AutoPerform || performer.ToPlay != null); if (pull) DragTarget = World(HandsTuning.PullAt, Quaternion.Euler(HandsTuning.PullTilt, 0, 0));   // 陪练抽出一张，举到桌子上方
                var slot = Fan.PoseOf(Model.Touch); if (Setup.Remote) { var to = Seen.Drag ? World(new Vector3(Seen.X, Seen.Y, Seen.Z), new Quaternion(Seen.Qx, Seen.Qy, Seen.Qz, Seen.Qw).normalized) : slot; float s = drag <= 0 || !Seen.Drag ? 1 : 1 - Mathf.Exp(-dt * 20); DragTarget = new Pose(Vector3.Lerp(DragTarget.position, to.position, s), Quaternion.Slerp(DragTarget.rotation, to.rotation, s)); pull = !Seen.Person; }
                drag = Mathf.MoveTowards(drag, 1, dt / (pull ? .24f : .12f)); float w = Ease(drag);
                card = Reach(new Pose(Vector3.Lerp(slot.position, DragTarget.position, w), Quaternion.Slerp(slot.rotation, DragTarget.rotation, w))); Fan.Attach(Model.Touch, card, 1); return;
            }
            drag = 0;
            if (Model.Flight != null && Model.Flight != flight) flightFrom = card;
            flight = Model.Flight;
            if (flight != null && !Model.FlightPlay) { var slot = Fan.PoseOf(flight); float t = Ease((float)(Model.Now - Model.FlightStart) / .235f); card = new Pose(Vector3.Lerp(flightFrom.position, slot.position, t), Quaternion.Slerp(flightFrom.rotation, slot.rotation, t)); Fan.Attach(flight, card, 1); }
        }

        /// <summary>牌拖得太远时停在手够得着的地方，手不会和牌分开。</summary>
        Pose Reach(Pose c)
        {
            var h = HandPoses.Holding(c.position, c.rotation); var hand = h.Pos - h.Rot * right.Rig.Palm.localPosition; var root = right.Rig.Shoulder.position; var d = hand - root; if (d.magnitude <= HandsTuning.MaxReach) return c;
            c.position += root + d.normalized * HandsTuning.MaxReach - hand; return c;
        }

        void MoveCigarette(float dt)
        {
            var a = right; bool stopped = Model.Paw.Stop.HasValue; float over = Over, heat = 0;
            if (Model.IsSmoking && over > 0)
            {
                lit = true; float t = over % HandsTuning.SmokeLoop; bool inhaling = t < HandsTuning.Inhale && !stopped; heat = inhaling ? Ease(t / .25f) * (1 - Ease((t - HandsTuning.Inhale + .15f) / .15f) * .5f) : 0; if (inhaling) a.Lungs += dt;
                if (a.Lungs > .25f && (stopped || (t > HandsTuning.Inhale + .40f))) { a.Lungs = 0; var m = Setup.Rig.Anchor(RigAnchor.Mouth); Cigarette.Exhale(m.position + Setup.Rig.Root.forward * .012f, Setup.Rig.Head.rotation * Quaternion.Inverse(headBase) * new Vector3(0, .06f, 1).normalized); }
            }
            a.Heat = heat; PlaceCigarette();
        }

        void PlaceCigarette()
        {
            var a = right; var palm = a.Rig.Palm; Cigarette.Set(Cigarette.Resting(Setup.Rig), new Pose(palm.position + palm.rotation * a.Grip.Point, palm.rotation * Quaternion.LookRotation(a.Grip.Dir, Vector3.back)), a.CigHold, lit, a.Heat);
        }
    }
}
