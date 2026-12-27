using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Characters
{
    /// <summary>
    /// 脸上的淤青，左右脸各一块，挨打后 3 秒消失。不是贴一块东西上去，而是让那附近的毛和皮自己变色，所以毛怎么动它都长在脸上。
    /// 时间由外面推进；本人的头壳是藏起来的，自己看不到，别人看得到。
    /// </summary>
    public sealed class BruiseLife : MonoBehaviour, IBruise
    {
        // ---- 可调 ----
        /// <summary>多快显出来，最后多久淡掉，秒。</summary>
        const float Show = .08f, Fade = .5f;

        internal readonly Vector3[] At = new Vector3[2]; readonly float[] left = new float[2]; readonly Vector4[] now = new Vector4[2];
        Renderer[] hair; MeshRenderer film; MaterialPropertyBlock block; bool on; EyeLife eyes;
        static readonly int A = Shader.PropertyToID("_BruiseA"), B = Shader.PropertyToID("_BruiseB");

        static int I(int side) => side < 0 ? 0 : 1;
        public Vector3 Spot(int side) => transform.TransformPoint(At[I(side)]);
        public float Left(int side) => left[I(side)];
        public void Hit(int side)
        {
            left[I(side)] = HandTiming.BruiseSeconds; if (eyes == null) eyes = GetComponent<EyeLife>(); if (eyes != null) eyes.Blink(); if (film != null) return; block = new MaterialPropertyBlock();
            var skin = GetComponent<MeshFilter>().sharedMesh; var g = Prim.Node("Bruise", transform); g.gameObject.layer = gameObject.layer; /* 大堂里自己的头放在自己的镜头不拍的那一层，淤青也要跟过去 */ g.gameObject.AddComponent<MeshFilter>().sharedMesh = skin; film = g.gameObject.AddComponent<MeshRenderer>(); film.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var m = new Material[skin.subMeshCount]; for (int i = 0; i < m.Length; i++) m[i] = PawsMat.Bruise(); film.sharedMaterials = m; var all = new System.Collections.Generic.List<Renderer>(); foreach (var r in GetComponentsInChildren<Renderer>(true)) if (r.name == "Fur") all.Add(r); hair = all.ToArray();
        }

        public void Advance(float dt)
        {
            if (film == null) return; bool any = false;
            for (int i = 0; i < 2; i++)
            {
                left[i] = Mathf.Max(0, left[i] - dt); float w = Mathf.Clamp01((HandTiming.BruiseSeconds - left[i]) / Show) * Mathf.Clamp01(left[i] / Fade); Vector4 v = transform.TransformPoint(At[i]); v.w = left[i] > 0 ? Mathf.Max(w, .01f) : 0; now[i] = v; any |= left[i] > 0;
            }
            if (!any && !on) return; on = any; film.enabled = any; Paint(film, any); foreach (var r in hair) if (r != null) Paint(r, any);
        }
        void Paint(Renderer r, bool any) { if (!any) { r.SetPropertyBlock(null); return; } block.SetVector(A, now[0]); block.SetVector(B, now[1]); r.SetPropertyBlock(block); }
    }
}
