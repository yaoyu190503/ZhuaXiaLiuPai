using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 右键揍人：对着一位玩家按右键，自己的右手伸过去打一拳。他头一歪，脸上青一块，3 秒后消失。
    /// 只是好玩，不碰牌、不影响输赢。谁揍了谁走的是双手那一套，联机时跟着抽烟藏牌一起发，这里只管选人、淤青、声音和火星。
    /// 截图和测试不等真实时间，直接调用 Read、Advance、Refresh。
    /// </summary>
    [DefaultExecutionOrder(270)]
    public sealed class PunchDirector : MonoBehaviour
    {
        // ---- 可调 ----
        /// <summary>手还没空时，这一下右键记多久，秒。</summary>
        const float WantSeconds = .6f;

        public bool InputBlocked;
        /// <summary>打中过几拳，检查用。</summary>
        public int Hits { get; private set; }

        readonly Dictionary<int, HandsController> hands = new Dictionary<int, HandsController>(); readonly Dictionary<int, IBruise> faces = new Dictionary<int, IBruise>(); readonly Dictionary<int, (double start, int side)> aims = new Dictionary<int, (double, int)>(); readonly Dictionary<int, string> names = new Dictionary<int, string>();
        int me, want = -1; float wantFor; Camera cam; IKnock knock; SheriffDirector sheriff; PunchBurst burst;

        public static PunchDirector Create(Transform parent, TableSession s, IEnumerable<IHandsDriver> drivers, ISeatCamera cam, SheriffDirector sheriff)
        {
            if (sheriff == null || cam == null) return null; var g = new GameObject("Punches"); g.transform.SetParent(parent, false); var d = g.AddComponent<PunchDirector>(); d.Init(s, drivers.OfType<HandsController>(), cam, sheriff); return d;
        }

        void Init(TableSession s, IEnumerable<HandsController> all, ISeatCamera c, SheriffDirector law)
        {
            me = s.LocalSeat; cam = c.Camera; knock = c as IKnock; sheriff = law; foreach (var p in s.Players) names[p.Seat] = p.Name;
            foreach (var h in all) { int from = h.Setup.Seat; hands[from] = h; faces[from] = h.Setup.Rig.Head.GetComponentInChildren<IBruise>(true); h.FaceOf = to => Spot(from, to); h.Model.Landed += to => Land(from, to); }
            burst = new PunchBurst(transform);
        }

        // ---- 打哪里 ----
        /// <summary>从 from 打 to，打在 to 的哪边脸：对着谁的右手，就挨在近的那边；那边已经青了就换一边。一拳打出去以后不再变。</summary>
        int SideOf(int from, int to)
        {
            double start = hands[from].Model.Paw.Start; if (aims.TryGetValue(from, out var a) && a.start == start) return a.side;
            var his = hands[to].Setup.Rig.Seat(); int side = his.InverseTransformPoint(hands[from].Setup.Rig.Seat().TransformPoint(SeatMetrics.Shoulder)).x < 0 ? -1 : 1; var f = faces[to]; if (f != null && f.Left(side) > 0 && f.Left(-side) <= 0) side = -side;
            aims[from] = (start, side); return side;
        }
        Vector3 Spot(int from, int to)
        {
            if (!hands.TryGetValue(to, out var h)) return hands[from].Setup.Rig.Seat().TransformPoint(new Vector3(0, 1.1f, 1.6f)); int side = SideOf(from, to); if (to == me) { var e = cam.transform; return e.position + e.forward * .46f + e.right * (.15f * side) - e.up * .03f; }   // 在自己的画面里拳头停在眼前，不然整个屏幕都是毛
            var f = faces[to]; return f != null ? f.Spot(side) : h.Setup.Rig.Head.TransformPoint(new Vector3(.05f * side, 0, .10f));
        }

        void Land(int from, int to)
        {
            if (!hands.TryGetValue(to, out var h) || to == from) return; int side = SideOf(from, to); Hits++; faces[to]?.Hit(side); h.Knock(side); if (to == me) { knock?.Knock(new Vector2(-side * HandsTuning.KnockEye.x, HandsTuning.KnockEye.y)); h.Model.Tell(Lang.F("{0} 揍了你一拳", names[from])); }
            h.Performer?.HitBy(from); burst.Hit(Spot(from, to), hands[from].Setup.Rig.Seat().TransformPoint(SeatMetrics.Shoulder), to == me || from == me, to == me); Refresh(0);
        }

        // ---- 每帧 ----
        void Update() { Read(Mouse.current); Advance(Mathf.Min(Time.deltaTime, .1f)); }
        void LateUpdate() => Refresh(Time.deltaTime);

        public void Read(Mouse m)
        {
            if (InputBlocked) { want = -1; return; } if (m == null || !m.rightButton.wasPressedThisFrame || !hands.TryGetValue(me, out var mine) || mine.Model.Frozen) return;
            int who = At(m.position.ReadValue()); if (who < 0) { mine.Model.Tell(Lang.T("把鼠标移到一位玩家身上，再按右键")); return; } want = who; wantFor = WantSeconds;
        }
        /// <summary>鼠标指着哪位玩家，没有是 -1。</summary>
        public int At(Vector2 screen)
        {
            Vector2 v = cam.ScreenToViewportPoint(screen); int best = -1; float near = 1; foreach (int s in hands.Keys) if (s != me && sheriff.View.OnScreen(s, out var mid, out var size)) { float d = new Vector2((v.x - mid.x) / size.x, (v.y - mid.y) / size.y).magnitude; if (d < near) { near = d; best = s; } } return best;
        }

        public void Advance(float dt)
        {
            foreach (var h in hands) if (h.Value.Performer != null && h.Value.Performer.Foes == null) { int self = h.Key; h.Value.Performer.Foes = hands.Keys.Where(s => s != self).ToArray(); }
            if (want >= 0) { var m = hands[me].Model; if ((!m.IsReturning || m.CanRush) && (m.Punch(want, m.Now) || !m.IsBusy)) want = -1; else if ((wantFor -= dt) <= 0) want = -1; }
            foreach (var f in faces.Values) f?.Advance(dt); burst.Advance(dt);
        }
        /// <summary>火星朝着镜头。淤青要跟着头走，所以放在大家都动完以后再推一次位置。</summary>
        public void Refresh(float dt)
        {
            foreach (var f in faces.Values) f?.Advance(0); burst.Face(cam.transform.position);
        }
    }
}
