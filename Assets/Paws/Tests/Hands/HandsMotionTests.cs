using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Paws.Characters;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.Tests.Hands
{
    /// <summary>每个动作全程采样：肘腕连续、不翻腕、不进桌子、不进头、两臂不打结、空手和带牌同一条路线。占位身体和狐狸全程跑；二十只动物的关键时刻在 HandsAnimalTests。</summary>
    [TestFixture("stub")] [TestFixture("fox")]
    public class HandsMotionTests
    {
        readonly string body; public HandsMotionTests(string b) { body = b; }
        const float Dt = 1f / 240; static readonly HandAction[] acts = { HandAction.Smoke, HandAction.TouchChin, HandAction.LowerHand, HandAction.TouchNape };
        GameObject table; readonly List<GameObject> made = new List<GameObject>();

        HandsController Make()
        {
            table = new GameObject("T"); made.Add(table); var t = StubTable.Create(table.transform, 4); var rig = body == "stub" ? new StubCharacterFactory().Create("fox", t.SeatRoot(0), 0) : new AnimalFactory().Create(body, t.SeatRoot(0), 0);
            skull.Clear(); if (body != "stub") foreach (var f in rig.Head.GetComponentsInChildren<MeshFilter>().Where(x => x.name != "Fur")) { var m = f.gameObject.AddComponent<MeshCollider>(); m.sharedMesh = f.sharedMesh; skull.Add(m); }
            Physics.SyncTransforms();
            return (HandsController)HandsController.Create(new HandsSetup { Rig = rig, Table = t, Seat = 0, IsLocal = true, Cards = CardCatalog.BuildDeck().Take(7).ToList() });
        }
        [TearDown] public void Clean() { foreach (var g in made) if (g != null) Object.DestroyImmediate(g); made.Clear(); }

        /// <summary>本人转头时，身体在自己画面里跟着转；切到别人眼里的样子时，手、牌、烟都要和没转头一模一样。</summary>
        [Test] public void TurningMyHead_ChangesNothingForOthers()
        {
            foreach (var act in acts) foreach (var point in new[] { false, true })
                {
                    if (point && act != HandAction.Smoke) continue; List<Pose>[] seen = new List<Pose>[2]; float moved = 0;
                    for (int turned = 0; turned < 2; turned++)
                    {
                        var c = Make(); var rig = c.Setup.Rig; Select(c, 4); if (point) c.PointAt = new Vector3(-.9f, 1.1f, .2f); else c.Model.Press(HandSide.Right, act, act != HandAction.Smoke, c.Model.Now);
                        if (turned == 1) { var q = Quaternion.Euler(-9, 42, 0); rig.Root.SetLocalPositionAndRotation(SeatMetrics.Eye - q * SeatMetrics.Eye, q); }
                        for (int i = 0; i < 100; i++) c.Advance(1f / 60);
                        List<Pose> All() => rig.Root.GetComponentsInChildren<Renderer>().Concat(rig.Seat().Find("Smoking").GetComponentsInChildren<Renderer>()).Select(r => new Pose(r.transform.position, r.transform.rotation)).ToList();
                        var mine = All(); c.ShowPublic(true); seen[turned] = All(); c.ShowPublic(false); var back = All(); for (int i = 0; i < mine.Count; i++) { Assert.Less(Vector3.Distance(mine[i].position, back[i].position), 1e-4f, "画完要换回来"); if (turned == 1) moved = Mathf.Max(moved, Vector3.Distance(mine[i].position, seen[1][i].position)); }
                    }
                    Assert.AreEqual(seen[0].Count, seen[1].Count); Assert.Greater(moved, .2f, "自己画面里确实转了"); for (int i = 0; i < seen[0].Count; i++) { Assert.Less(Vector3.Distance(seen[0][i].position, seen[1][i].position), 1e-3f, act + " 第 " + i + " 个零件"); Assert.Less(Quaternion.Angle(seen[0][i].rotation, seen[1][i].rotation), .3f, act + " 第 " + i + " 个零件"); }
                }
        }

        struct Snap { public Vector3 Shoulder, Elbow, Wrist, Palm, Fwd, Back; public Quaternion Rot; }
        static Snap Take(HandsController c, HandSide s)
        {
            var r = c.Setup.Rig.Root; var a = c.Setup.Rig.Arm(s); Vector3 P(Transform t) => r.InverseTransformPoint(t.position);
            return new Snap { Shoulder = P(a.Shoulder), Elbow = P(a.Elbow), Wrist = P(a.Wrist), Palm = P(a.Palm), Fwd = r.InverseTransformDirection(a.Palm.forward), Back = r.InverseTransformDirection(a.Palm.up), Rot = Quaternion.Inverse(r.rotation) * a.Palm.rotation };
        }
        static void Select(HandsController c, int i) { c.Model.BeginTouch(c.Model.Hand[i].Id, HandSide.Left, c.Model.Now); c.Model.EndTouch(false, c.Model.Now); }

        // 手掌和手指的外轮廓点
        static IEnumerable<Vector3> Skin(Snap s) { yield return s.Palm; foreach (float k in new[] { -1f, 1f }) { yield return s.Palm + s.Back * (.025f * k); yield return s.Palm + Vector3.Cross(s.Back, s.Fwd) * (.05f * k); yield return s.Palm + s.Fwd * (.045f * k); } yield return s.Palm + s.Fwd * .085f; }
        /// <summary>正数是离桌子多远，负数是陷进去多深。</summary>
        static float TableGap(Vector3 p) { float r = new Vector2(p.x, p.z - SeatMetrics.SeatDistance).magnitude - SeatMetrics.TableRadius, y = Mathf.Max(p.y - SeatMetrics.TableTop, SeatMetrics.TableTop - SeatMetrics.TableThickness - p.y); return Mathf.Max(r, y); }
        readonly List<MeshCollider> skull = new List<MeshCollider>();
        /// <summary>离头表面多远。占位头是球；正式动物直接量头部网格：从外面朝头心打一条线，看表面在哪里。</summary>
        float HeadGap(HandsController c, Vector3 p)
        {
            var d = p - SeatMetrics.HeadCenter; float far = .15f; if (skull.Count == 0) return d.magnitude - far;
            var root = c.Setup.Rig.Root; Vector3 center = root.TransformPoint(SeatMetrics.HeadCenter), dir = root.TransformDirection(d.normalized); far = 0;
            foreach (var m in skull) if (m.Raycast(new Ray(center + dir * .6f, -dir), out var hit, .6f)) far = Mathf.Max(far, .6f - hit.distance); return d.magnitude - far;
        }
        static float SegmentGap(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { float m = 9; for (int i = 0; i <= 8; i++) for (int j = 0; j <= 8; j++) m = Mathf.Min(m, (Vector3.Lerp(a, b, i / 8f) - Vector3.Lerp(c, d, j / 8f)).magnitude); return m; }

        [Test] public void Path_IsSmooth_AndClearsTableAndHead([Values(0, 1, 2, 3)] int act, [Values(HandSide.Left, HandSide.Right)] HandSide side, [Values(false, true)] bool ownView)
        {
            if (ownView && act > 1) return;   // 只有抽烟和摸下巴在本人镜头里会把手挪开
            var c = Make(); c.ShowPublic(!ownView); var a = acts[act]; c.Advance(Dt); var prev = Take(c, side); float step = 0, back = 0, turn = 0, turnBack = 0, bend = 0, tableGap = 9, headGap = 9, arm = 9, reach = 0, worst = 0; Vector3 lastV = Vector3.zero;
            Assert.IsTrue(c.Model.Press(side, a, false, c.Model.Now));
            for (int i = 0; i < 1000; i++)
            {
                bool returning = i >= 900; if (i == 900) c.Model.Release(side, a, c.Model.Now); c.Advance(Dt); var s = Take(c, side); float move = Mathf.Max((s.Elbow - prev.Elbow).magnitude, (s.Wrist - prev.Wrist).magnitude), rot = Quaternion.Angle(prev.Rot, s.Rot);
                if (returning) { back = Mathf.Max(back, move); turnBack = Mathf.Max(turnBack, rot); } else { step = Mathf.Max(step, move); turn = Mathf.Max(turn, rot); }
                bend = Mathf.Max(bend, Vector3.Angle(s.Fwd, s.Wrist - s.Elbow)); reach = Mathf.Max(reach, (s.Wrist - s.Shoulder).magnitude);
                bool look = skull.Count == 0 || i % 4 == 0; foreach (var p in Skin(s)) { tableGap = Mathf.Min(tableGap, TableGap(p)); if (look && HeadGap(c, p) is var g && g < headGap) { headGap = g; worst = i / 240f; } }
                for (int k = 0; k <= 8; k++) { var p = Vector3.Lerp(s.Elbow, s.Wrist, k / 8f); arm = Mathf.Min(arm, TableGap(p) - .035f); if (look) headGap = Mathf.Min(headGap, HeadGap(c, p) - .035f); }
                prev = s;
            }
            Debug.Log($"PAWS ik {body}{(ownView ? " 本人" : "")} {side} {a} 最快 {step / Dt:F2} 米/秒，转 {turn / Dt:F0} 度/秒，收手 {back / Dt:F1} 米/秒，腕弯 {bend:F0}，离桌 手{tableGap * 100:F1} 臂{arm * 100:F1}，离头 {headGap * 100:F1}（{worst:F2} 秒），伸到 {reach:F3}");
            Assert.Less(step / Dt, 1.6f, "按住时手肘或手腕跳了一下"); Assert.Less(turn / Dt, 420f, "手翻得太快"); Assert.Less(back, .09f, "收手时跳了一下"); Assert.Less(bend, 80f, "手腕弯过头");
            Assert.Greater(tableGap, 0, "手进了桌子"); Assert.Greater(arm, 0, "小臂进了桌子"); Assert.Greater(headGap, a == HandAction.TouchChin ? -.012f : 0, "手进了头");   // 摸下巴时指尖可以陷进毛里一点
            Assert.Less(reach, SeatMetrics.UpperArm + SeatMetrics.ForeArm, "够不着");
        }

        [Test] public void EmptyAndCarrying_TakeTheSamePath([Values(1, 2, 3)] int act, [Values(HandSide.Left, HandSide.Right)] HandSide side)
        {
            List<Snap> Run(bool carry) { var c = Make(); Select(c, 3); for (int i = 0; i < 60; i++) c.Advance(Dt); Assert.IsTrue(c.Model.Press(side, acts[act], carry, c.Model.Now)); var l = new List<Snap>(); for (int i = 0; i < 476; i++) { c.Advance(Dt); l.Add(Take(c, side)); } return l; }
            var e = Run(false); var f = Run(true); for (int i = 0; i < e.Count; i++) { Assert.Less((e[i].Wrist - f[i].Wrist).magnitude, 1e-5f, "第 " + i + " 帧"); Assert.Less((e[i].Elbow - f[i].Elbow).magnitude, 1e-5f); Assert.Less(Quaternion.Angle(e[i].Rot, f[i].Rot), .05f); }
        }

        [Test] public void BothArms_NeverTangle([Values(0, 1, 2, 3)] int left, [Values(0, 1, 2, 3)] int right)
        {
            if (left == 0 && right == 0) return; float palms = 9, arms = 9;
            foreach (float lag in new[] { 0f, .5f, 1.1f })
            {
                var c = Make(); c.Model.Press(HandSide.Left, acts[left], false, c.Model.Now); bool started = false;
                for (int i = 0; i < 260; i++) { if (!started && i / 60f >= lag) { started = true; Assert.IsTrue(c.Model.Press(HandSide.Right, acts[right], false, c.Model.Now)); } c.Advance(1f / 60); var l = Take(c, HandSide.Left); var r = Take(c, HandSide.Right); palms = Mathf.Min(palms, (l.Palm - r.Palm).magnitude); arms = Mathf.Min(arms, SegmentGap(l.Elbow, l.Wrist, r.Elbow, r.Wrist)); }
            }
            Debug.Log($"PAWS 两臂 {body} 左{acts[left]} 右{acts[right]} 掌距 {palms * 100:F1} 小臂距 {arms * 100:F1}"); Assert.Greater(palms, .075f, "两只手撞在一起"); Assert.Greater(arms, .08f, "小臂交叉");
        }

        [Test] public void CarriedCard_StaysOutOfTheTable_AndVanishesOnlyWhenHidden([Values(1, 2, 3)] int act)
        {
            var c = Make(); Select(c, 2); var card = c.Model.Selected; var t = c.GetComponentsInChildren<Transform>().First(x => x.name == "Card_" + card.Face.ArtName && x.localPosition.sqrMagnitude > 1e-6f && c.Fan.PoseOf(card).position == x.position); c.Model.Press(HandSide.Right, acts[act], true, c.Model.Now); float gap = 9;
            for (int i = 0; i < 479; i++)
            {
                c.Advance(Dt); Assert.IsTrue(t.gameObject.activeSelf); if (i < 150) continue;
                foreach (float x in new[] { -.5f, 0, .5f }) foreach (float y in new[] { -.5f, 0, .5f }) gap = Mathf.Min(gap, TableGap(c.Setup.Rig.Root.InverseTransformPoint(t.TransformPoint(new Vector3(x * SeatMetrics.CardWidth, y * SeatMetrics.CardHeight, 0)))));
            }
            Debug.Log($"PAWS 带牌 {body} {acts[act]} 牌离桌 {gap * 100:F1}"); Assert.Greater(gap, 0, "牌插进桌子"); for (int i = 0; i < 10; i++) c.Advance(Dt); Assert.AreEqual(acts[act] == HandAction.TouchChin, t.gameObject.activeSelf);
        }

        [Test] public void Fan_LeansToTheHandThatStays_AndPocketStaysCentred()
        {
            var c = Make(); float X() => c.Setup.Rig.Root.InverseTransformPoint(c.Fan.Root.position).x; void Go(float s) { for (int i = 0; i < s / Dt; i++) c.Advance(Dt); }
            Go(.2f); float middle = X(); c.Model.Press(HandSide.Left, HandAction.Smoke, false, c.Model.Now); Go(1); Assert.Greater(X() - middle, .04f, "左手离开，牌靠向右手"); c.Model.Press(HandSide.Right, HandAction.LowerHand, false, c.Model.Now); Go(1); Assert.AreEqual(middle, X(), .005f, "两手都离开，牌在正中的胸袋");
            c.Model.Release(HandSide.Left, HandAction.Smoke, c.Model.Now); Go(1); Assert.Less(X() - middle, -.04f, "右手离开，牌靠向左手"); c.Model.Release(HandSide.Right, HandAction.LowerHand, c.Model.Now); Go(1); Assert.AreEqual(middle, X(), .001f);
        }

        [Test] public void PublicView_KeepsTheCardInTheHand_AndRestores()
        {
            var c = Make(); Select(c, 2); var card = c.Model.Selected; c.Model.Press(HandSide.Left, HandAction.TouchChin, true, c.Model.Now); for (int i = 0; i < 400; i++) c.Advance(Dt);
            var palm = c.Setup.Rig.Arm(HandSide.Left).Palm; Vector3 InHand() => palm.InverseTransformPoint(c.Fan.PoseOf(card).position); Vector3 held = InHand(), own = palm.position, at = c.Fan.PoseOf(card).position;
            c.ShowPublic(true); Assert.Greater((palm.position - own).magnitude, .05f, "别人看到的手在下巴上"); Assert.Less((InHand() - held).magnitude, .001f, "牌跟着手"); c.ShowPublic(false); Assert.Less((palm.position - own).magnitude, .001f); Assert.Less((c.Fan.PoseOf(card).position - at).magnitude, .001f, "画完还原");
        }

        [Test] public void Smoke_FollowsTheSetting()
        {
            var old = GameSettings.Current;
            try
            {
                float Thickest(float setting)
                {
                    var c = Make(); GameSettings.Apply(new GameSettings { Smoke = setting }); c.Model.Press(HandSide.Left, HandAction.Smoke, false, c.Model.Now); float most = 0; var block = new MaterialPropertyBlock(); var puffs = c.Setup.Rig.Seat().GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "Smoke").ToList(); Assert.IsNotEmpty(puffs);
                    for (int i = 0; i < 260; i++) { c.Advance(1f / 60); foreach (var r in puffs) if (r.gameObject.activeSelf) { r.GetPropertyBlock(block); most = Mathf.Max(most, block.GetColor("_BaseColor").a); } } return most;
                }
                float full = Thickest(1), half = Thickest(.5f); Assert.Greater(full, .02f); Assert.AreEqual(full / 2, half, .002f); Assert.AreEqual(0, Thickest(0)); HandsModule.Register(); Assert.IsTrue(GameSettings.IsConnected("Smoke"));
            }
            finally { GameSettings.Apply(old); }
        }

        [Test] public void DraggedCard_FollowsAndLandsOnThePile()
        {
            var c = Make(); var card = c.Model.Hand[4]; c.Model.BeginTouch(card.Id, HandSide.Right, c.Model.Now); c.Model.BeginDrag(c.Model.Now); c.DragTarget = new Pose(new Vector3(.1f, 1.1f, -.45f), Quaternion.identity); var last = c.Fan.PoseOf(card).position; float jump = 0;
            for (int i = 0; i < 300; i++) { if (i == 100) c.Model.EndTouch(true, c.Model.Now); c.Advance(Dt); var p = c.Fan.PoseOf(card).position; jump = Mathf.Max(jump, (p - last).magnitude); last = p; }
            Assert.Less(jump, .03f); var pile = c.Setup.Table.PlayPile.position; Assert.Less((last - pile).magnitude, .05f); Assert.Greater(Vector3.Dot(c.Fan.PoseOf(card).rotation * Vector3.back, Vector3.up), .99f, "落桌时正面朝上"); c.ResetHands(); c.Advance(Dt); Assert.Less((c.Fan.PoseOf(card).position - c.Fan.Root.position).magnitude, .2f, "重置后牌回到手里");
        }
    }
}
