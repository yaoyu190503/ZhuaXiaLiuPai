using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Shared;

namespace Paws.World.Editor
{
    /// <summary>环境组的检查截图。动物用当前登记的工厂，动物组没合进来时就是占位身体。</summary>
    static class WorldShots
    {
        static ISeatCamera Sit(int count, int local = 0, float yaw = 0, float pitch = 0)
        {
            var s = TableSession.Default(count, local); string[] names = { "我", "阿布", "雨夜水獭", "一只很长名字的狐狸呀", "Momo", "老板" };
            var table = PawsFactories.Table(null, count); ISeatCamera cam = null;
            foreach (var p in s.Players)
            {
                var rig = PawsFactories.Characters.Create(p.AnimalId, table.SeatRoot(p.Seat), p.Seat); table.SetNamePlate(p.Seat, names[p.Seat]); rig.SetFirstPerson(p.Seat == local); HoldFan(rig);
                if (p.Seat == local) cam = PawsFactories.SeatCamera(rig);
            }
            var pile = CardCatalog.AllFaces(); for (int i = 0; i < 3; i++) Card(table.PlayPile, new Vector3((i - 1) * .006f, .002f + i * .0015f, 0), Quaternion.Euler(90, i * 17 - 14, 0), pile[i * 7]);
            if (yaw != 0 || pitch != 0) cam.Camera.transform.rotation = cam.Camera.transform.parent.rotation * Quaternion.Euler(WorldTuning.RestPitch + pitch, yaw, 0);
            return cam;
        }

        /// <summary>截图用的假牌扇和托牌的手，只为检查灯光和遮挡。正式的手由动作组做。</summary>
        static void HoldFan(ICharacterRig rig)
        {
            var root = rig.Root; var tilt = Quaternion.Euler(-20, 0, 0); var faces = CardCatalog.AllFaces(); var a = AnimalCatalog.Find(rig.AnimalId);
            for (int i = 0; i < 7; i++) { float q = (i - 3) * 9f; var r = tilt * Quaternion.Euler(0, 0, -q); Card(root, SeatMetrics.Fan + tilt * new Vector3(0, -.10f, -.0012f * i) + r * new Vector3(0, .10f, 0), r, faces[i * 5]); }
            foreach (HandSide h in new[] { HandSide.Left, HandSide.Right })
            {
                var p = SeatMetrics.For(SeatMetrics.FanHand, h); var arm = rig.Arm(h); var paw = PawsMat.Lit(a.Paw); if (rig is StubRig) { arm.Shoulder.gameObject.SetActive(false); var s = SeatMetrics.For(SeatMetrics.Shoulder, h); var e = SeatMetrics.For(new Vector3(.27f, .76f, .13f), h); Prim.Limb("U", root, s, e, .055f, PawsMat.Lit(a.Cloth)); Prim.Limb("F", root, e, p, .042f, PawsMat.Lit(a.Fur)); Prim.Make(PrimitiveType.Sphere, "P", root, p, new Vector3(.085f, .075f, .06f), paw); for (int i = 0; i < 4; i++) Prim.Make(PrimitiveType.Sphere, "T", root, p + new Vector3((i - 1.5f) * .020f, .034f, .018f), Vector3.one * .027f, paw); }
            }
        }
        static void Card(Transform parent, Vector3 pos, Quaternion rot, CardFace face)
        {
            var c = Prim.Node("Card", parent, pos, rot); float w = SeatMetrics.CardWidth, h = SeatMetrics.CardHeight; Prim.Make(PrimitiveType.Cube, "Body", c, Vector3.zero, new Vector3(w, h, SeatMetrics.CardThickness), PawsMat.Lit("#D7E3F2", .15f));
            var art = CardArt.Front(face); Color[] tone = { PawsMat.Hex("#2A4778"), PawsMat.Hex("#2C1D3E"), PawsMat.Hex("#A5331F"), PawsMat.Hex("#2F6B4A"), PawsMat.Hex("#5E2F6E") };
            Prim.Make(PrimitiveType.Quad, "Front", c, new Vector3(0, 0, -.0009f), new Vector3(w * .92f, h * .94f, 1), art != null ? PawsMat.Textured(art) : PawsMat.Lit(tone[(int)face.Kind % 5]));
            if (art == null) Prim.Make(PrimitiveType.Quad, "Corner", c, new Vector3(-w * .30f, h * .34f, -.0012f), new Vector3(.022f, .022f, 1), PawsMat.Lit("#F2AE38"));
            Prim.Make(PrimitiveType.Quad, "Back", c, new Vector3(0, 0, .0009f), new Vector3(w * .84f, h * .88f, 1), PawsMat.Lit("#A9BEDD"), Quaternion.Euler(0, 180, 0));
        }
        static Camera Free(Vector3 at, Vector3 to, float fov, int count = 5)
        {
            var s = Sit(count); var rig = s.Camera; rig.gameObject.SetActive(false); var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = at; c.transform.LookAt(to, Mathf.Abs((to - at).normalized.y) > .98f ? Vector3.forward : Vector3.up); c.fieldOfView = fov; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = WorldTuning.Ink; return c;
        }

        [PawsShot("world_fp_4")] static Camera Fp4() => Sit(4).Camera;
        [PawsShot("world_fp_5")] static Camera Fp5() => Sit(5).Camera;
        [PawsShot("world_fp_6")] static Camera Fp6() => Sit(6).Camera;
        [PawsShot("world_look_left_6")] static Camera Left() => Sit(6, 0, -62, 0).Camera;
        [PawsShot("world_seat2_5")] static Camera Seat2() => Sit(5, 2).Camera;
        [PawsShot("world_top_6")] static Camera Top() => Free(new Vector3(0, 4.6f, -1.1f), new Vector3(0, .5f, 0), 50, 6);
        [PawsShot("world_room")] static Camera Room() => Free(new Vector3(-1.6f, 1.95f, 2.75f), new Vector3(.75f, .85f, -.6f), 68);
        [PawsShot("world_room_back")] static Camera RoomBack() => Free(new Vector3(1.1f, 1.9f, -2.7f), new Vector3(-.35f, .95f, .8f), 66);
        [PawsShot("world_close")] static Camera Close() => Free(new Vector3(.52f, 1.12f, -.62f), new Vector3(.03f, .72f, -.13f), 48, 4);
        [PawsShot("world_place")] static Camera Place() { var c = Free(new Vector3(0, 1.30f, -1.02f), new Vector3(.03f, .72f, -.52f), 46, 4); foreach (var r in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r != c) r.transform.parent.gameObject.SetActive(false); return c; }
    }
}
