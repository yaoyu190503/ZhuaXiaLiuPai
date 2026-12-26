using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>
    /// 真的照得出人的镜子。在镜子背后和眼睛对称的地方放一台镜头，隔着镜框这个“窗口”往屋里看，镜面上每一点看到的正好就是镜子里该有的东西。
    /// 只在走近、而且镜子在画面里时才画，走远了不费力气。
    /// </summary>
    sealed class MirrorView : Alive
    {
        const float Near = 4.6f; public float Wide, Tall; Camera back; RenderTexture image; Material glass; Renderer face; static readonly Plane[] planes = new Plane[6];
        public static MirrorView Create(Transform parent, Vector3 centre, float w, float h)
        {
            var mesh = Shapes.Cached($"MirrorGlass{w:F2},{h:F2}", () => { var g = new Mesh(); float x = w / 2, y = h / 2; g.vertices = new[] { new Vector3(-x, -y, 0), new Vector3(x, -y, 0), new Vector3(-x, y, 0), new Vector3(x, y, 0) }; g.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) }; g.triangles = new[] { 0, 1, 2, 1, 3, 2 }; g.RecalculateNormals(); g.RecalculateBounds(); return g; });
            var t = Shapes.Put("Glass", parent, mesh, Paint.Gradient("MirrorIdle", .34f, "#2B3A3E", "#4B6064", "#5E7478"), centre, shadow: false); var v = t.gameObject.AddComponent<MirrorView>(); v.Wide = w; v.Tall = h; v.face = t.GetComponent<Renderer>(); return v;
        }
        Material idle; bool on;
        /// <summary>眼睛看得到镜子吗。</summary>
        bool Seen(Camera eyes)
        {
            var d = transform.InverseTransformPoint(eyes.transform.position); if (d.z < .12f || d.magnitude > Near) return false; GeometryUtility.CalculateFrustumPlanes(eyes, planes); return GeometryUtility.TestPlanesAABB(planes, face.bounds);
        }
        public void Look(Camera eyes)
        {
            bool want = eyes != null && GameSettings.Current.Quality > 0 && Seen(eyes); if (want != on) { on = want; if (idle == null) idle = face.sharedMaterial; if (want) Ready(); face.sharedMaterial = want ? glass : idle; if (back != null) back.enabled = want; } if (!want) return;
            var p = transform.InverseTransformPoint(eyes.transform.position); float n = p.z; back.transform.SetPositionAndRotation(transform.TransformPoint(new Vector3(p.x, p.y, -n)), transform.rotation);
            back.nearClipPlane = n; back.farClipPlane = n + 16; back.projectionMatrix = Matrix4x4.Frustum(-Wide / 2 - p.x, Wide / 2 - p.x, -Tall / 2 - p.y, Tall / 2 - p.y, n, n + 16);
        }
        void Ready()
        {
            if (back != null) return; int px = GameSettings.Current.Quality > 1 ? 900 : 600; image = new RenderTexture(px, Mathf.RoundToInt(px * Tall / Wide), 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = GameSettings.Current.Quality > 1 ? 4 : 2, hideFlags = HideFlags.DontSave }; image.Create();
            back = new GameObject("MirrorCamera").AddComponent<Camera>(); back.transform.SetParent(transform, false); back.clearFlags = CameraClearFlags.SolidColor; back.backgroundColor = WorldTuning.Ink; back.depth = -5; back.targetTexture = image;
            glass = new Material(PawsMat.Glow(Color.black, 1f)) { hideFlags = HideFlags.DontSave }; glass.SetColor("_EmissionColor", new Color(.86f, .90f, .90f)); glass.SetTexture("_EmissionMap", image); glass.SetFloat("_Smoothness", 0);
        }
        /// <summary>截图用：现在就画一张。</summary>
        public void Now(Camera eyes) { Look(eyes); if (on) back.Render(); }
        void OnDestroy() { if (image != null) { if (back != null) back.targetTexture = null; image.Release(); if (Application.isPlaying) Destroy(image); else DestroyImmediate(image); } if (glass != null) { if (Application.isPlaying) Destroy(glass); else DestroyImmediate(glass); } }
    }
}
