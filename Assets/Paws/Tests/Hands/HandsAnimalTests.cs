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
    /// 每一只做好头的动物，在关键时刻各查一遍：手不进头、不进桌子，烟嘴对得上嘴；藏牌时有人看得见一截、没人看得到牌面；牌掉下去时不穿过肚子和桌子。
    /// 路线全靠骨架给的锚点和头的宽度自己适应，这里不为任何一只写特例。
    /// </summary>
    public class HandsAnimalTests
    {
        static readonly float[] moments = { 0f, .4f, .9f, 1.1f, 1.3f, 1.49f, 2.4f };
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
                var m = b.M; const HandSide side = HandSide.Right; float belly = 9; string bellyWhere = "";
                foreach (var act in Play.Acts)
                {
                    b.C.ResetHands(); for (int i = 0; i < 20; i++) b.Go(.02f); m.BeginTouch(m.Hand[3].Id, m.Now); m.EndTouch(false, m.Now); Assert.IsTrue(m.Press(act, true, m.Now)); float t = 0;
                    foreach (float at in moments)
                    {
                        while (t < at - 1e-4f)
                        {
                            float dt = Mathf.Min(.025f, at - t); b.Go(dt); t += dt; if (m.Falling == null) continue; b.Sync(); var fp = b.C.Fan.PoseOf(m.Falling); bool level = m.Now - m.FallStart > HandTiming.DropSeconds * HandsTuning.DropTurn;
                            for (int v = 1; v < 5; v++) { int n = b.Seen(m.Falling, b.EyeOf(v), .02f, out bool face); if (face) faces += n; }
                            if (level) foreach (float cx in new[] { -.5f, 0, .5f }) foreach (float cy in new[] { -.5f, 0, .5f }) { var q = b.C.Setup.Rig.Root.InverseTransformPoint(fp.position + fp.rotation * new Vector3(cx * SeatMetrics.CardWidth, cy * SeatMetrics.CardHeight, 0)); float g = Mathf.Min(q.z - b.Front(q.x, q.y), q.y < SeatMetrics.TableTop && q.y > SeatMetrics.TableTop - SeatMetrics.TableThickness ? new Vector2(q.x, q.z - SeatMetrics.SeatDistance).magnitude - SeatMetrics.TableRadius : 9); if (g < belly) { belly = g; bellyWhere = $"{act} {t:F2} 秒 高 {q.y:F2}"; } }
                        }
                        b.Sync();
                        foreach (var p in Skin(b, side)) { float g = b.HeadGap(p); if (g < head) { head = g; where = HandsModel.ActionName(act) + " " + at; } table = Mathf.Min(table, p.y < SeatMetrics.TableTop + .2f && new Vector2(p.x, p.z - SeatMetrics.SeatDistance).magnitude < SeatMetrics.TableRadius ? Mathf.Max(p.y - SeatMetrics.TableTop, SeatMetrics.TableTop - SeatMetrics.TableThickness - p.y) : 9); }
                        var card = m.Paw.Card; if (card == null || at < .3f) continue; int seen = 0; var cp = b.C.Fan.PoseOf(card);
                        foreach (float cx in new[] { -.5f, 0, .5f }) foreach (float cy in new[] { -.5f, 0, .5f }) { float g = b.HeadGap(b.C.Setup.Rig.Root.InverseTransformPoint(cp.position + cp.rotation * new Vector3(cx * SeatMetrics.CardWidth, cy * SeatMetrics.CardHeight, 0))); if (g < slab) { slab = g; slabWhere = HandsModel.ActionName(act) + " " + at; } }
                        for (int v = 1; v < 5; v++) { int n = b.Seen(card, b.EyeOf(v), .02f, out bool face); if (face) faces += n; else seen += n; } if (seen == 0) hiddenFrom++;
                    }
                    Assert.AreEqual(1, m.Hidden.Count); if (act == HandAction.Smoke) { var tip = b.C.Setup.Rig.Seat().Find("Smoking/Cigarette"); mouth = (tip.TransformPoint(0, 0, -HandsTuning.CigHold) - b.C.Setup.Rig.Anchor(RigAnchor.Mouth).position).magnitude; }
                }
                Debug.Log($"PAWS 动物 {animal} 离头 {head * 100:F1}（{where}） 牌离头 {slab * 100:F1}（{slabWhere}） 离桌 {table * 100:F1} 烟离嘴 {mouth * 100:F1} 露脸 {faces} 看不见一截 {hiddenFrom} 掉牌离身体和桌沿 {belly * 1000:F0} 毫米（{bellyWhere}）");
                Assert.Greater(head, -.012f, "手扎进头里：" + where);   // 摸下巴本来就贴着毛，允许陷进去一点
                Assert.Greater(slab, -.012f, "夹着的牌插进头里：" + slabWhere);
                Assert.Greater(table, .02f, "手进了桌子"); Assert.Less(mouth, .012f, "烟嘴没对上嘴"); Assert.AreEqual(0, faces, "别人看到了牌面"); Assert.AreEqual(0, hiddenFrom, "藏牌时谁都看不见，抓牌没有依据"); Assert.Greater(belly, 0, "掉下去的牌穿过了身体或桌子：" + bellyWhere);
            }
        }
    }
}
