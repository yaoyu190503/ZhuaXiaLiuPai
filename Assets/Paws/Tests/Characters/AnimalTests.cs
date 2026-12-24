using System;
using System.Collections.Generic;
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
            Assert.Less(Triangles(r.Root), 48000); int fur = Triangles(r.Root, true); Debug.Log("PAWS fur " + id + " " + string.Join(" ", r.Root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Fur").GroupBy(f => f.sharedMesh.name.Split('_')[1]).Select(g => g.Key + ":" + g.Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (int)f.sharedMesh.GetIndexCount(i)) / 3)))); Assert.Less(fur, 400000); Assert.AreEqual(id != "frog", fur > 0, "只有蛙没有毛"); foreach (var m in r.Root.GetComponentsInChildren<MeshRenderer>(true).SelectMany(x => x.sharedMaterials)) Assert.IsNotNull(m);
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
            var r = Make(id); var m = Skull(r).bounds; float top = SeatMetrics.HeadCenter.y + m.max.y;
            Debug.Log($"PAWS size {id} top {top:F3} half-width {Mathf.Max(m.max.x, -m.min.x):F3}"); Assert.Less(top, 1.50f); Assert.Less(Mathf.Max(m.max.x, -m.min.x), .27f); Assert.Less(m.max.z, SeatMetrics.Fan.z - SeatMetrics.HeadCenter.z - .12f, "口鼻不能伸到自己的牌扇里");
        }
        /// <summary>头壳加两只耳朵，头部坐标。</summary>
        static Mesh Skull(ICharacterRig r)
        {
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave }; var all = r.Head.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Shell" || f.name == "Snout" || f.name == "Ear").SelectMany(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Select(i => new CombineInstance { mesh = f.sharedMesh, subMeshIndex = i, transform = r.Head.worldToLocalMatrix * f.transform.localToWorldMatrix })).ToArray(); m.CombineMeshes(all); return m;
        }
        /// <summary>手摸后颈时牌在头后面露出多少：从 4–6 人桌的每个别人眼睛往牌上打 35 条线，数没被头挡住的。取所有人的平均。</summary>
        static float NapeCardSeen(ICharacterRig r, HandSide side)
        {
            var mesh = Skull(r); var v = mesh.vertices; var t = mesh.triangles; float m = side == HandSide.Right ? 1 : -1, sum = 0; int people = 0;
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
                float big = i % 2 == 0 ? 1 : 0; var l = AnimalLook.Clean(new AnimalLook { Hat = hats[i], Earring = Except(LookCatalog.Earrings)[i % 4], Glasses = Except(LookCatalog.Glasses)[i % 3], Neck = Except(LookCatalog.Necks)[i % 4], Outfit = LookCatalog.Outfits[(i + 1) % LookCatalog.Outfits.Count].Id, Eyes = big * 9, Nose = big * 9, Ears = big * 9 }); var r = Dressed(id, l);
                foreach (var part in new[] { "Hat", "Earring", "Glasses", "Neck" }) if (part != "Neck" || l.Neck != "bare") Assert.IsTrue(r.Root.GetComponentsInChildren<MeshFilter>().Any(f => f.name == part && f.sharedMesh.vertexCount > 20), part + " 没戴上");
                foreach (RigAnchor a in Enum.GetValues(typeof(RigAnchor))) { float off = (r.Anchor(a).position - plain.Anchor(a).position).magnitude; Assert.Less(off, .012f, hats[i] + " 让锚点跑了 " + a); }
                float top = r.Root.GetComponentsInChildren<MeshFilter>().Max(f => { if (f.name == "Ear" || f.transform.parent.name == "Ear") return f.sharedMesh.vertices.Max(v => f.transform.TransformPoint(v).y); var b = f.sharedMesh.bounds; return Enumerable.Range(0, 8).Max(j => f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((j & 1) * 2 - 1, (j & 2) - 1, (j & 4) / 2 - 1))).y); }); tall += hats[i] + ":" + top.ToString("F2") + " "; Assert.Less(top, 1.50f, hats[i] + " 太高了"); foreach (var e in r.Root.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Earring")) { var p = r.Head.InverseTransformPoint(e.transform.position); if (i == 0) rings += p.ToString("F3"); Assert.Greater(Mathf.Abs(p.x), .03f); }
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
            for (int i = 0; i < 14; i++) { var r = Dressed("fox", new AnimalLook { Eyes = .8f + i % 10 * .05f, Nose = i < 10 ? 1 : 1.2f, Glasses = "round" }); UnityEngine.Object.DestroyImmediate(r.Root.gameObject); } Assert.Less(MeshBank.CustomCount, 40, "来回拖滑条不能越攒越多");
        }
        /// <summary>每只动物轮着穿三件，九件都有人穿：手和胳膊一样长、身子不变胖、口袋前面没有毛盖住牌、袖子里不长毛。</summary>
        [Test] public void Outfits_FitEveryAnimal([ValueSource(nameof(Ids))] string id)
        {
            int n = AnimalCatalog.Find(id).Number, all = LookCatalog.Outfits.Count; Assert.AreEqual(9, all); var plain = Make(id);
            for (int k = 0; k < 3; k++)
            {
                string wear = LookCatalog.Outfits[(n + k * 3) % all].Id; var r = Dressed(id, new AnimalLook { Outfit = wear, Neck = "bare" }); Mesh Named(string s, bool fur) => r.Root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh.name.StartsWith(s) && f.name == "Fur" == fur).Select(f => f.sharedMesh).FirstOrDefault();
                foreach (HandSide s in Enum.GetValues(typeof(HandSide))) { var a = r.Arm(s); var b = plain.Arm(s); Assert.Less((a.Wrist.position - b.Wrist.position).magnitude, 1e-4f); Assert.Less((a.CardGrip.position - b.CardGrip.position).magnitude, 1e-4f); }
                var body = Named("body_torso", false); Assert.IsNotNull(body, wear); Assert.Less(body.vertices.Where(p => p.y > .74f).Max(p => Mathf.Abs(p.x)), .232f, wear + " 桌面以上太宽"); Assert.Less(Triangles(r.Root), 48000, wear); Assert.AreEqual(wear, new AnimalLook { Outfit = wear }.OutfitFor(AnimalCatalog.Find(id)));
                var fur = Named("fur_torso", true); if (id == "frog") { Assert.IsNull(fur); UnityEngine.Object.DestroyImmediate(r.Root.gameObject); continue; }
                if (fur != null) Assert.IsFalse(fur.vertices.Any(p => p.z > .05f && Mathf.Abs(p.x) < Tailor.PocketHalf - .012f && p.y > Tailor.PocketBottom + .012f && p.y < Tailor.PocketTop && BodyShapes.Torso.At(p) > .007f), id + " 的毛盖住了 " + wear + " 的口袋");
                var up = Named("fur_upper", true); if (Tailor.SleeveOf(wear) == Sleeve.Long) Assert.IsNull(up, "长袖里不长毛"); else { Assert.IsNotNull(up, wear); if (Tailor.SleeveOf(wear) == Sleeve.Short) Assert.Greater(up.bounds.min.z, Tailor.SleeveEnd - .02f, "短袖里不长毛"); }
                UnityEngine.Object.DestroyImmediate(r.Root.gameObject);
            }
        }
        /// <summary>头猛地一转，耳朵落在后面，停下以后还晃几下，然后安静下来。画面快慢不影响晃多大。</summary>
        [Test] public void Ears_SwayWhenHeadTurns([ValueSource(nameof(Ids))] string id)
        {
            float Shake(float fps, out float still, out float after, out int swings)
            {
                var r = Make(id); var e = r.Root.GetComponentInChildren<EarLife>(); float dt = 1 / fps, most = 0, was = 0, rise = 0; after = 0; swings = 0; for (float t = 0; t < .5f; t += dt) e.Advance(dt, false); still = Mathf.Max(e.Bent(0), e.Bent(1));
                for (float t = 0; t < 2.6f; t += dt) { r.Head.localRotation = Quaternion.Euler(0, 55 * Mathf.SmoothStep(0, 1, t / .22f), 0); e.Advance(dt, false); float b = e.Bent(0); most = Mathf.Max(most, b); if (t > .24f && b < was && rise > 0 && was > .8f) swings++; rise = b - was; was = b; if (t > 2.3f) after = Mathf.Max(after, b); }
                UnityEngine.Object.DestroyImmediate(r.Root.gameObject); return most;
            }
            if (AnimalCatalog.Find(id).Ears == "none") { Assert.IsNull(Make(id).Root.GetComponentInChildren<EarLife>(), "没有外耳"); return; }
            var rig = Make(id); Assert.AreEqual(2, rig.Root.GetComponentInChildren<EarLife>().Count); float a = Shake(60, out float still, out float after, out int swings), slow = Shake(30, out _, out _, out _), fast = Shake(144, out _, out _, out _);
            Debug.Log($"PAWS ears {id} 甩头歪 {a:F1} 度（30 帧 {slow:F1}，144 帧 {fast:F1}），停下后又晃 {swings} 下"); Assert.Less(still, .1f, "不动时要停在原位"); Assert.Greater(a, 5, "看不出在晃"); Assert.Less(a, 62, "甩得太过"); Assert.GreaterOrEqual(swings, 1, "停下后要再晃一下"); Assert.Less(after, 1.2f, "两秒后要停下"); Assert.Less(Mathf.Abs(slow - fast), a * .25f, "画面快慢不该影响");
        }
        /// <summary>鼻头和耳朵一样：头一转先落在后面，再弹回来晃几下，两秒后停住；快慢不看帧数；切口两边对得上，不会裂开。</summary>
        [Test] public void Nose_WobblesWhenHeadTurns([ValueSource(nameof(Ids))] string id)
        {
            float Shake(float fps, out float still, out float after, out int swings)
            {
                var r = Make(id); var e = r.Root.GetComponentInChildren<NoseLife>(); float dt = 1 / fps, most = 0, was = 0, rise = 0; after = 0; swings = 0; for (float t = 0; t < .5f; t += dt) e.Advance(dt, false); still = e.Off;
                for (float t = 0; t < 2.6f; t += dt) { r.Head.localRotation = Quaternion.Euler(0, 55 * Mathf.SmoothStep(0, 1, t / .22f), 0); e.Advance(dt, false); float b = e.Off; most = Mathf.Max(most, b); if (t > .24f && b < was && rise > 0 && was > .0008f) swings++; rise = b - was; was = b; if (t > 2.3f) after = Mathf.Max(after, b); }
                UnityEngine.Object.DestroyImmediate(r.Root.gameObject); return most;
            }
            float a = Shake(60, out float still, out float after, out int swings), slow = Shake(30, out _, out _, out _), fast = Shake(144, out _, out _, out _); var rig = Make(id); var nose = rig.Root.GetComponentInChildren<NoseLife>(); float size = nose.Size;
            Debug.Log($"PAWS nose {id} 甩头偏 {a * 1000:F1} 毫米（鼻子半宽 {size * 1000:F0}），停下后又晃 {swings} 下"); Assert.Less(still, .0002f); Assert.Greater(a, size * .35f, "看不出在晃"); Assert.Less(a, size * .7f, "甩得太过"); Assert.GreaterOrEqual(swings, 2); Assert.Less(after, size * .1f, "两秒后要停下"); Assert.Less(Mathf.Abs(slow - fast), a * .25f);
            // 自己会嗅，一分钟好几次，嗅完回原位
            int sniffs = 0; bool up = false; for (int i = 0; i < 3600; i++) { nose.Advance(1 / 60f); bool now = nose.Off > size * .12f; if (now && !up) sniffs++; up = now; } Assert.That(sniffs, Is.InRange(8, 90)); 
            // 骨头：鼻头整块动，外圈的点一点不动，而且每个外圈的点在头壳上都有同一个点
            var skins = rig.Head.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(x => x.name == "Snout" || x.transform.parent.name == "Snout").ToList(); Assert.IsTrue(skins.Any(x => x.name == "Snout")); int points = 0; foreach (var f in skins) { var m = f.sharedMesh; points += m.vertexCount; Assert.AreEqual(2, m.bindposes.Length); Assert.AreEqual(m.vertexCount, m.boneWeights.Length); Assert.IsTrue(m.boneWeights.Any(w => w.weight1 > .95f)); } Debug.Log("PAWS nose " + id + " 跟着晃的点 " + points); Assert.Less(points, 40000, "太多了会拖慢电脑");
            var skin = skins.First(x => x.name == "Snout").sharedMesh; var shell = new HashSet<Vector3Int>(rig.Head.Find("Shell").GetComponent<MeshFilter>().sharedMesh.vertices.Select(p => Vector3Int.RoundToInt(p * 20000))); var v = skin.vertices; var b4 = skin.boneWeights; int rim = Enumerable.Range(0, v.Length).Count(i => shell.Contains(Vector3Int.RoundToInt(v[i] * 20000))); Assert.Greater(rim, 12); Assert.IsTrue(Enumerable.Range(0, v.Length).Where(i => shell.Contains(Vector3Int.RoundToInt(v[i] * 20000))).All(i => b4[i].weight1 == 0), "接缝要焊住");
        }
        /// <summary>闭着时完全不显示；有声音就张开，越响越大，停了就合上；快慢不看帧数；张开的地方在脸外面，不会被埋住。</summary>
        [Test] public void Mouth_OpensWithTheVoice([ValueSource(nameof(Ids))] string id)
        {
            var r = Make(id); var m = r.Root.GetComponentInChildren<MouthLife>(); Assert.IsNotNull(m); var skin = r.Root.GetComponentsInChildren<SkinnedMeshRenderer>().First(x => x.name == "Talk"); Assert.IsFalse(skin.enabled); m.Advance(.1f); Assert.IsFalse(skin.enabled, "不说话时脸和以前一样"); Assert.AreEqual(2, skin.sharedMesh.blendShapeCount);
            float Say(float loud, float seconds, int fps) { m.Hold(0, 0); for (int i = 0; i < Mathf.RoundToInt(seconds * fps); i++) { if (loud > 0) m.Say(loud, .8f); m.Advance(1f / fps); } return m.Open; }
            float soft = Say(.2f, .3f, 60), full = Say(1, .3f, 60); Assert.That(soft, Is.InRange(.2f, .6f)); Assert.Greater(full, .95f); Assert.IsTrue(skin.enabled); Assert.AreEqual(Say(1, .05f, 60), Say(1, .05f, 240), .02f); Say(1, .3f, 60); for (int i = 0; i < 36; i++) m.Advance(1 / 60f); Assert.AreEqual(0, m.Open); Assert.IsFalse(skin.enabled);
            var head = HeadModel.For(AnimalCatalog.Find(id)); var baked = new Mesh(); float[] low = new float[2], wide = new float[2]; for (int k = 0; k < 2; k++) { m.Hold(1, k); skin.BakeMesh(baked, true); var v = baked.vertices.Select(p => r.Head.InverseTransformPoint(skin.transform.TransformPoint(p))).ToArray(); low[k] = head.Mouth.y - v.Min(p => p.y); wide[k] = v.Max(p => p.x) - v.Min(p => p.x); var inside = baked.GetTriangles(baked.subMeshCount - 2).Distinct().Select(i => v[i]).ToArray(); Assert.Less(inside.Count(p => head.Field.At(p) < .0005f) / (float)inside.Length, .06f, "嘴里面埋进脸里了"); }
            Debug.Log("PAWS mouth " + id + " 张开往下 " + (low[0] * 1000).ToString("0") + " 毫米，宽 " + (wide[0] * 1000).ToString("0") + "，收圆后宽 " + (wide[1] * 1000).ToString("0")); Assert.That(low[0], Is.InRange(.018f, .075f)); Assert.Less(wide[1], wide[0] * .85f); UnityEngine.Object.DestroyImmediate(baked);
        }
        /// <summary>坐着不动时耳朵也时不时动一下，两只不是一起动；换座位不会把耳朵甩飞；耳根焊在头上。</summary>
        [Test] public void Ears_FidgetOnTheirOwn([ValueSource(nameof(Ids))] string id)
        {
            if (AnimalCatalog.Find(id).Ears == "none") return; var r = Make(id); var e = r.Root.GetComponentInChildren<EarLife>(); int moves = 0, alone = 0, frames = 60 * 60; bool was = false; float most = 0;
            for (int i = 0; i < frames; i++) { e.Advance(1 / 60f); bool l = e.Bent(0) > 3, x = e.Bent(1) > 3; if (l && !was) moves++; was = l; if (l != x) alone++; most = Mathf.Max(most, e.Bent(0)); }
            Assert.Greater(moves, 5, "一分钟动几下"); Assert.Greater(alone, 60, "两只耳朵要各动各的"); Assert.Less(most, 62); r.Head.localRotation = Quaternion.identity; for (int i = 0; i < 240; i++) e.Advance(1 / 60f, false);
            seat.transform.position += Vector3.right * 3; e.Advance(1 / 60f, false); Assert.Less(e.Bent(0), 62, "换座位"); Debug.Log("PAWS ears " + id + " 一分钟动 " + moves + " 下，最多歪 " + most.ToString("F0") + " 度");
            foreach (var f in r.Head.GetComponentsInChildren<SkinnedMeshRenderer>().Where(x => x.name == "Ear" || x.transform.parent.name == "Ear")) { var m = f.sharedMesh; Assert.AreEqual(4, m.bindposes.Length); Assert.AreEqual(m.vertexCount, m.boneWeights.Length); var w = m.boneWeights; var v = m.vertices; Assert.IsTrue(Enumerable.Range(0, v.Length).Where(i => v[i].y < -.002f && v[i].z < .012f && f.name == "Ear").All(i => w[i].boneIndex0 == 0 && w[i].weight0 > .98f), "耳根要焊住"); }
        }
        /// <summary>会眨眼、眨完一定睁开；眼珠一直在动又不翻白眼；有人要它看时多半看着那个人。</summary>
        [Test] public void Eyes_BlinkAndLookAround([ValueSource(nameof(Ids))] string id)
        {
            var r = Make(id); var e = r.Root.GetComponentInChildren<EyeLife>(); Assert.IsNotNull(e); Assert.AreEqual(2, e.Count); int blinks = 0, open = 0, frames = 60 * 60; float low = 99, high = -99, shut = 0, longest = 0; bool was = false;
            for (int i = 0; i < frames; i++)
            {
                e.Advance(1 / 60f); bool now = e.Shut > .95f; if (now && !was) blinks++; was = now; if (e.Shut < .05f) open++; shut = e.Shut > .05f ? shut + 1 / 60f : 0; longest = Mathf.Max(longest, shut); low = Mathf.Min(low, e.Gaze.x); high = Mathf.Max(high, e.Gaze.x);
                Assert.Less(Mathf.Abs(e.Gaze.x), 24); Assert.That(e.Gaze.y, Is.InRange(-20f, 15f));
            }
            Assert.That(blinks, Is.InRange(7, 45), "一分钟眨眼次数"); Assert.Greater(open / (float)frames, .80f, "大部分时间睁着"); Assert.Less(longest, .8f, "不能一直闭着"); Assert.Greater(high - low, 15, "眼珠没怎么动");
            var who = new GameObject("Who").transform; who.position = r.Head.TransformPoint(new Vector3(-.5f, 0, 1.6f)); ((IGaze)e).Watch = who; int seen = 0; for (int i = 0; i < frames; i++) { e.Advance(1 / 60f); if (Mathf.Abs(e.Gaze.x + 18) < 5) seen++; } UnityEngine.Object.DestroyImmediate(who.gameObject);
            Assert.Greater(seen / (float)frames, .45f, "多半看着指定的人"); Debug.Log("PAWS eyes " + id + " 一分钟眨 " + blinks + " 次，看人 " + (100 * seen / frames) + "%");
        }
        /// <summary>开局现算六只动物的网格要多久。只打印，不设上限，换电脑会变。</summary>
        [Test] public void MeshBuildTime_IsLogged()
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); foreach (var a in AnimalCatalog.All.Take(6)) HeadModel.For(a).Build(); long heads = w.ElapsedMilliseconds; w.Restart();
            var fox = AnimalBodies.For("fox"); BodyShapes.BuildTorso(fox, "vest"); BodyShapes.BuildScarf(); BodyShapes.BuildUpper(fox, "vest"); BodyShapes.BuildFore(fox, "vest"); BodyShapes.BuildPalm(1); BodyShapes.BuildPalm(-1); Debug.Log("PAWS build ms: 6 heads " + heads + ", shared body " + w.ElapsedMilliseconds); foreach (var a in AnimalCatalog.All) { w.Restart(); var h = HeadModel.For(a); var c = h.BuildCoat(); long one = w.ElapsedMilliseconds; w.Restart(); if (!c.Empty) c.ToMesh("x", out _); Debug.Log("PAWS coat ms " + a.Id + " head " + one + " mesh " + w.ElapsedMilliseconds + " tris " + c.TriangleCount); } Assert.Pass();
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
