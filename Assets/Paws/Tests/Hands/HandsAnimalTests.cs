using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.Tests.Hands
{
    /// <summary>
    /// 每一只做好头的动物，在关键时刻各查一遍：手不进头、不进桌子，烟嘴对得上嘴，带牌时有人看得见一角，没人看得到牌面。
    /// 路线全靠骨架给的锚点和头的宽度自己适应，这里不为任何一只写特例。
    /// </summary>
    public class HandsAnimalTests
    {
        static readonly float[] moments = { 0f, .5f, 1.2f, 1.4f, 1.6f, 1.8f, 2f };
        public static IEnumerable<string> Ready => AnimalCatalog.All.Where(a => a.ModelReady).Select(a => a.Id);

        static IEnumerable<Vector3> Skin(HandsBench b, HandSide side)
        {
            var root = b.C.Setup.Rig.Root; var a = b.C.Setup.Rig.Arm(side); Vector3 P(Vector3 v) => root.InverseTransformPoint(v); var t = a.Palm;
            yield return P(t.position); foreach (float k in new[] { -1f, 1f }) { yield return P(t.position + t.up * (.022f * k)); yield return P(t.position + t.right * (.045f * k)); } yield return P(t.position + t.forward * .045f); foreach (var f in a.Fingers.Take(4)) yield return P(f.position + f.forward * .040f); yield return P(Vector3.Lerp(a.Elbow.position, a.Wrist.position, .8f));
        }

        [TestCaseSource(nameof(Ready))] public void KeyMoments(string animal)
        {
            using (var b = new HandsBench(animal, 5))
            {
                float head = 9, table = 9, mouth = 0, slab = 9; string where = "", slabWhere = ""; int faces = 0, hiddenFrom = 0;
                foreach (var side in new[] { HandSide.Left, HandSide.Right }) foreach (var act in Play.Acts)
                    {
                        var m = b.M; b.C.ResetHands(); for (int i = 0; i < 20; i++) b.Go(.02f); bool carry = act != HandAction.Smoke; if (carry) { m.BeginTouch(m.Hand[3].Id, side, m.Now); m.EndTouch(false, m.Now); } Assert.IsTrue(m.Press(side, act, carry, m.Now)); float t = 0;
                        foreach (float at in moments)
                        {
                            while (t < at - 1e-4f) { float dt = Mathf.Min(.05f, at - t); b.Go(dt); t += dt; } b.Sync();
                            foreach (var p in Skin(b, side)) { float g = b.HeadGap(p); if (g < head) { head = g; where = side + " " + HandsModel.ActionName(act) + " " + at; } table = Mathf.Min(table, p.y < SeatMetrics.TableTop + .2f && new Vector2(p.x, p.z - SeatMetrics.SeatDistance).magnitude < SeatMetrics.TableRadius ? Mathf.Max(p.y - SeatMetrics.TableTop, SeatMetrics.TableTop - SeatMetrics.TableThickness - p.y) : 9); }
                            var card = m[side].Card; if (card != null) { int seen = 0; var cp = b.C.Fan.PoseOf(card); if (at > .3f && at < 1.9f) foreach (float cx in new[] { -.5f, 0, .5f }) foreach (float cy in new[] { -.5f, 0, .5f }) { float g = b.HeadGap(b.C.Setup.Rig.Root.InverseTransformPoint(cp.position + cp.rotation * new Vector3(cx * SeatMetrics.CardWidth, cy * SeatMetrics.CardHeight, 0))); if (g < slab) { slab = g; slabWhere = side + " " + HandsModel.ActionName(act) + " " + at; } } for (int v = 1; v < 5; v++) { int n = b.Seen(card, b.EyeOf(v), .02f, out bool face); if (face) faces += n; else seen += n; } if (seen == 0 && at >= HandTiming.ProbeSeconds - .3f && at < 1.9f && act != HandAction.TouchChin) hiddenFrom++; }
                        }
                        if (act == HandAction.Smoke) { var tip = b.C.transform.Find("Smoking/Cigarette_" + side); mouth = Mathf.Max(mouth, (tip.TransformPoint(0, 0, -HandsTuning.CigHold) - b.C.Setup.Rig.Anchor(RigAnchor.Mouth).position).magnitude); }
                    }
                Debug.Log($"PAWS 动物 {animal} 离头 {head * 100:F1}（{where}） 牌离头 {slab * 100:F1}（{slabWhere}） 离桌 {table * 100:F1} 烟离嘴 {mouth * 100:F1} 露脸 {faces} 看不见一角 {hiddenFrom}");
                Assert.Greater(head, -.012f, "手扎进头里：" + where);   // 摸下巴、摸后颈本来就贴着毛，允许陷进去一点
                Assert.Greater(slab, -.012f, "夹着的牌插进头里：" + slabWhere);
                Assert.Greater(table, .02f, "手进了桌子"); Assert.Less(mouth, .012f, "烟嘴没对上嘴"); Assert.AreEqual(0, faces, "别人看到了牌面"); Assert.AreEqual(0, hiddenFrom, "带牌时谁都看不见，抓牌没有依据");
            }
        }
    }
}
