using UnityEngine;

namespace Paws.Shared
{
    /// <summary>拼白模用的小工具：几何体默认不带碰撞体。</summary>
    public static class Prim
    {
        public static Transform Node(string name, Transform parent, Vector3 localPos = default, Quaternion? localRot = null)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = localPos; t.localRotation = localRot ?? Quaternion.identity; return t;
        }
        public static Transform Make(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null, bool collider = false)
        {
            var g = GameObject.CreatePrimitive(type); g.name = name; var t = g.transform; t.SetParent(parent, false);
            t.localPosition = pos; t.localScale = scale; t.localRotation = rot ?? Quaternion.identity;
            var r = g.GetComponent<Renderer>(); if (mat != null) r.sharedMaterial = mat;
            if (!collider) { var c = g.GetComponent<Collider>(); if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c); }
            return t;
        }
        /// <summary>从 a 到 b 的胶囊，radius 是半径。坐标都在 parent 的局部空间。</summary>
        public static Transform Limb(string name, Transform parent, Vector3 a, Vector3 b, float radius, Material mat)
        {
            var d = b - a; return Make(PrimitiveType.Capsule, name, parent, (a + b) * 0.5f, new Vector3(radius * 2, d.magnitude * 0.5f + radius * 0.5f, radius * 2), mat, Quaternion.FromToRotation(Vector3.up, d.normalized));
        }
    }
}
