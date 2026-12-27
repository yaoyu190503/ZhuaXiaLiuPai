using System.Linq;
using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Shared;

namespace Paws.World.Editor
{
    /// <summary>大堂的检查截图。</summary>
    static class HallShots
    {
        static HallView hall; static Camera Eye(Vector3 at, Vector3 look, float fov = 68)
        {
            hall = (HallView)HallView.Create(null); RenderSettings.ambientSkyColor = HallTone.Sky; RenderSettings.ambientEquatorColor = HallTone.Middle; RenderSettings.ambientGroundColor = HallTone.Ground;
            var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = at; c.transform.LookAt(look); c.fieldOfView = fov; c.nearClipPlane = .05f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = WorldTuning.Ink; return c;
        }
        static readonly Vector3 E = Vector3.up * 1.36f;
        static void Crowd(params (string id, float x, float z, float yaw)[] who) { foreach (var w in who) { var a = PawsFactories.Walkers.Create(w.id, null); a.Put(new Vector3(w.x, 0, w.z), w.yaw); a.Step(new Vector3(w.x, 0, w.z), w.yaw, 0, .016f); } }
        [PawsShot("hall_enter")] static Camera Enter() { var c = Eye(new Vector3(0, 1.36f, -4.9f), new Vector3(0, 1.45f, 0)); Crowd(("fox", -1.5f, -1.2f, 60), ("panda", 1.7f, -.7f, 200), ("rabbit", 1.3f, 3.2f, 180)); return c; }
        [PawsShot("hall_gates")] static Camera Gates() => Eye(new Vector3(0, 1.36f, 2.2f) + Vector3.right * .2f, new Vector3(0, 1.75f, 6), 88);
        [PawsShot("hall_gate_w")] static Camera GateW() => Eye(new Vector3(-3.7f, 1.36f, 2.9f), new Vector3(-3.7f, 1.7f, 6), 75);
        [PawsShot("hall_gate_e")] static Camera GateE() => Eye(new Vector3(3.7f, 1.36f, 2.9f), new Vector3(3.7f, 1.7f, 6), 75);
        [PawsShot("hall_lounge")] static Camera Lounge() { var c = Eye(new Vector3(-1.3f, 1.55f, -2.6f), new Vector3(-5.4f, .75f, -.5f), 80); Crowd(("raccoon", -4.6f, -1.55f, 120)); return c; }
        [PawsShot("hall_big")] static Camera BigTable() => Eye(new Vector3(-3.55f, 1.62f, -.85f), new Vector3(-4.35f, .72f, 1.25f), 62);
        [PawsShot("hall_shop")] static Camera Shop() => Eye(new Vector3(3.7f, 1.36f, 2.4f), new Vector3(8, 1.6f, 2.75f), 75);
        [PawsShot("hall_chips")] static Camera Chips() => Eye(new Vector3(4.2f, 1.36f, -2.2f), new Vector3(8, 1.5f, -2.45f), 70);
        [PawsShot("hall_desk")] static Camera Desk() => Eye(new Vector3(3.2f, 1.36f, -2.4f), new Vector3(3.9f, 1.4f, -6), 72);
        [PawsShot("hall_mirror")] static Camera Mirror() { var c = Eye(new Vector3(-3.75f, 1.36f, -3.9f), new Vector3(-3.95f, 1.15f, -6), 68); Crowd(("cat", -3.75f, -3.9f, 184), ("bear", -2.9f, -3.2f, 200)); c.cullingMask &= ~(1 << 8); var me = GameObject.Find("Walker_cat"); foreach (var t in me.GetComponentsInChildren<Transform>()) t.gameObject.layer = 8; hall.ReflectNow(c); return c; }
        [PawsShot("hall_top")] static Camera Top() { var c = Eye(new Vector3(0, 13.5f, -.01f), Vector3.zero, 60); foreach (var n in new[] { "Ceiling", "Beams" }) hall.Root.Find(n).gameObject.SetActive(false); return c; }
        /// <summary>数一数有多少零件、多少三角形、几盏灯。</summary>
        [PawsShot("hall_zz_budget", Width = 64, Height = 36)] static Camera Budget()
        {
            var c = Eye(E, Vector3.forward); var all = hall.Root.GetComponentsInChildren<MeshFilter>(); Debug.Log($"PAWS hall parts {all.Length} tris {all.Sum(f => (int)(f.sharedMesh.GetIndexCount(0) / 3))} lights {hall.Root.GetComponentsInChildren<Light>().Length} blocks {hall.Map.Count} spots {hall.Spots.Count} : " + string.Join(" ", hall.Root.Cast<Transform>().Select(t => t.name + "=" + t.GetComponentsInChildren<MeshFilter>().Sum(f => (int)(f.sharedMesh.GetIndexCount(0) / 3))))); return c;
        }
    }
}
