using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.Party
{
    /// <summary>右手的小动作：敲一下桌子（过、不要）、把东西往前推（下注、出牌）。</summary>
    public enum PartyGesture { None, Tap, Push }

    /// <summary>坐在桌边的一位：左手拿着牌，或者搭在桌上；右手能敲桌子、往前推；别人的头会自己看来看去。</summary>
    public sealed class PartyBody
    {
        /// <summary>手里的扑克牌比桌上的小一点；相邻两张张开多少弧度；转轴在牌下面多远；往后仰多少度；自己的牌抬高多少，免得被底下的按钮挡住；小动作做多久。</summary>
        const float Scale = .84f, Fan = .20f, Radius = .20f, Tilt = 25f, Raise = .05f, Seconds = .95f;
        public readonly ICharacterRig Rig; public readonly bool Mine; readonly Transform fan; readonly List<Transform> cards = new List<Transform>(); readonly List<int> held = new List<int>(); readonly Quaternion head; readonly Quaternion[][] fingers = new Quaternion[2][]; readonly IGaze gaze; readonly CardSheet sheet; readonly float seed, tuck; float hold, wide, clock, act = 9; PartyGesture gesture;
        /// <summary>手里现在有几张，检查用。</summary>
        public IReadOnlyList<int> Held => held;

        internal PartyBody(ICharacterRig rig, bool mine, int seat, int seats, CardSheet cards = null)
        {
            sheet = cards; Rig = rig; Mine = mine; seed = seat * 13.7f; clock = seed; tuck = !mine && seats >= 6 ? HandsTuning.FanTuckIn : 0; head = rig.Head.localRotation; gaze = rig.Head.GetComponentInChildren<IGaze>(true); fan = Prim.Node("Hand", rig.Root); foreach (HandSide s in new[] { HandSide.Left, HandSide.Right }) { var f = rig.Arm(s).Fingers; var q = fingers[(int)s] = new Quaternion[f.Length]; for (int i = 0; i < f.Length; i++) q[i] = f[i].localRotation; } Step(0);
        }
        /// <summary>手里拿着这几张。Poker.Hidden 是扣着的。空的就是手里没牌。</summary>
        public bool Hold(IReadOnlyList<int> now)
        {
            bool same = now.Count == held.Count; for (int i = 0; same && i < now.Count; i++) same = now[i] == held[i]; if (same) return false; bool more = now.Count > held.Count; held.Clear(); held.AddRange(now);
            while (cards.Count < held.Count) { var c = PokerLook.Make(Poker.Hidden, fan, sheet); c.localScale = Vector3.one * Scale; cards.Add(c); } for (int i = 0; i < cards.Count; i++) { cards[i].gameObject.SetActive(i < held.Count); if (i < held.Count) PokerLook.Show(cards[i], held[i], sheet); } Lay(); return more;
        }
        void Lay()
        {
            float step = held.Count > 1 ? Mathf.Min(Fan, 1.15f / (held.Count - 1)) : 0; for (int i = 0; i < held.Count; i++)
            {   // 牌面朝着自己（-Z），牌顶朝上；后一张压在前一张上面，左上角的数字都露着
                float a = (i - (held.Count - 1) * .5f) * step; var up = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0); cards[i].localPosition = new Vector3(up.x * Radius, up.y * Radius - Radius, -i * .0022f); cards[i].localRotation = Quaternion.LookRotation(up, Vector3.back);
            }
        }
        internal void Act(PartyGesture g) { gesture = g; act = 0; }
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        Vector3 ToSeat(RigAnchor a) => Rig.Root.InverseTransformPoint(Rig.Anchor(a).position);
        Vector3 Grip => ToSeat(RigAnchor.Fan) + new Vector3(-HandsTuning.FanLeft, Mine ? Raise : 0, -tuck);
        BodyPoints Points(HandSide side) { Vector3 S(Vector3 v) => SeatMetrics.For(v, side); return new BodyPoints { Fan = S(Grip), Mouth = S(ToSeat(RigAnchor.Mouth)), Chin = S(ToSeat(RigAnchor.Chin)), Ashtray = SeatMetrics.Ashtray }; }

        internal void Step(float dt)
        {
            clock += dt; act += dt; hold = Mathf.MoveTowards(hold, held.Count > 0 ? 1 : 0, dt / .3f); wide = Mathf.MoveTowards(wide, Mathf.Clamp01((held.Count - 1) / 6f), dt * 2.5f); float h = Ease(hold), t = act / Seconds;
            fan.localPosition = Grip + Vector3.down * (.10f * (1 - h)); fan.localRotation = Quaternion.Euler(Tilt, 0, 0); fan.gameObject.SetActive(hold > 0);
            var flat = HandPoses.Slap(0); flat.Curl = 10; Put(HandSide.Left, HandPose.Lerp(flat, HandPoses.Rest(Points(HandSide.Left), 1, wide), h).For(HandSide.Left));
            var p = flat; if (gesture == PartyGesture.Push && t < 1) p = HandPose.Lerp(flat, HandPoses.Push(Points(HandSide.Right)), Ease(t / .3f) * (1 - Ease((t - .45f) / .55f))); else if (gesture == PartyGesture.Tap && t < 1) { p = HandPoses.Slap(HandsTuning.SlapHigh * Mathf.Abs(Mathf.Sin(Mathf.Clamp01(t / .8f) * Mathf.PI * 2)) * .7f); p.Curl = 10; } Put(HandSide.Right, p);
            if (Mine) return; var look = gaze != null ? gaze.Turn : Vector2.zero; const float k = HandsTuning.HeadSway; Rig.Head.localRotation = head * Quaternion.Euler(-look.y, look.x, 0) * Quaternion.Euler((Mathf.PerlinNoise(clock * .21f, seed) - .5f) * k, (Mathf.PerlinNoise(clock * .16f, seed + 40) - .5f) * 2 * k, (Mathf.PerlinNoise(clock * .13f, seed + 80) - .5f) * k * .6f);
        }
        void Put(HandSide side, HandPose p)
        {
            var root = Rig.Root; ArmIk.Solve(Rig.Arm(side), root.TransformPoint(p.Pos), root.rotation * p.Rot, root.rotation * p.Pole); var f = Rig.Arm(side).Fingers; for (int i = 0; i < f.Length; i++) f[i].localRotation = fingers[(int)side][i] * Quaternion.Euler(i == 4 ? HandsTuning.ThumbRest : p.Curl, 0, 0);
        }
    }
}
