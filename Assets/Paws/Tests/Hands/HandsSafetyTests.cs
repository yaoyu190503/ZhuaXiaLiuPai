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
    /// <summary>右手干活时会不会穿插；手里是不是只有一张牌；别人会不会看到牌面；藏牌时有没有露出一截。</summary>
    public class HandsSafetyTests
    {
        const int L = 0, R = 1;
        sealed class Worst { public float Most; string where = "没有"; public void Take(float d, Func<string> at) { if (d > Most) { Most = d; where = at(); } } public string Text => $"{Most * 1000:F1} 毫米（{where}）"; }

        [Test] public void RightHand_NeverPassesThroughAnything([Values(2, 7, 10)] int count)   // 10 张：连着罚摸 3 张以后
        {
            using (var b = new HandsBench("fox", 6, count))
            {
                Worst hands = new Worst(), fan = new Worst(), hold = new Worst(), fore = new Worst(), fall = new Worst(); int plays = 0, looks = 0;
                foreach (int which in new[] { 0, count / 2, count - 1 }.Distinct()) foreach (var p in Play.All())
                    {
                        plays++; p.Run(b, 6, t =>
                        {
                            looks++; var m = b.M; Func<string> at = () => p + " 第 " + (which + 1) + " 张 " + t.ToString("F2") + " 秒";
                            hands.Take(Mathf.Max(Mathf.Max(HandsBench.Depth(b.Hand[L], b.Hand[R]), HandsBench.Depth(b.Fore[L], b.Fore[R])), Mathf.Max(HandsBench.Depth(b.Hand[L], new[] { b.Fore[R] }), HandsBench.Depth(b.Hand[R], new[] { b.Fore[L] }))), at);
                            foreach (var c in m.Hand)
                            {
                                if (m.Falling == c) { fall.Take(Mathf.Max(HandsBench.Depth(b.Hand[L], new[] { b.Slab(c) }), HandsBench.Depth(b.Fore[L], b.Slab(c))), at); foreach (var o in m.Hand) if (o != c) fall.Take(HandsBench.Depth(b.Slab(o), b.Slab(c)), at); continue; }
                                if (m.Paw.Card == c) continue;   // 自己夹着的牌当然碰着手
                                hold.Take(HandsBench.Depth(b.Hand[L], new[] { b.Slab(c) }), at); (m.Paw.Action == HandAction.None ? hold : fan).Take(HandsBench.Depth(b.Hand[R], new[] { b.Slab(c) }), at); fore.Take(Mathf.Max(HandsBench.Depth(b.Fore[L], b.Slab(c)), HandsBench.Depth(b.Fore[R], b.Slab(c))), at);
                            }
                        }, which);
                    }
                Debug.Log($"PAWS 穿插 {count} 张牌 {plays} 段 {looks} 次：两手两臂 {hands.Text}，右手和牌扇 {fan.Text}，扶牌的手 {hold.Text}，小臂和牌 {fore.Text}，掉下去的牌碰到左手和牌扇 {fall.Text}");
                Assert.Less(hands.Most, .002f, "两只手撞在一起：" + hands.Text); Assert.Less(fan.Most, .005f, "手穿过牌扇：" + fan.Text); Assert.Less(hold.Most, .004f, "扶牌的手穿过牌：" + hold.Text); Assert.Less(fore.Most, .009f, "小臂穿过牌：" + fore.Text); Assert.Less(fall.Most, .002f, "掉下去的牌：" + fall.Text);
            }
        }

        /// <summary>制作人点名要查的：抓起一张牌，手里就只看得到这一张。从抽离牌扇到脱手，右手边不能有第二张；脱手以后手举着，手里一张都没有；拖牌出牌也一样。</summary>
        [Test] public void GrabbingOneCard_LeavesExactlyOneInTheHand([Values("fox", "cat", "bear")] string animal, [Values(2, 7, 10)] int count)
        {
            using (var b = new HandsBench(animal, 4, count))
            {
                float nearest = 9, farthest = 0; int looks = 0; Transform palm = b.C.Setup.Rig.Arm(HandSide.Right).Palm; var backs = b.C.Fan.Root.GetComponentsInChildren<Transform>(true).Where(x => x.parent == b.C.Fan.Root).ToList(); Assert.AreEqual(count, backs.Count, "几张牌就几个物体，没有替身");
                float Gap(CardItem c) { var p = b.C.Fan.PoseOf(c); float m = 9; for (int x = -1; x <= 1; x++) for (int y = -2; y <= 2; y++) m = Mathf.Min(m, (p.position + p.rotation * new Vector3(x * SeatMetrics.CardWidth / 2, y * SeatMetrics.CardHeight / 4, 0) - palm.position).magnitude); return m; }
                foreach (var act in Play.Acts) foreach (int which in new[] { 0, count - 1 }) new Play { Act = act, Carry = true, Off = 3 }.Run(b, 3, t =>
                    {
                        if (t < .42f || t > 2.98f) return; var held = b.M.Paw.Card; looks++; foreach (var c in b.M.Hand) { float g = Gap(c); if (c == held) farthest = Mathf.Max(farthest, g); else if (c != b.M.Falling) { Assert.Greater(g, .075f, $"{act} 第 {which + 1} 张 {t:F2} 秒，手边还有第二张"); nearest = Mathf.Min(nearest, g); } }
                        Assert.AreEqual(b.M.Hand.Count, backs.Count(x => x.gameObject.activeSelf), $"{t:F2} 秒，看得见的牌数不对");
                    }, which);
                b.C.ResetHands(); b.Go(.3f); var d = b.M.Hand[count / 2]; b.M.BeginTouch(d.Id, b.M.Now); b.M.BeginDrag(b.M.Now); b.C.DragTarget = new Pose(b.C.Setup.Rig.Root.TransformPoint(HandsTuning.PullAt + Vector3.up * .04f), b.C.Setup.Rig.Root.rotation); for (int i = 0; i < 30; i++) b.Go(1f / 60); Assert.Less(Gap(d), .06f); foreach (var c in b.M.Hand) if (c != d) Assert.Greater(Gap(c), .06f, "拖牌时手边还有第二张");
                Debug.Log($"PAWS 一张牌 {animal} {count} 张 看了 {looks} 次：夹着的离手 {farthest * 1000:F0} 毫米以内，其他牌最近 {nearest * 1000:F0} 毫米"); Assert.Greater(looks, 100);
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

        /// <summary>揍人：收拳、伸过去、收回来，手和小臂不扫过自己的牌、左手和自己的头。每个座位都揍一遍，两边脸都打。</summary>
        [Test] public void Punching_DoesNotTouchHisCardsOrHead([Values(4, 5, 6)] int seats, [Values("fox", "capybara")] string animal)
        {
            var hit = new Worst(); float head = 9; using (var b = new HandsBench(animal, seats))
            {
                for (int i = 0; i < 40; i++) b.Go(1f / 120);
                for (int to = 1; to < seats; to++) for (int side = -1; side <= 1; side += 2)
                    {
                        int who = to, sd = side; b.C.FaceOf = _ => b.C.Setup.Table.SeatRoot(who).TransformPoint(new Vector3(.06f * sd, 1.13f, .14f)); Assert.IsTrue(b.M.Punch(who, b.M.Now)); for (int i = 0; i < 130; i++)
                        {
                            b.Go(1f / 120); if (i % 2 != 0) continue; b.Sync(); int k = i; hit.Take(Mathf.Max(HandsBench.Depth(b.Hand[0], b.Hand[1]), HandsBench.Depth(b.Fore[0], b.Fore[1])), () => $"两手 →{who} {k}"); hit.Take(HandsBench.Depth(b.Hand[0], new[] { b.Fore[1] }), () => $"小臂碰左手 →{who} {k}");
                            foreach (var c in b.M.Hand) hit.Take(Mathf.Max(HandsBench.Depth(b.Hand[1], new[] { b.Slab(c) }), HandsBench.Depth(b.Fore[1], b.Slab(c))), () => $"碰牌 →{who} 第 {k} 帧");
                            var arm = b.C.Setup.Rig.Arm(HandSide.Right); var root = b.C.Setup.Rig.Root; for (int s = 0; s <= 10; s++) { var q = root.InverseTransformPoint(Vector3.Lerp(arm.Elbow.position, arm.Wrist.position, s / 10f)); if (q.magnitude < 1.6f) head = Mathf.Min(head, b.HeadGap(q)); }
                        }
                    }
            }
            Debug.Log($"PAWS 揍人 {animal} {seats} 人桌 最深 {hit.Text}，小臂中线离头最近 {head * 1000:0} 毫米"); Assert.Less(hit.Most, .010f, hit.Text); Assert.Greater(head, .030f, "小臂离自己的头太近");
        }

        /// <summary>指错以后罚摸一张：指人的手放下，牌从牌堆飞过来，不碰手臂，别人也看不到牌面。每个座位都当一次警长。</summary>
        [Test] public void FinedCard_FliesInWithoutTouchingTheArm([Values(4, 5, 6)] int seats)
        {
            Worst arm = new Worst(); int flights = 0; string leak = null;
            for (int me = 0; me < seats; me++) using (var b = new HandsBench("fox", seats))
                {
                    var spin = Quaternion.Inverse(SeatMetrics.Seat(me, seats).rotation) * SeatMetrics.Seat(0, seats).rotation; b.Pile.position = spin * SeatMetrics.DrawPile;
                    for (int who = 1; who < seats; who++)
                    {
                        var deck = new DrawPile(CardCatalog.BuildDeck().Skip(20)); b.C.ResetHands(); b.C.PointAt = b.C.Setup.Table.SeatRoot(who).TransformPoint(new Vector3(0, 1.10f, .06f)); for (int i = 0; i < 60; i++) b.Go(1f / 120);
                        var card = b.M.Draw(deck); b.Go(0); Assert.Less(Vector3.Distance(b.C.Fan.PoseOf(card).position, b.Pile.position), .001f, "从牌堆出发"); flights++;
                        for (int i = 0; i < 216; i++)
                        {
                            if (i > SheriffTiming.WrongHandDown * 120) b.C.PointAt = null; b.Go(1f / 120); if (i % 3 != 0) continue; b.Sync(); int m = me, w = who, k = i;
                            for (int s = 0; s < 2; s++) { int h = s; arm.Take(Mathf.Max(HandsBench.Depth(b.Hand[s], new[] { b.Slab(card) }), HandsBench.Depth(b.Fore[s], b.Slab(card))), () => $"警长 {m + 1} 指 {w} {(HandSide)h} 第 {k} 帧"); }
                            for (int v = 1; v < seats; v++) { int n = b.Seen(card, b.EyeOf(v), .02f, out bool face); if (face && n > 0 && leak == null) leak = $"警长 {m + 1} 指 {w} 第 {k} 帧，座位差 {v} 看到 {n}/15"; }
                        }
                        Assert.AreEqual(8, b.M.Hand.Count); float gap = Vector3.Distance(b.C.Fan.PoseOf(card).position, b.C.Fan.PoseOf(b.M.Hand[6]).position); Assert.Less(gap, .04f, "落进牌扇，挨着原来最右边那张"); b.C.PointAt = null; for (int i = 0; i < 40; i++) b.Go(1f / 120);
                    }
                }
            Debug.Log($"PAWS 罚摸 {seats} 人桌 飞了 {flights} 次：碰手臂 {arm.Text}，露脸 {leak ?? "没有"}"); Assert.Less(arm.Most, .004f, arm.Text); Assert.IsNull(leak);
        }

        [Test] public void Others_NeverSeeAFace([Values(4, 5, 6)] int seats)
        {
            using (var b = new HandsBench("fox", seats))
            {
                int looks = 0; string leak = null;
                void Look(string what) { for (int v = 1; v < seats; v++) foreach (var c in b.M.Hand) { looks++; int n = b.Seen(c, b.EyeOf(v), .02f, out bool face); if (face && n > 0 && leak == null) leak = $"{what} 座位 {v + 1} 看到 {n}/15"; } }   // .02：斜到一度以内只剩牌边，看不出是什么
                foreach (var p in Play.All()) p.Run(b, 8, t => Look(p + " " + t.ToString("F2") + " 秒"));

                // 拖牌：鼠标扫过整个桌面
                var eye = new GameObject("Eye").AddComponent<Camera>(); eye.transform.SetParent(b.C.Setup.Rig.Anchor(RigAnchor.Eye), false); eye.fieldOfView = 64; eye.aspect = 16f / 9; var m = b.M;
                foreach (float yaw in new[] { -35f, 0, 35f }) for (float x = .05f; x < 1; x += .15f) for (float y = .2f; y < 1; y += .15f)
                        {
                            eye.transform.localRotation = Quaternion.Euler(17, yaw, 0); b.C.ResetHands(); b.Go(.3f); m.BeginTouch(m.Hand[3].Id, m.Now); m.BeginDrag(m.Now); for (int i = 0; i < 5; i++) { b.C.DragTarget = HandsInput.DragPose(eye, b.C.Setup.Rig.Root, new Vector2(x, y)); b.Go(.05f); }
                            b.Sync(); Look($"拖牌 {x:F2},{y:F2} 转头 {yaw}"); m.EndTouch(false, m.Now); b.Go(.1f); b.Sync(); Look($"退回 {x:F2},{y:F2}");
                        }
                Debug.Log($"PAWS 露脸 {seats} 人桌 看了 {looks} 次：{leak ?? "没有人看到"}"); Assert.IsNull(leak);
            }
        }

        /// <summary>陪练出牌前把牌举一下：从抽出来到举好，再到被哨声打断收回手里，别的座位都看不到牌面。</summary>
        [Test] public void PulledCard_NeverShowsItsFace([Values(4, 5, 6)] int seats, [Values("fox", "panda", "frog")] string animal)
        {
            using (var b = new HandsBench(animal, seats)) for (int k = 0; k < b.M.Hand.Count; k += 3)
                {
                    void Look(string what) { b.Sync(); for (int v = 1; v < seats; v++) foreach (var c in b.M.Hand) { int n = b.Seen(c, b.EyeOf(v), .02f, out bool face); Assert.IsFalse(face && n > 0, $"第 {k + 1} 张 {what} 座位 {v + 1} 看到 {n}/15"); } }
                    b.C.ResetHands(); b.Go(.3f); var card = b.M.Hand[k]; b.C.Performer.ToPlay = card; Assert.IsTrue(b.M.BeginTouch(card.Id, b.M.Now)); b.M.BeginDrag(b.M.Now); var from = b.C.Fan.PoseOf(card).position;
                    for (int i = 1; i <= 9; i++) { b.Go(.05f); Look("举牌 " + (i * .05f).ToString("F2") + " 秒"); } Assert.Greater(b.C.DragTarget.position.y, from.y, "真的举起来了"); b.C.Performer.ToPlay = null; b.M.EndTouch(false, b.M.Now); for (int i = 1; i <= 6; i++) { b.Go(.05f); Look("收回 " + (i * .05f).ToString("F2") + " 秒"); }
                }
        }

        /// <summary>藏牌的时候牌要露出一截给别人看：从抽离牌扇到脱手，对面和两边总有人看得见，而且对面那位大部分时间都看得见。</summary>
        [Test] public void CarriedCard_SticksOut([Values(4, 5, 6)] int seats)
        {
            using (var b = new HandsBench("fox", seats)) foreach (var act in Play.Acts)
                {
                    string line = ""; int looks = 0, front = 0; new Play { Act = act, Carry = true, Off = 3 }.Run(b, 12, t =>
                    {
                        var c = b.M.Paw.Card; if (c == null || t < .4f) return; int best = 0; looks++; for (int v = 1; v < seats; v++) { int n = b.Seen(c, b.EyeOf(v), .02f, out bool face); if (!face) { best = Mathf.Max(best, n); if (v == seats / 2 && n > 1) front++; } } line += " " + best; Assert.Greater(best, 2, $"{seats} 人桌 {HandsModel.ActionName(act)} {t:F2} 秒谁都看不见牌");
                    });
                    Debug.Log($"PAWS 露角 {seats} 人桌 {HandsModel.ActionName(act)}（每 0.1 秒，满分 15）{line}，对面看得见 {front}/{looks}"); Assert.Greater(front, looks * .6f, "对面大部分时间看不见");
                }
        }
    }
}
