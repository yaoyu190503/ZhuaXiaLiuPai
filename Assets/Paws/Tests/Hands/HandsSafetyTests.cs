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
        sealed class Worst { public float Most; string where = "没有"; public void Take(float d, Func<string> at) { if (d > Most) { Most = d; where = at(); } } public string Text => $"{Most * 1000:F1} 毫米（{where}）"; }

        [Test] public void TwoHands_NeverPassThroughAnything()
        {
            using (var b = new HandsBench("fox", 6))
            {
                Worst hands = new Worst(), fan = new Worst(), pocket = new Worst(), hold = new Worst(), fore = new Worst(); int plays = 0, looks = 0;
                foreach (var p in Play.All())
                {
                    plays++;
                    p.Run(b, 6, t =>
                    {
                        looks++; var m = b.M; Func<string> at = () => p + " " + t.ToString("F2") + " 秒";
                        hands.Take(Mathf.Max(Mathf.Max(HandsBench.Depth(b.Hand[0], b.Hand[1]), HandsBench.Depth(b.Fore[0], b.Fore[1])), Mathf.Max(HandsBench.Depth(b.Hand[0], new[] { b.Fore[1] }), HandsBench.Depth(b.Hand[1], new[] { b.Fore[0] }))), at);
                        foreach (var c in m.Hand) for (int s = 0; s < 2; s++)
                            {
                                var h = m[(HandSide)s]; if (h.Card == c) continue;   // 自己夹着的牌当然碰着手
                                (h.Action == HandAction.None ? hold : m.Pocket > 0 ? pocket : fan).Take(HandsBench.Depth(b.Hand[s], new[] { b.Slab(c) }), at); fore.Take(HandsBench.Depth(b.Fore[s], b.Slab(c)), at);
                            }
                    });
                }
                Debug.Log($"PAWS 穿插 {plays} 段 {looks} 次：两手两臂 {hands.Text}，离开的手和牌扇 {fan.Text}，和胸袋的牌 {pocket.Text}，托牌的手 {hold.Text}，小臂和牌 {fore.Text}");
                Assert.Less(hands.Most, .002f, "两只手撞在一起：" + hands.Text); Assert.Less(fan.Most, .005f, "手穿过牌扇：" + fan.Text); Assert.Less(pocket.Most, .004f, "手穿过胸袋里的牌：" + pocket.Text); Assert.Less(hold.Most, .004f, "托牌的手穿过牌：" + hold.Text);
                Assert.Less(fore.Most, .009f, "小臂穿过牌：" + fore.Text);   // 只有一只手刚到位、另一只手立刻起手的那一瞬会轻擦最外侧的牌
            }
        }

        /// <summary>警长指人：抬手、换人、放下，手和小臂都不扫过自己的牌，也不互相撞。</summary>
        [Test] public void PointingSheriff_DoesNotTouchHisCards([Values(4, 5, 6)] int seats)
        {
            var hit = new Worst(); using (var b = new HandsBench("fox", seats))
            {
                for (int i = 0; i < 40; i++) b.Go(1f / 120);
                for (int from = 1; from < seats; from++) for (int to = 0; to < seats; to++)   // 先指 from，再改指 to；0 是放下手
                    {
                        if (from == to) continue; for (int i = 0; i < 150; i++)
                        {
                            int now = i < 60 ? from : to; b.C.PointAt = now == 0 ? (Vector3?)null : b.C.Setup.Table.SeatRoot(now).TransformPoint(new Vector3(0, 1.10f, .06f)); b.Go(1f / 120); if (i % 3 != 0) continue; b.Sync(); int f = from, t = to, k = i;
                            hit.Take(Mathf.Max(HandsBench.Depth(b.Hand[0], b.Hand[1]), HandsBench.Depth(b.Fore[0], b.Fore[1])), () => $"两手 {f}→{t} {k}");
                            for (int s = 0; s < 2; s++) foreach (var c in b.M.Hand) { int h = s; hit.Take(Mathf.Max(HandsBench.Depth(b.Hand[s], new[] { b.Slab(c) }), HandsBench.Depth(b.Fore[s], b.Slab(c))), () => $"{(HandSide)h} 手碰牌 {f}→{t} 第 {k} 帧"); }
                        }
                        b.C.PointAt = null; for (int i = 0; i < 40; i++) b.Go(1f / 120);
                    }
            }
            Debug.Log("PAWS 指人 " + seats + " 人桌 最深 " + hit.Text); Assert.Less(hit.Most, .007f, hit.Text);
        }

        [Test] public void Others_NeverSeeAFace([Values(4, 5, 6)] int seats)
        {
            using (var b = new HandsBench("fox", seats))
            {
                int looks = 0; string leak = null;
                void Look(string what) { for (int v = 1; v < seats; v++) foreach (var c in b.M.Hand) { looks++; int n = b.Seen(c, b.EyeOf(v), .02f, out bool face); if (face && n > 0 && leak == null) leak = $"{what} 座位 {v + 1} 看到 {n}/15"; } }   // .02：斜到一度以内只剩牌边，看不出是什么
                foreach (var p in Play.All().Where(p => p.Beat == "同时" || p.Beat == "左收右起" || p.Beat == "右半途收")) p.Run(b, 8, t => Look(p + " " + t.ToString("F2") + " 秒"));

                // 拖牌：鼠标扫过整个桌面，左右手都试
                var eye = new GameObject("Eye").AddComponent<Camera>(); eye.transform.SetParent(b.C.Setup.Rig.Anchor(RigAnchor.Eye), false); eye.fieldOfView = 64; eye.aspect = 16f / 9; var m = b.M;
                foreach (var side in new[] { L, R }) foreach (float yaw in new[] { -35f, 0, 35f }) for (float x = .05f; x < 1; x += .15f) for (float y = .2f; y < 1; y += .15f)
                            {
                                eye.transform.localRotation = Quaternion.Euler(17, yaw, 0); b.C.ResetHands(); b.Go(.3f); m.BeginTouch(m.Hand[3].Id, side, m.Now); m.BeginDrag(m.Now); for (int i = 0; i < 5; i++) { b.C.DragTarget = HandsInput.DragPose(eye, b.C.Setup.Rig.Root, new Vector2(x, y), side); b.Go(.05f); }
                                b.Sync(); Look($"{side} 拖牌 {x:F2},{y:F2} 转头 {yaw}"); m.EndTouch(false, m.Now); b.Go(.1f); b.Sync(); Look($"{side} 退回 {x:F2},{y:F2}");
                            }
                Debug.Log($"PAWS 露脸 {seats} 人桌 看了 {looks} 次：{leak ?? "没有人看到"}"); Assert.IsNull(leak);
            }
        }

        [Test] public void CarriedCard_ShowsACorner([Values(4, 5, 6)] int seats)
        {
            using (var b = new HandsBench("fox", seats))
                foreach (var act in new[] { HandAction.LowerHand, HandAction.TouchNape }) foreach (var side in new[] { L, R })
                    {
                        var p = new Play { Left = act, Right = act, Carry = (int)side, Beat = "单手" }; if (side == L) { p.LeftOff = 2.1f; p.RightOn = 99; } else { p.RightOff = 2.1f; p.LeftOn = 99; } string line = "";
                        p.Run(b, 12, t => { var c = b.M[side].Card; if (c == null || t < .3f || t > 1.86f) return; int best = 0; for (int v = 1; v < seats; v++) { int n = b.Seen(c, b.EyeOf(v), .02f, out bool face); if (!face) best = Mathf.Max(best, n); } line += " " + best; Assert.Greater(best, 0, $"{seats} 人桌 {side} {HandsModel.ActionName(act)} {t:F2} 秒谁都看不见牌"); });
                        Debug.Log($"PAWS 露角 {seats} 人桌 {side} {HandsModel.ActionName(act)}（每 0.1 秒，满分 15）{line}");
                    }
        }
    }
}
