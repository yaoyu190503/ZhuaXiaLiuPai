using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Paws.Characters;
using Paws.Core;
using Paws.Shared;

namespace Paws.Tests.Characters
{
    public class AnimalTests
    {
        GameObject seat;
        [SetUp] public void Up() { seat = new GameObject("Seat"); seat.transform.SetPositionAndRotation(new Vector3(1, 0, 2), Quaternion.Euler(0, 72, 0)); }
        [TearDown] public void Down() => UnityEngine.Object.DestroyImmediate(seat);
        static string[] Ids => AnimalCatalog.All.Select(a => a.Id).ToArray();
        ICharacterRig Make(string id) => new AnimalFactory().Create(id, seat.transform, 0);
        static int Triangles(Component root, bool fur = false) => root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Fur" == fur).Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (int)f.sharedMesh.GetIndexCount(i)) / 3);

        [Test] public void Catalog_Has20_UniqueAndComplete()
        {
            var all = AnimalCatalog.All; Assert.AreEqual(Enumerable.Range(1, 20).ToArray(), all.Select(a => a.Number).ToArray());
            Assert.AreEqual(20, all.Select(a => a.Id).Distinct().Count()); Assert.AreEqual(20, all.Select(a => a.DisplayName).Distinct().Count());
            foreach (var a in all)
            {
                foreach (var s in new[] { a.Id, a.DisplayName, a.Trait, a.Head, a.Ears, a.Muzzle }) Assert.IsNotEmpty(s, a.Id);
                foreach (var h in new[] { a.Fur, a.FurLight, a.Accent, a.Paw, a.Cloth, a.Scarf }) Assert.IsTrue(ColorUtility.TryParseHtmlString(h, out _), a.Id + " " + h);
            }
        }
        [Test] public void Colours_TellAnimalsApart()
        {
            float D(string a, string b) { Color x = PawsMat.Hex(a), y = PawsMat.Hex(b); return new Vector3(x.r - y.r, x.g - y.g, x.b - y.b).magnitude; }
            var l = AnimalCatalog.All; for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) Assert.Greater(D(l[i].Fur, l[j].Fur) + D(l[i].Cloth, l[j].Cloth) + D(l[i].Scarf, l[j].Scarf), .55f, l[i].Id + " / " + l[j].Id);
        }
        [Test] public void Rig_MatchesConvention([ValueSource(nameof(Ids))] string id)
        {
            var r = Make(id); var stub = new StubRig(id, seat.transform); Assert.AreEqual(id, r.AnimalId);
            foreach (RigAnchor a in Enum.GetValues(typeof(RigAnchor))) Assert.IsNotNull(r.Anchor(a), a.ToString());
            foreach (HandSide s in Enum.GetValues(typeof(HandSide)))
            {
                var a = r.Arm(s); var b = stub.Arm(s); Assert.AreEqual(SeatMetrics.UpperArm, Vector3.Distance(a.Shoulder.position, a.Elbow.position), 1e-4f); Assert.AreEqual(SeatMetrics.ForeArm, Vector3.Distance(a.Elbow.position, a.Wrist.position), 1e-4f);
                foreach (var (x, y) in new[] { (a.Shoulder, b.Shoulder), (a.Elbow, b.Elbow), (a.Wrist, b.Wrist), (a.Palm, b.Palm), (a.CardGrip, b.CardGrip), (a.CigaretteGrip, b.CigaretteGrip) }) { Assert.Less((x.position - y.position).magnitude, 1e-4f, x.name); Assert.Less(Quaternion.Angle(x.rotation, y.rotation), .1f, x.name); }
                Assert.AreEqual(5, a.Fingers.Length); float m = s == HandSide.Right ? 1 : -1;
                var order = a.Fingers.OrderBy(f => a.Palm.InverseTransformPoint(f.position).x * m).Select(f => f.name).ToList(); Assert.Greater(order.IndexOf("Thumb"), 1, "动作组按 X 找食指和中指，拇指不能插队"); foreach (var f in a.Fingers) Assert.Less(Quaternion.Angle(f.localRotation, Quaternion.identity), .01f);
                foreach (var f in a.Fingers) { var tip = f.TransformPoint(Vector3.forward * .05f); f.localRotation = Quaternion.Euler(60, 0, 0); Assert.Less(a.Palm.InverseTransformPoint(f.TransformPoint(Vector3.forward * .05f)).y, a.Palm.InverseTransformPoint(tip).y - .01f, "正转应当往掌心弯 " + f.name); }
            }
            Debug.Log("PAWS tris " + id + " " + Triangles(r.Root) + " = " + string.Join(" ", r.Root.GetComponentsInChildren<MeshFilter>(true).GroupBy(f => f.sharedMesh.name).Select(g => g.Key + ":" + g.Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (int)f.sharedMesh.GetIndexCount(i)) / 3))));
            Assert.Less(Triangles(r.Root), 18000); int fur = Triangles(r.Root, true); Debug.Log("PAWS fur " + id + " " + string.Join(" ", r.Root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Fur").GroupBy(f => f.sharedMesh.name.Split('_')[1]).Select(g => g.Key + ":" + g.Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (int)f.sharedMesh.GetIndexCount(i)) / 3)))); Assert.Less(fur, 400000); Assert.AreEqual(id != "frog", fur > 0, "只有蛙没有毛"); foreach (var m in r.Root.GetComponentsInChildren<MeshRenderer>(true).SelectMany(x => x.sharedMaterials)) Assert.IsNotNull(m);
        }
        /// <summary>用头壳三角面算环绕数：1 是里面，0 是外面。不依赖造型用的距离场。</summary>
        static float Winding(Mesh m, Vector3 p)
        {
            var v = m.vertices; var t = m.triangles; double sum = 0;
            for (int i = 0; i < t.Length; i += 3) { Vector3 a = v[t[i]] - p, b = v[t[i + 1]] - p, c = v[t[i + 2]] - p; float A = a.magnitude, B = b.magnitude, C = c.magnitude; sum += 2 * Math.Atan2(Vector3.Dot(a, Vector3.Cross(b, c)), A * B * C + Vector3.Dot(a, b) * C + Vector3.Dot(b, c) * A + Vector3.Dot(c, a) * B); }
            return (float)(sum / (4 * Math.PI));
        }
        [Test] public void Anchors_SitOnHeadSurface([ValueSource(nameof(Ids))] string id)
        {
            var r = Make(id); var skin = Shape.Blob(Ink.Fur, HeadModel.For(AnimalCatalog.Find(id)).Field, HeadModel.Cell, HeadModel.Behind).ToMesh("t", out _); Assert.Greater(Winding(skin, Vector3.zero), .9f, "头中心应当在里面");
            foreach (var a in new[] { RigAnchor.Mouth, RigAnchor.Chin, RigAnchor.NapeLeft, RigAnchor.NapeRight })
            {
                var p = r.Head.InverseTransformPoint(r.Anchor(a).position); Assert.Less(Winding(skin, p), .5f, id + " 的 " + a + " 埋在头里"); Assert.Less(skin.vertices.Min(q => (q - p).magnitude), .02f, id + " 的 " + a + " 离头太远");
                var seatPos = r.Root.InverseTransformPoint(r.Anchor(a).position); var sh = SeatMetrics.For(SeatMetrics.Shoulder, a == RigAnchor.NapeLeft ? HandSide.Left : HandSide.Right); Assert.Less((seatPos - sh).magnitude, (SeatMetrics.UpperArm + SeatMetrics.ForeArm) * .95f, id + " 的 " + a + " 够不着");
            }
            UnityEngine.Object.DestroyImmediate(skin);
        }
        /// <summary>耳朵、角、刺都低于离地 1.6 米的灯罩口（留 10 厘米），左右也不比肩膀宽，不然会挡住邻座。</summary>
        [Test] public void Head_StaysInsideItsSpace([ValueSource(nameof(Ids))] string id)
        {
            var r = Make(id); var m = r.Head.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "Shell").sharedMesh.bounds; float top = SeatMetrics.HeadCenter.y + m.max.y;
            Debug.Log($"PAWS size {id} top {top:F3} half-width {Mathf.Max(m.max.x, -m.min.x):F3}"); Assert.Less(top, 1.50f); Assert.Less(Mathf.Max(m.max.x, -m.min.x), .27f); Assert.Less(m.max.z, SeatMetrics.Fan.z - SeatMetrics.HeadCenter.z - .12f, "口鼻不能伸到自己的牌扇里");
        }
        /// <summary>手摸后颈时牌在头后面露出多少：从 4–6 人桌的每个别人眼睛往牌上打 35 条线，数没被头挡住的。取所有人的平均。</summary>
        static float NapeCardSeen(ICharacterRig r, HandSide side)
        {
            var mesh = r.Head.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "Shell").sharedMesh; var v = mesh.vertices; var t = mesh.triangles; float m = side == HandSide.Right ? 1 : -1, sum = 0; int people = 0;
            var at = r.Head.InverseTransformPoint(r.Anchor(side == HandSide.Right ? RigAnchor.NapeRight : RigAnchor.NapeLeft).position) + new Vector3(m * .05f, .005f, -.045f);
            for (int n = 4; n <= 6; n++) for (int s = 1; s < n; s++)
            {
                var me = SeatMetrics.Seat(0, n); var p = SeatMetrics.Seat(s, n); var eye = Quaternion.Inverse(me.rotation) * (p.position + p.rotation * SeatMetrics.Eye - me.position) - SeatMetrics.HeadCenter; int seen = 0;
                for (int i = 0; i < 35; i++)
                {
                    var q = at + new Vector3((i % 5 - 2) * .02f, (i / 5 - 3) * .02f, 0); var d = q - eye; bool hit = false;
                    for (int k = 0; k < t.Length && !hit; k += 3)
                    {
                        Vector3 a = v[t[k]], e1 = v[t[k + 1]] - a, e2 = v[t[k + 2]] - a, h = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, h); if (Mathf.Abs(det) < 1e-12f) continue; var o = eye - a; float u = Vector3.Dot(o, h) / det; if (u < 0 || u > 1) continue;
                        var g = Vector3.Cross(o, e1); float w = Vector3.Dot(d, g) / det; if (w < 0 || u + w > 1) continue; float x = Vector3.Dot(e2, g) / det; hit = x > 0 && x < 1;
                    }
                    if (!hit) seen++;
                }
                sum += seen / 35f; people++;
            }
            return sum / people;
        }
        [Test] public void NapeCard_NoAnimalHidesItMuchBetter()
        {
            var got = Ids.ToDictionary(i => i, i => { var r = Make(i); return Mathf.Min(NapeCardSeen(r, HandSide.Left), NapeCardSeen(r, HandSide.Right)); }); Debug.Log("PAWS nape " + string.Join(" ", got.OrderBy(x => x.Value).Select(x => x.Key + ":" + x.Value.ToString("F2"))));
            float usual = got.Values.OrderBy(x => x).ElementAt(10); foreach (var g in got) { Assert.Greater(g.Value, .25f, g.Key + " 把牌全挡住了"); Assert.Greater(g.Value, usual - .25f, g.Key + " 比别的动物更能遮牌"); }
        }
        ICharacterRig Dressed(string id, AnimalLook l) => new AnimalFactory().Create(id, seat.transform, 0, l);
        static string[] Except(System.Collections.Generic.IEnumerable<LookItem> l) => l.Select(x => x.Id).Where(x => x != "").ToArray();
        /// <summary>每顶帽子戴在每只动物上，耳朵调到最大也不能顶到灯；第一人称全部藏起来；锚点不许跟着变。</summary>
        [Test] public void Looks_FitEveryAnimal([ValueSource(nameof(Ids))] string id)
        {
            var plain = Make(id); var hats = Except(LookCatalog.Hats); string rings = "", tall = "";
            for (int i = 0; i < hats.Length; i++)
            {
                float big = i % 2 == 0 ? 1 : 0; var l = AnimalLook.Clean(new AnimalLook { Hat = hats[i], Earring = Except(LookCatalog.Earrings)[i % 4], Glasses = Except(LookCatalog.Glasses)[i % 3], Neck = Except(LookCatalog.Necks)[i % 4], Outfit = LookCatalog.Outfits[i % 4].Id, Eyes = big * 9, Nose = big * 9, Ears = big * 9 }); var r = Dressed(id, l);
                foreach (var part in new[] { "Hat", "Earring", "Glasses", "Neck" }) Assert.IsTrue(r.Root.GetComponentsInChildren<MeshFilter>().Any(f => f.name == part && f.sharedMesh.vertexCount > 20), part + " 没戴上");
                foreach (RigAnchor a in Enum.GetValues(typeof(RigAnchor))) { float off = (r.Anchor(a).position - plain.Anchor(a).position).magnitude; Assert.Less(off, .012f, hats[i] + " 让锚点跑了 " + a); }
                float top = r.Root.GetComponentsInChildren<Renderer>().Max(x => x.bounds.max.y); tall += hats[i] + ":" + top.ToString("F2") + " "; Assert.Less(top, 1.50f, hats[i] + " 太高了"); foreach (var e in r.Root.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Earring")) { var p = r.Head.InverseTransformPoint(e.transform.position); if (i == 0) rings += p.ToString("F3"); Assert.Greater(Mathf.Abs(p.x), .03f); }
                r.SetFirstPerson(true); Assert.IsFalse(r.Root.GetComponentsInChildren<Renderer>().Any(x => x.enabled && x.gameObject.activeInHierarchy && new[] { "Hat", "Earring", "Glasses", "Neck", "Shell" }.Contains(x.name)), "自己的画面里不能有帽子"); UnityEngine.Object.DestroyImmediate(r.Root.gameObject);
            }
            Debug.Log("PAWS look " + id + " " + tall + " ear " + rings);
        }
        /// <summary>打扮只管好看：换了五官和帽子，后颈藏的牌被人看见的多少几乎不变。</summary>
        [Test] public void Looks_DoNotHelpHiding()
        {
            string log = ""; foreach (var id in Ids) { float Worst(ICharacterRig r) => Mathf.Min(NapeCardSeen(r, HandSide.Left), NapeCardSeen(r, HandSide.Right)); float was = Worst(Make(id)), big = Worst(Dressed(id, AnimalLook.Clean(new AnimalLook { Eyes = 9, Nose = 9, Ears = 9 }))), small = Worst(Dressed(id, AnimalLook.Clean(new AnimalLook { Eyes = .1f, Nose = .1f, Ears = .1f }))); log += id + ":" + was.ToString("F2") + "/" + big.ToString("F2") + "/" + small.ToString("F2") + " "; Assert.Less(Mathf.Abs(big - was), .10f, id); Assert.Less(Mathf.Abs(small - was), .10f, id); }
            Debug.Log("PAWS look nape " + log);
        }
        [Test] public void CustomHeads_AreFreed()
        {
            for (int i = 0; i < 14; i++) { var r = Dressed("fox", new AnimalLook { Eyes = .8f + i % 10 * .05f, Nose = i < 10 ? 1 : 1.2f, Glasses = "round" }); UnityEngine.Object.DestroyImmediate(r.Root.gameObject); } Assert.Less(MeshBank.CustomCount, 16, "来回拖滑条不能越攒越多");
        }
        /// <summary>开局现算六只动物的网格要多久。只打印，不设上限，换电脑会变。</summary>
        [Test] public void MeshBuildTime_IsLogged()
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); foreach (var a in AnimalCatalog.All.Take(6)) HeadModel.For(a).Build(); long heads = w.ElapsedMilliseconds; w.Restart();
            BodyShapes.BuildTorso(); BodyShapes.BuildScarf(); BodyShapes.BuildUpper(); BodyShapes.BuildFore(); BodyShapes.BuildPalm(1); BodyShapes.BuildPalm(-1); Debug.Log("PAWS build ms: 6 heads " + heads + ", shared body " + w.ElapsedMilliseconds); foreach (var a in AnimalCatalog.All) { w.Restart(); var h = HeadModel.For(a); var c = h.BuildCoat(); long one = w.ElapsedMilliseconds; w.Restart(); if (!c.Empty) c.ToMesh("x", out _); Debug.Log("PAWS coat ms " + a.Id + " head " + one + " mesh " + w.ElapsedMilliseconds + " tris " + c.TriangleCount); } Assert.Pass();
        }
        [Test] public void FirstPerson_HidesHead_KeepsArms([ValueSource(nameof(Ids))] string id)
        {
            var r = Make(id); r.SetFirstPerson(true); var on = r.Root.GetComponentsInChildren<MeshRenderer>(false);
            Assert.IsEmpty(r.Head.GetComponentsInChildren<MeshRenderer>(false)); Assert.IsFalse(on.Any(x => x.name == "Scarf")); Assert.IsTrue(on.Any(x => x.name == "Torso"));
            foreach (HandSide s in Enum.GetValues(typeof(HandSide))) Assert.AreEqual(8, r.Arm(s).Shoulder.GetComponentsInChildren<MeshRenderer>(false).Count(x => x.name != "Fur"));
            r.SetFirstPerson(false); Assert.IsNotEmpty(r.Head.GetComponentsInChildren<MeshRenderer>(false));
        }
    }
}
