using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 警长的两样记号：别在胸口上的金色五角星，和头顶的一圈金光。谁当警长就戴在谁身上。
    /// 交接时警徽先跟着老警长的手走，再别到新警长胸前，见 Hand。
    /// </summary>
    public sealed class SheriffBadge
    {
        // ---- 可调，米和秒 ----
        /// <summary>星尖到中心多远；光环多大、多粗。</summary>
        const float Radius = .054f, HaloRadius = .112f, HaloThick = .0085f;
        /// <summary>光环轻轻上下浮动多少、多快；戴上时弹出来要多久。</summary>
        const float Bob = .007f, BobSpeed = 2.1f, PopSeconds = .45f;

        readonly System.Func<int, ICharacterRig> rigs; readonly Transform home; Transform star, halo; float clock, starAge = 9, haloAge = 9, haloWant = 1, haloSize = 1; int wearer = -1; bool shown = true, held;
        /// <summary>警徽现在在哪里，检查用。</summary>
        public Transform Star => star;
        public Transform Halo => halo;
        /// <summary>戴在谁身上，-1 是还没戴。交到一半时算原来那位的。</summary>
        public int Wearer => wearer;
        /// <summary>还拿在手里，没别上。</summary>
        public bool Held => held;

        public SheriffBadge(System.Func<int, ICharacterRig> rigOf, Transform at)
        {
            rigs = rigOf; home = at; Make();
        }
        /// <summary>它们挂在动物身上，动物先被拆掉时会一起没了。</summary>
        bool Gone => star == null || halo == null;
        void Make()
        {
            if (star != null) Drop(star); if (halo != null) Drop(halo); star = Prim.Node("SheriffBadge", home); halo = Prim.Node("SheriffHalo", home);
            Plate(star, "Rim", StarMesh(Radius, .52f, .0080f), PawsMat.Lit("#6B4212", .45f)); Plate(star, "Face", StarMesh(Radius * .86f, .52f, .0116f), PawsMat.Glow(PawsMat.Hex("#F0A92E"), .30f)); Plate(star, "Boss", StarMesh(Radius * .34f, .92f, .0150f), PawsMat.Glow(PawsMat.Hex("#FFE1A0"), .35f));
            Plate(halo, "Ring", Ring(HaloRadius, HaloThick, HaloThick), PawsMat.Glow(PawsMat.Hex("#FFC94A"), 1.5f)); Plate(halo, "Air", Ring(HaloRadius, HaloThick * 3.2f, HaloThick * 2.0f), PawsMat.Clear(new Color(1f, .80f, .32f, .16f)));
            foreach (var r in halo.GetComponentsInChildren<MeshRenderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
        }
        static void Drop(Transform t) { if (Application.isPlaying) Object.Destroy(t.gameObject); else Object.DestroyImmediate(t.gameObject); }
        static void Plate(Transform on, string name, Mesh m, Material mat) { var p = Prim.Node(name, on); p.gameObject.AddComponent<MeshFilter>().sharedMesh = m; p.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat; }

        public void Show(bool on) { shown = on; if (Gone) return; if (star.gameObject.activeSelf != on) star.gameObject.SetActive(on); if (halo.gameObject.activeSelf != on) halo.gameObject.SetActive(on); }
        /// <summary>直接戴到这个座位身上。pop：弹一下再停住。</summary>
        public void PlaceAt(int seat, bool pop = true) { var rig = rigs(seat); if (rig == null || rig.Root == null) return; if (Gone) { Make(); Show(shown); } bool same = wearer == seat && !held; wearer = seat; held = false; Sit(star, RigAnchor.Badge); Sit(halo, RigAnchor.Halo); haloWant = 1; if (pop && !same) { starAge = haloAge = 0; haloSize = 0; } Refresh(0); }
        void Sit(Transform t, RigAnchor where) { t.SetParent(rigs(wearer).Anchor(where), false); t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; }

        /// <summary>这个座位胸口上别警徽的地方。</summary>
        public Transform Chest(int seat) => rigs(seat).Anchor(RigAnchor.Badge);

        /// <summary>被手拿着：摆到这个位置，光环慢慢收掉。</summary>
        public void Hold(Pose at) { if (Gone) return; held = true; haloWant = 0; star.SetPositionAndRotation(at.position, at.rotation); }
        /// <summary>别上去了。</summary>
        public void Pin(int seat) => PlaceAt(seat);

        /// <summary>等大家的手和头都动完再叫。</summary>
        public void Refresh(float dt)
        {
            if (!shown || Gone) return; clock += dt; starAge += dt; haloAge += dt; bool calm = GameSettings.Current.ReduceShake; star.localScale = Vector3.one * (starAge < PopSeconds && !calm ? 1 + .55f * Mathf.Sin(Mathf.PI * starAge / PopSeconds) : 1);
            haloSize = Mathf.MoveTowards(haloSize, haloWant, dt / (haloWant > 0 ? PopSeconds : .3f)); float s = Mathf.SmoothStep(0, 1, haloSize); if (haloAge < PopSeconds * 1.6f && !calm) s *= 1 + .18f * Mathf.Sin(Mathf.PI * haloAge / (PopSeconds * 1.6f)); halo.localScale = Vector3.one * Mathf.Max(.0001f, s); halo.localPosition = new Vector3(0, calm ? 0 : Bob * Mathf.Sin(clock * BobSpeed), 0);
        }

        /// <summary>一圈管子。rx 是横着的粗细，ry 是竖着的。</summary>
        static Mesh Ring(float r, float rx, float ry)
        {
            const int n = 48, m = 10; var v = new Vector3[n * m]; var t = new int[n * m * 6]; for (int i = 0; i < n; i++) for (int j = 0; j < m; j++)
            {
                float a = i * Mathf.PI * 2 / n, b = j * Mathf.PI * 2 / m, d = r + Mathf.Cos(b) * rx; v[i * m + j] = new Vector3(Mathf.Sin(a) * d, Mathf.Sin(b) * ry, Mathf.Cos(a) * d); int i2 = (i + 1) % n, j2 = (j + 1) % m, k = (i * m + j) * 6; t[k] = i * m + j; t[k + 1] = i * m + j2; t[k + 2] = i2 * m + j; t[k + 3] = i2 * m + j; t[k + 4] = i * m + j2; t[k + 5] = i2 * m + j2;
            }
            var mesh = new Mesh { name = "SheriffHalo", hideFlags = HideFlags.DontSave, vertices = v, triangles = t }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
        /// <summary>厚的五角星。inner 是凹角的半径占星尖的几成。</summary>
        static Mesh StarMesh(float r, float inner, float thick)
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
