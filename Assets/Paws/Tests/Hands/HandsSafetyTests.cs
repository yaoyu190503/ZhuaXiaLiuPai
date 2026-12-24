using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.Tests.Hands
{
    /// <summary>两只手一起动会不会穿插；别人会不会看到牌面；带牌时有没有露出一角。</summary>
    public class HandsSafetyTests
    {
        const HandSide L = HandSide.Left, R = HandSide.Right;
        sealed class Worst { public float Most; public string Where = "没有"; public int Bad; public void Take(float d, float limit, Func<string> where) { if (d > limit) Bad++; if (d > Most) { Most = d; Where = where(); } } public string Text => $"{Most * 1000:F1} 毫米（{Where}，超限 {Bad} 次）"; }

        [Test] public void Zz_Scan()
        {
            using (var b = new HandsBench("fox", 6))
            {
                (float hand, float fore, float table) Now(params int[] who) { b.Sync(); float h = 0, f = 0, g = 9; foreach (int s in who) { foreach (var c in b.M.Hand) { h = Mathf.Max(h, HandsBench.Depth(b.Hand[s], new[] { b.Slab(c) })); f = Mathf.Max(f, HandsBench.Depth(b.Fore[s], b.Slab(c))); } foreach (var c in b.Hand[s]) g = Mathf.Min(g, c.bounds.min.y - SeatMetrics.TableTop); g = Mathf.Min(g, b.Fore[s].bounds.min.y - SeatMetrics.TableTop); } return (h * 1000, f * 1000, g * 100); }
                foreach (float x in new[] { 0f, .012f, .024f }) foreach (float y in new[] { 0f, -.012f, -.024f, -.036f }) foreach (float z in new[] { 0f, .012f })
                        {
                            HandPoses.TryRest = new Vector3(x, y, z); HandPoses.TryLone = Vector3.zero; b.C.ResetHands(); for (int i = 0; i < 40; i++) b.Go(.01f); var r = Now(0, 1); Debug.Log($"PAWS 扫描 托牌 {x:F3},{y:F3},{z:F3} 手{r.hand:F1} 臂{r.fore:F1} 离桌{r.table:F1}");
                        }
                foreach (float x in new[] { -.02f, 0f, .02f, .04f }) foreach (float y in new[] { 0f, -.015f, -.03f, -.045f }) foreach (float z in new[] { 0f, .015f })
                        {
                            HandPoses.TryRest = Vector3.zero; HandPoses.TryLone = new Vector3(x, y, z); b.C.ResetHands(); b.M.Press(L, HandAction.LowerHand, false, b.M.Now); for (int i = 0; i < 100; i++) b.Go(.01f); var r = Now(1); Debug.Log($"PAWS 扫描 单手 {x:F3},{y:F3},{z:F3} 手{r.hand:F1} 臂{r.fore:F1} 离桌{r.table:F1}");
                        }
            }
            HandPoses.TryRest = HandPoses.TryLone = Vector3.zero;
        }

        [Test] public void TwoHands_NeverPassThroughEachOther()
        {
            using (var b = new HandsBench("fox", 6))
            {
                Worst hands = new Worst(), arms = new Worst(), handArm = new Worst(), fan = new Worst(), pocket = new Worst(), hold = new Worst(), fore = new Worst(), held = new Worst(); int plays = 0, looks = 0; var perPlay = new Dictionary<string, float>();
                foreach (var p in Play.All())
                {
                    plays++; float worst = 0;
                    p.Run(b, 5, t =>
                    {
                        looks++; var m = b.M; Func<string> at = () => p + " " + t.ToString("F2") + " 秒";
                        float hh = HandsBench.Depth(b.Hand[0], b.Hand[1]), ff = HandsBench.Depth(b.Fore[0], b.Fore[1]), hf = Mathf.Max(HandsBench.Depth(b.Hand[0], new[] { b.Fore[1] }), HandsBench.Depth(b.Hand[1], new[] { b.Fore[0] })); hands.Take(hh, .002f, at); arms.Take(ff, .002f, at); handArm.Take(hf, .002f, at); worst = Mathf.Max(worst, hh, ff, hf);
                        foreach (var c in m.Hand)
                        {
                            for (int s = 0; s < 2; s++)
                            {
                                var h = m[(HandSide)s]; bool away = h.Action != HandAction.None; float d = HandsBench.Depth(b.Hand[s], new[] { b.Slab(c) });
                                if (h.Card == c) held.Take(d, .004f, at); else if (!away) hold.Take(d, .004f, at); else (m.Pocket > 0 ? pocket : fan).Take(d, .004f, () => at() + " 手" + s + " 牌" + m.Hand.ToList().IndexOf(c) + " 进度" + m.Progress((HandSide)s).ToString("F2"));
                                if (h.Card != c) fore.Take(HandsBench.Depth(b.Fore[s], b.Slab(c)), .002f, at);
                            }
                        }
                    });
                    perPlay[p.ToString()] = worst;
                }
                Debug.Log($"PAWS 穿插 {plays} 段 {looks} 次：手和手 {hands.Text}"); Debug.Log($"PAWS 穿插 小臂和小臂 {arms.Text}"); Debug.Log($"PAWS 穿插 手和小臂 {handArm.Text}"); Debug.Log($"PAWS 穿插 离开的手和牌扇 {fan.Text}"); Debug.Log($"PAWS 穿插 离开的手和胸袋 {pocket.Text}"); Debug.Log($"PAWS 穿插 托牌的手和牌扇 {hold.Text}"); Debug.Log($"PAWS 穿插 小臂和牌 {fore.Text}"); Debug.Log($"PAWS 穿插 夹牌的手和这张牌 {held.Text}");
                foreach (var x in perPlay.OrderByDescending(x => x.Value).Take(8)) Debug.Log($"PAWS 穿插 最差 {x.Key} {x.Value * 1000:F1}");
            }
        }

        [Test] public void Others_NeverSeeAFace([Values(4, 5, 6)] int seats)
        {
            using (var b = new HandsBench("fox", seats))
            {
                int bad = 0, looks = 0; var list = new Dictionary<string, (int n, int most, string at)>(); float flattest = 1;
                foreach (var p in Play.All().Where(p => p.Beat == "同时" || p.Beat == "左收右起" || p.Beat == "右半途收"))
                    p.Run(b, 6, t =>
                    {
                        for (int v = 1; v < seats; v++) foreach (var c in b.M.Hand)
                            {
                                looks++; int n = b.Seen(c, b.EyeOf(v), .02f, out bool face); if (!face || n == 0) continue; bad++; var holder = b.M[L].Card == c ? L : b.M[R].Card == c ? R : (HandSide?)null;
                                string key = (holder.HasValue ? "手里的牌 " + HandsModel.ActionName(b.M[holder.Value].Action) + (b.M[holder.Value].Stop.HasValue ? " 收手" : "") + " " + holder : b.M.Pocket > 0 ? "胸袋" : "牌扇") + " 座位" + v; list.TryGetValue(key, out var e); list[key] = (e.n + 1, Mathf.Max(e.most, n), n > e.most ? p + " " + t.ToString("F2") : e.at);
                            }
                    });
                foreach (var x in list.OrderByDescending(x => x.Value.n)) Debug.Log($"PAWS 露脸 {seats} 人 {x.Key}：{x.Value.n} 次，最多 {x.Value.most}/15 点，{x.Value.at}"); Debug.Log($"PAWS 露脸 {seats} 人桌 看了 {looks} 次，露牌面 {bad} 次");
            }
        }

        [Test] public void CarriedCard_ShowsACorner([Values(4, 5, 6)] int seats)
        {
            using (var b = new HandsBench("fox", seats))
                foreach (var act in new[] { HandAction.LowerHand, HandAction.TouchNape }) foreach (var side in new[] { L, R })
                    {
                        var p = new Play { Left = act, Right = act, Carry = (int)side, LeftOff = 2.1f, RightOff = 2.1f, Beat = "单手" }; if (side == L) p.RightOn = 99; else p.LeftOn = 99; if (side == L) p.RightOff = 0; else p.LeftOff = 0; string line = "";
                        p.Run(b, 12, t => { var c = b.M[side].Card; if (c == null || t < .15f || t > 2) return; int best = 0, who = 0; for (int v = 1; v < seats; v++) { int n = b.Seen(c, b.EyeOf(v), .02f, out bool face); if (!face && n > best) { best = n; who = v; } } line += $" {t:F1}:{best}@{who}"; });
                        Debug.Log($"PAWS 露角 {seats} 人 {side} {HandsModel.ActionName(act)}{line}");
                    }
        }
    }
}
