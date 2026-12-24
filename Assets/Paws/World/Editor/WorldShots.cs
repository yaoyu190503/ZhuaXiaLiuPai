using System.Linq;
using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Shared;

namespace Paws.World.Editor
{
    /// <summary>环境组的检查截图。动物用当前登记的工厂，动物组没合进来时就是占位身体。</summary>
    static class WorldShots
    {
        static ISeatCamera Sit(int count, int local = 0, float yaw = 0, float pitch = 0, Vector3[] acting = null)
        {
            var s = TableSession.Default(count, local); string[] names = { "我", "阿布", "雨夜水獭", "一只很长名字的狐狸呀", "Momo", "老板" };
            var table = PawsFactories.Table(null, count); ISeatCamera cam = null;
            foreach (var p in s.Players)
            {
                var rig = PawsFactories.Characters.Create(p.AnimalId, table.SeatRoot(p.Seat), p.Seat); table.SetNamePlate(p.Seat, names[p.Seat]); rig.SetFirstPerson(p.Seat == local); if (acting == null || p.Seat == local) HoldFan(rig); else { Paw(rig, HandSide.Right, acting[p.Seat % acting.Length], new Vector3(-.15f, -.2f, 1f), new Vector3(0, 1, .1f), 18, true); Paw(rig, HandSide.Left, SeatMetrics.PalmRest + Vector3.up * .02f, new Vector3(-.1f, 0, 1f), Vector3.up, 8); }
                if (p.Seat == local) cam = PawsFactories.SeatCamera(rig);
            }
            var pile = CardCatalog.AllFaces(); for (int i = 0; i < 8; i++) Card(table.PlayPile, new Vector3((i * 5 % 7 - 3) * .003f, .0008f + i * .0015f, (i * 3 % 7 - 3) * .003f), Quaternion.Euler(90, i * 47 % 40 - 20, 0), pile[i * 5]);   // 八张，故意歪得厉害一点
            if (yaw != 0 || pitch != 0) cam.Camera.transform.rotation = cam.Camera.transform.parent.rotation * Quaternion.Euler(WorldTuning.RestPitch(GameSettings.Current.FieldOfView) + pitch, yaw, 0);
            return cam;
        }

        /// <summary>截图用的假牌扇和托牌的手，只为检查灯光和遮挡。正式的手由动作组做。</summary>
        static void HoldFan(ICharacterRig rig)
        {
            var tilt = Quaternion.Euler(-20, 0, 0); var faces = CardCatalog.AllFaces();
            for (int i = 0; i < 7; i++) { float q = (i - 3) * 9f; var r = tilt * Quaternion.Euler(0, 0, -q); Card(rig.Root, SeatMetrics.Fan + tilt * new Vector3(0, -.10f, -.0012f * i) + r * new Vector3(0, .10f, 0), r, faces[i * 5]); }
            foreach (HandSide h in new[] { HandSide.Left, HandSide.Right }) Paw(rig, h, SeatMetrics.FanHand, new Vector3(-.45f, .85f, .25f), new Vector3(.3f, .2f, -1f), 38);
        }
        /// <summary>把手掌摆到指定位置：fingers 是指尖方向，back 是手背方向，都按右手写，左手自动镜像。</summary>
        static void Paw(ICharacterRig rig, HandSide h, Vector3 palm, Vector3 fingers, Vector3 back, float curl, bool card = false)
        {
            var a = rig.Arm(h); Vector3 W(Vector3 v) => rig.Root.TransformPoint(SeatMetrics.For(v, h)); Vector3 D(Vector3 v) => rig.Root.TransformDirection(SeatMetrics.For(v, h));
            var hand = Quaternion.LookRotation(D(fingers), D(back)); var to = W(palm) - hand * Vector3.forward * a.Palm.localPosition.z; var from = a.Shoulder.position; var d = to - from; float L = Mathf.Min(d.magnitude, a.UpperLength + a.ForeLength - .002f);
            float x = (L * L + a.UpperLength * a.UpperLength - a.ForeLength * a.ForeLength) / (2 * L), y = Mathf.Sqrt(Mathf.Max(0, a.UpperLength * a.UpperLength - x * x)); var pole = Vector3.ProjectOnPlane(D(new Vector3(.8f, -1f, -.2f)), d).normalized;
            var elbow = from + d.normalized * x + pole * y; a.Shoulder.rotation = Quaternion.LookRotation(elbow - from, -pole); a.Elbow.rotation = Quaternion.LookRotation(to - elbow, -pole); a.Wrist.rotation = hand; foreach (var f in a.Fingers) f.localRotation = Quaternion.Euler(curl, 0, 0);
            if (card) Card(rig.Root, SeatMetrics.For(palm + new Vector3(.02f, .015f, .03f), h), Quaternion.Euler(-10, 0, -35), CardCatalog.AllFaces()[3]);
        }
        static void Card(Transform parent, Vector3 pos, Quaternion rot, CardFace face)
        {
            var c = Prim.Node("Card", parent, pos, rot); float w = SeatMetrics.CardWidth, h = SeatMetrics.CardHeight; Prim.Make(PrimitiveType.Cube, "Body", c, Vector3.zero, new Vector3(w, h, SeatMetrics.CardThickness), PawsMat.Lit("#EFE4CC", .15f));
            Prim.Make(PrimitiveType.Quad, "Front", c, new Vector3(0, 0, -.0009f), new Vector3(w, h, 1), PawsMat.Textured(CardArt.Front(face))); Prim.Make(PrimitiveType.Quad, "Back", c, new Vector3(0, 0, .0009f), new Vector3(w, h, 1), PawsMat.Textured(CardArt.Back()), Quaternion.Euler(0, 180, 0));
        }
        static Camera Free(Vector3 at, Vector3 to, float fov, int count = 5)
        {
            var s = Sit(count); var rig = s.Camera; rig.gameObject.SetActive(false); var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = at; c.transform.LookAt(to, Mathf.Abs((to - at).normalized.y) > .98f ? Vector3.forward : Vector3.up); c.fieldOfView = fov; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = WorldTuning.Ink; return c;
        }

        /// <summary>打印环境零件里最费三角形的几项，减面时看。</summary>
        [PawsShot("world_zz_budget", Width = 64, Height = 36)] static Camera Budget()
        {
            var c = Sit(6).Camera; var all = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(f => f.sharedMesh != null && !f.GetComponentsInParent<Transform>().Any(t => t.name.StartsWith("Rig_"))).Select(f => (name: f.sharedMesh.name, tris: (int)f.sharedMesh.GetIndexCount(0) / 3)).ToList();
            Debug.Log("PAWS world tris " + all.Sum(x => x.tris) + " in " + all.Count + " : " + string.Join(" ", all.GroupBy(x => x.name).Select(g => (g.Key, n: g.Count(), t: g.Sum(x => x.tris))).OrderByDescending(x => x.t).Take(14).Select(x => x.Key + "×" + x.n + "=" + x.t))); return c;
        }
        [PawsShot("world_fp_4")] static Camera Fp4() => Sit(4).Camera;
        [PawsShot("world_fp_5")] static Camera Fp5() => Sit(5).Camera;
        [PawsShot("world_fp_6")] static Camera Fp6() => Sit(6).Camera;
        [PawsShot("world_look_left_6")] static Camera Left() => Sit(6, 0, -62, 0).Camera;
        [PawsShot("world_look_lamp")] static Camera Lamp() => Sit(4, 0, 14, WorldTuning.PitchMin - WorldTuning.RestPitch(64)).Camera;
        // 每个座位换一个动作位置，检查藏牌时别人看不看得清爪子和牌角：垂手、按桌、后颈、桌沿
        static readonly Vector3[] Poses = { SeatMetrics.LowHand, SeatMetrics.PalmRest + Vector3.up * .035f, SeatMetrics.Nape, SeatMetrics.TableEdge + Vector3.up * .04f, SeatMetrics.LowHand, SeatMetrics.Nape };
        [PawsShot("world_acts_4")] static Camera Acts4() => Sit(4, 0, 0, 0, Poses).Camera;
        [PawsShot("world_acts_6")] static Camera Acts6() => Sit(6, 0, 0, 0, Poses).Camera;
        [PawsShot("world_acts_side")] static Camera ActsSide() => Sit(6, 3, -58, 14, Poses).Camera;
        static Camera Fov(float fov) { var old = GameSettings.Current; GameSettings.Current = new GameSettings { FieldOfView = fov }; try { return Sit(5).Camera; } finally { GameSettings.Current = old; } }
        [PawsShot("world_fov50")] static Camera Fov50() => Fov(50);
        [PawsShot("world_fov80")] static Camera Fov80() => Fov(80);
        /// <summary>假装每只动物的耳朵或角都顶到 1.55 米，看会不会碰灯、挡光。</summary>
        [PawsShot("world_tall_6")] static Camera Tall()
        {
            var c = Free(new Vector3(.2f, 1.42f, -2.2f), new Vector3(0, 1.15f, 0), 58, 6);
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name == "Head") for (int s = -1; s <= 1; s += 2) Prim.Limb("TallEar", t, new Vector3(.07f * s, .10f, .0f), new Vector3(.10f * s, 1.55f - .03f - t.position.y, .02f), .03f, PawsMat.Lit("#8E7F86"));
            return c;
        }
        [PawsShot("world_tall_fp")] static Camera TallFp() { var c = Tall(); c.gameObject.SetActive(false); var f = Object.FindFirstObjectByType<SeatCameraView>(FindObjectsInactive.Include); f.gameObject.SetActive(true); return f.Camera; }
        [PawsShot("world_seat2_5")] static Camera Seat2() => Sit(5, 2).Camera;
        [PawsShot("world_top_6")] static Camera Top() { var c = Free(new Vector3(0, 4.0f, -1.5f), new Vector3(0, .6f, -.1f), 46, 6); GameObject.Find("Lamp/Body").SetActive(false); GameObject.Find("Lamp/Cord").SetActive(false); return c; }
        [PawsShot("world_room")] static Camera Room() => Free(new Vector3(-1.75f, 1.42f, 2.75f), new Vector3(.62f, 1.02f, -.6f), 66);
        [PawsShot("world_room_back")] static Camera RoomBack() => Free(new Vector3(1.1f, 1.9f, -2.7f), new Vector3(-.35f, .95f, .8f), 66);
        [PawsShot("world_close")] static Camera Close() => Free(new Vector3(.52f, 1.12f, -.62f), new Vector3(.03f, .72f, -.13f), 48, 4);
        [PawsShot("world_place")] static Camera Place() { var c = Free(new Vector3(0, 1.30f, -1.02f), new Vector3(.03f, .72f, -.52f), 46, 4); foreach (var r in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r != c) r.transform.parent.gameObject.SetActive(false); return c; }
    }
}
