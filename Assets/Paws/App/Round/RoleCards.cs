using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 开局的身份牌：从桌子中央浮起来，背面朝着本人排成一排。谁抽走一张，那张就飞到谁面前；都抽完了一起翻开。
    /// 每个人的画面都朝着自己排，抽哪张、抽到什么由 RoundGame 说了算。
    /// </summary>
    public sealed class RoleCards
    {
        // ---- 可调：都是座位坐标，米 ----
        /// <summary>一排牌的位置、相邻两张隔多远；抽到以后放在自己面前哪里、别人面前哪里、别人的放大几倍（离得远，不放大看不清）。</summary>
        static readonly Vector3 Row = new Vector3(0, 1.105f, .70f), Mine = new Vector3(0, 1.015f, .52f), Theirs = new Vector3(0, 1.00f, .50f);
        const float Gap = .114f, MineScale = 1.12f, TheirScale = 1.9f, HoverLift = .016f, HoverScale = 1.07f;
        /// <summary>跟得多紧；翻面多久；一张接一张出场隔多久；收走多久。</summary>
        const float Follow = 9f, FlipSeconds = .42f, Stagger = .07f; public const float LeaveSeconds = .45f;

        sealed class Card { public Transform T; public float Flip, Hover, Size; public Vector3 Pos; }
        readonly RoundGame game; readonly ITableView table; readonly int me; readonly Transform eye, root; readonly List<Card> cards = new List<Card>(); float clock; bool faced;
        /// <summary>鼠标指着第几张，-1 是没有。</summary>
        public int Hover = -1;
        public bool Gone { get; private set; }

        public RoleCards(RoundGame g, ITableView t, int seat, Transform viewer)
        {
            game = g; table = t; me = seat; eye = viewer; root = Prim.Node("RoleCards", t.Root);
            for (int i = 0; i < g.RoleCount; i++) cards.Add(new Card { T = CardLook.MakeRole(!g.Follows && g.IsSheriffCard(i), root), Pos = t.Root.TransformPoint(SeatMetrics.DrawPile) + Vector3.up * .01f, Size = .2f }); Refresh(0);
        }

        /// <summary>第 slot 张排在哪里。眼睛的位置取座位的标准位置，鼠标转头时牌不跟着晃。</summary>
        Vector3 Home(int slot) => table.SeatRoot(me).TransformPoint(Row + Vector3.right * ((slot - (cards.Count - 1) / 2f) * Gap));

        public void Refresh(float dt)
        {
            if (Gone) return; clock += dt; float k = 1 - Mathf.Exp(-dt * Follow); bool open = game.Phase != RoundPhase.Roles, leave = game.Phase != RoundPhase.Roles && game.Phase != RoundPhase.Reveal;
            if (open && !faced) { faced = true; if (game.Follows) for (int i = 0; i < cards.Count; i++) CardLook.TurnRole(cards[i].T, game.IsSheriffCard(i)); }   // 联机时，翻开这一刻房主才说哪张是警长
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i]; int who = game.TakenBy(i); if (who < 0 && clock < i * Stagger) continue; c.Hover = Mathf.MoveTowards(c.Hover, who < 0 && Hover == i ? 1 : 0, dt / .10f);
                Vector3 to = leave ? table.Root.TransformPoint(SeatMetrics.DrawPile) : who < 0 ? Home(i) + Vector3.up * (HoverLift * c.Hover) : table.SeatRoot(who).TransformPoint(who == me ? Mine : Theirs); float size = leave ? 0 : who < 0 ? Mathf.Lerp(1, HoverScale, c.Hover) : who == me ? MineScale : TheirScale;
                c.Pos = Vector3.Lerp(c.Pos, to, k); c.Size = Mathf.Lerp(c.Size, size, leave ? k * 1.4f : k); c.Flip = Mathf.MoveTowards(c.Flip, open ? 1 : 0, dt / FlipSeconds);
                float turn = c.Flip * c.Flip * (3 - 2 * c.Flip); var look = Quaternion.LookRotation(c.Pos - eye.position); c.T.SetPositionAndRotation(c.Pos + Vector3.up * (.03f * Mathf.Sin(turn * Mathf.PI)), look * Quaternion.Euler(0, 180 * (1 - turn), 0)); c.T.localScale = Vector3.one * Mathf.Max(.001f, c.Size);
            }
            if (game.Phase == RoundPhase.Play || (leave && game.Clock > LeaveSeconds)) Clear();
        }
        /// <summary>鼠标射线指着还没人拿的哪一张，没有是 -1。</summary>
        public int Pick(Ray ray)
        {
            if (Gone || game.Phase != RoundPhase.Roles) return -1; int best = -1; float near = float.MaxValue;
            for (int i = 0; i < cards.Count; i++)
            {
                if (game.TakenBy(i) >= 0) continue; var t = cards[i].T; Vector3 o = t.InverseTransformPoint(ray.origin), d = t.InverseTransformDirection(ray.direction) / t.localScale.x; if (Mathf.Abs(d.z) < 1e-5f) continue; float k = -o.z / d.z; if (k <= 0 || k >= near) continue;
                var p = o + d * k; if (Mathf.Abs(p.x) <= SeatMetrics.CardWidth / 2 && Mathf.Abs(p.y) <= SeatMetrics.CardHeight / 2) { near = k; best = i; }
            }
            return best;
        }
        public Transform CardAt(int slot) => cards[slot].T;
        void Clear() { Gone = true; FanView.Kill(root.gameObject); }
    }
}
