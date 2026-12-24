using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Paws.Characters
{
    /// <summary>排好的三角面，几种颜色接成一条。在后台排，前台一次装进网格，不再逐个检查，所以很快。</summary>
    sealed class MeshPack
    {
        /// <summary>编号都是自己排的，不会越界，不用 Unity 再查一遍；框也自己算好了。</summary>
        public const MeshUpdateFlags Trust = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers;
        public readonly List<Ink> Used = new List<Ink>(); readonly List<int[]> parts = new List<int[]>(); int count, points; int[] big; ushort[] small; Bounds box;

        public void Add(Ink ink, int[] tris) { Used.Add(ink); parts.Add(tris); count += tris.Length; }
        public void Close(IReadOnlyList<Vector3> v)
        {
            points = v.Count; if (points > 0) { Vector3 lo = v[0], hi = v[0]; for (int i = 1; i < points; i++) { var p = v[i]; if (p.x < lo.x) lo.x = p.x; else if (p.x > hi.x) hi.x = p.x; if (p.y < lo.y) lo.y = p.y; else if (p.y > hi.y) hi.y = p.y; if (p.z < lo.z) lo.z = p.z; else if (p.z > hi.z) hi.z = p.z; } box.SetMinMax(lo, hi); }
            int at = 0; if (points > 65000) { big = new int[count]; foreach (var t in parts) { System.Array.Copy(t, 0, big, at, t.Length); at += t.Length; } } else { small = new ushort[count]; foreach (var t in parts) foreach (int i in t) small[at++] = (ushort)i; }
        }
        public void Into(Mesh m)
        {
            m.SetIndexBufferParams(count, big != null ? IndexFormat.UInt32 : IndexFormat.UInt16); if (big != null) m.SetIndexBufferData(big, 0, 0, count, Trust); else m.SetIndexBufferData(small, 0, 0, count, Trust);
            m.subMeshCount = parts.Count; int at = 0; for (int i = 0; i < parts.Count; i++) { m.SetSubMesh(i, new SubMeshDescriptor(at, parts[i].Length) { bounds = box, vertexCount = points }, Trust); at += parts[i].Length; } m.bounds = box;
        }
    }
}
