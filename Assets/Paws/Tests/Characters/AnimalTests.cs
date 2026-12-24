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
        static int Triangles(Component root) => root.GetComponentsInChildren<MeshFilter>(true).Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (int)f.sharedMesh.GetIndexCount(i)) / 3);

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
            if (id == "fox" || id == "otter") Debug.Log("PAWS tris " + id + " " + Triangles(r.Root) + " = " + string.Join(" ", r.Root.GetComponentsInChildren<MeshFilter>(true).GroupBy(f => f.sharedMesh.name).Select(g => g.Key + ":" + g.Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (int)f.sharedMesh.GetIndexCount(i)) / 3))));
            Assert.Less(Triangles(r.Root), 15000); foreach (var m in r.Root.GetComponentsInChildren<MeshRenderer>(true).SelectMany(x => x.sharedMaterials)) Assert.IsNotNull(m);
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
                var seatPos = r.Root.InverseTransformPoint(r.Anchor(a).position); var sh = SeatMetrics.For(SeatMetrics.Shoulder, a == RigAnchor.NapeLeft ? HandSide.Left : HandSide.Right); Assert.Less((seatPos - sh).magnitude, SeatMetrics.UpperArm + SeatMetrics.ForeArm, a + " 够不着");
            }
            UnityEngine.Object.DestroyImmediate(skin);
        }
        /// <summary>开局现算六只动物的网格要多久。只打印，不设上限，换电脑会变。</summary>
        [Test] public void MeshBuildTime_IsLogged()
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); foreach (var a in AnimalCatalog.All.Take(6)) HeadModel.For(a).Build(); long heads = w.ElapsedMilliseconds; w.Restart();
            BodyShapes.BuildTorso(); BodyShapes.BuildScarf(); BodyShapes.BuildUpper(); BodyShapes.BuildFore(); BodyShapes.BuildPalm(1); BodyShapes.BuildPalm(-1); Debug.Log("PAWS build ms: 6 heads " + heads + ", shared body " + w.ElapsedMilliseconds); Assert.Pass();
        }
        [Test] public void FirstPerson_HidesHead_KeepsArms()
        {
            var r = Make("fox"); r.SetFirstPerson(true); var on = r.Root.GetComponentsInChildren<MeshRenderer>(false);
            Assert.IsEmpty(r.Head.GetComponentsInChildren<MeshRenderer>(false)); Assert.IsFalse(on.Any(x => x.name == "Scarf")); Assert.IsTrue(on.Any(x => x.name == "Torso"));
            foreach (HandSide s in Enum.GetValues(typeof(HandSide))) Assert.AreEqual(8, r.Arm(s).Shoulder.GetComponentsInChildren<MeshRenderer>(false).Length);
            r.SetFirstPerson(false); Assert.IsNotEmpty(r.Head.GetComponentsInChildren<MeshRenderer>(false));
        }
    }
}
