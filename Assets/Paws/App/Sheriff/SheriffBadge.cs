using System.Collections.Generic;
using UnityEngine;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>警徽：立在警长铭牌上方的金色五角星，谁当警长就摆在谁面前。</summary>
    public sealed class SheriffBadge
    {
        /// <summary>星尖到中心、离桌面多高、离桌心多远。</summary>
        const float Radius = 0.036f, Height = 0.080f, FromCentre = 0.38f;
        readonly Transform star; readonly Transform eye; readonly ITableView table;

        public SheriffBadge(ITableView t, Transform viewer)
        {
            table = t; eye = viewer; star = Prim.Node("SheriffBadge", t.SeatRoot(0)); Plate("Rim", Star(Radius, .50f, .0060f), "#6B4212", 0); Plate("Star", Star(Radius * .86f, .50f, .0086f), "#F0A92E", 0); Plate("Boss", Star(Radius * .34f, .92f, .0112f), "#FFE1A0", 0);
        }
        void Plate(string name, Mesh m, string hex, float z)
        {
            var p = Prim.Node(name, star, new Vector3(0, 0, z)); p.gameObject.AddComponent<MeshFilter>().sharedMesh = m; p.gameObject.AddComponent<MeshRenderer>().sharedMaterial = PawsMat.Lit(hex, .45f);
        }

        public void Show(bool on) { if (star.gameObject.activeSelf != on) star.gameObject.SetActive(on); }
        public void PlaceAt(int seat)
        {
            star.SetParent(table.SeatRoot(seat), false); star.localPosition = new Vector3(0, SeatMetrics.TableTop + Height, SeatMetrics.SeatDistance - FromCentre); if (eye == null) return;
            var d = star.position - eye.position; d.y = 0; if (d.sqrMagnitude > 1e-6f) star.rotation = Quaternion.LookRotation(d);
        }

        /// <summary>厚的五角星。inner 是凹角的半径占星尖的几成。</summary>
        static Mesh Star(float r, float inner, float thick)
        {
            var v = new List<Vector3>(); var t = new List<int>(); var o = new Vector2[10]; for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2 - i * Mathf.PI / 5; o[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i % 2 == 0 ? r : r * inner); }
            for (int i = 0; i < 10; i++)
            {
                Vector2 a = o[i], b = o[(i + 1) % 10]; float h = thick / 2;
                void Tri(Vector3 p, Vector3 q, Vector3 s) { int n = v.Count; v.Add(p); v.Add(q); v.Add(s); t.Add(n); t.Add(n + 1); t.Add(n + 2); }
                Tri(new Vector3(0, 0, -h), new Vector3(a.x, a.y, -h), new Vector3(b.x, b.y, -h)); Tri(new Vector3(0, 0, h), new Vector3(b.x, b.y, h), new Vector3(a.x, a.y, h));
                Tri(new Vector3(a.x, a.y, -h), new Vector3(a.x, a.y, h), new Vector3(b.x, b.y, h)); Tri(new Vector3(a.x, a.y, -h), new Vector3(b.x, b.y, h), new Vector3(b.x, b.y, -h));
            }
            var m = new Mesh { name = "SheriffStar", hideFlags = HideFlags.DontSave }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
    }
}
