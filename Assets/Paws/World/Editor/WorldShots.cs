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
        static string place = "";
        static T At<T>(string where, System.Func<T> f) { place = where; try { return f(); } finally { place = ""; } }
        static ISeatCamera Sit(int count, int local = 0, float yaw = 0, float pitch = 0, Vector3[] acting = null)
        {
            var s = TableSession.Default(count, local); string[] names = { "我", "阿布", "雨夜水獭", "一只很长名字的狐狸呀", "Momo", "老板" };
            var table = PawsFactories.Table(null, count, place); ISeatCamera cam = null;
            foreach (var p in s.Players)
            {
                var rig = PawsFactories.Characters.Create(p.AnimalId, table.SeatRoot(p.Seat), p.Seat); table.SetNamePlate(p.Seat, names[p.Seat]); rig.SetFirstPerson(p.Seat == local); if (acting == null || p.Seat == local) HoldFan(rig); else { Paw(rig, HandSide.Right, acting[p.Seat % acting.Length], new Vector3(-.15f, -.2f, 1f), new Vector3(0, 1, .1f), 18, true); Paw(rig, HandSide.Left, SeatMetrics.PalmRest + Vector3.up * .02f, new Vector3(-.1f, 0, 1f), Vector3.up, 8); }
                if (p.Seat == local) cam = PawsFactories.SeatCamera(rig);
            }
            var pile = CardCatalog.AllFaces(); for (int i = 0; i < 8; i++) Card(table.PlayPile, new Vector3((i * 5 % 7 - 3) * .003f, .0008f + i * .0015f, (i * 3 % 7 - 3) * .003f), Quaternion.Euler(90, i * 47 % 40 - 20, 0), pile[i * 5]);   // 八张，故意歪得厉害一点
            if (yaw != 0 || pitch != 0) ((SeatCameraView)cam).LookNow(yaw, pitch);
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
        [PawsShot("world_look_left_6")] static Camera Left() => Sit(6, 0, -1, 0).Camera;
        [PawsShot("world_look_lamp")] static Camera Lamp() => Sit(4, 0, .5f, 1).Camera;
        // 每个座位换一个动作位置，检查藏牌时别人看不看得清爪子和牌角：垂手、按桌、后颈、桌沿
        static readonly Vector3[] Poses = { SeatMetrics.LowHand, SeatMetrics.PalmRest + Vector3.up * .035f, SeatMetrics.Nape, SeatMetrics.TableEdge + Vector3.up * .04f, SeatMetrics.LowHand, SeatMetrics.Nape };
        [PawsShot("world_acts_4")] static Camera Acts4() => Sit(4, 0, 0, 0, Poses).Camera;
        [PawsShot("world_acts_6")] static Camera Acts6() => Sit(6, 0, 0, 0, Poses).Camera;
        [PawsShot("world_acts_side")] static Camera ActsSide() => Sit(6, 3, -1, -1, Poses).Camera;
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
        // “开一局”页上的小图：没有人的空桌子。拍好以后用 tools/places.sh 放进 Resources
        static Camera Thumb(string where, Vector3 at, Vector3 to, float fov) => At(where, () => { PawsFactories.Table(null, 5, where); var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = at; c.transform.LookAt(to); c.fieldOfView = fov; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = WorldTuning.Ink; return c; });
        [PawsShot("thumb_diner", Width = 1024, Height = 512)] static Camera ThumbDiner() => Thumb("diner", new Vector3(1.35f, 1.70f, -2.55f), new Vector3(-.35f, 1.18f, .8f), 54);
        [PawsShot("thumb_train", Width = 1024, Height = 512)] static Camera ThumbTrain() => Thumb("train", new Vector3(-2.7f, 1.62f, -1.15f), new Vector3(.9f, 1.12f, .6f), 50);
        [PawsShot("thumb_terrace", Width = 1024, Height = 512)] static Camera ThumbTerrace() => Thumb("terrace", new Vector3(.9f, 1.62f, -2.5f), new Vector3(-.35f, 1.22f, .8f), 52);
        [PawsShot("thumb_hotel", Width = 1024, Height = 512)] static Camera ThumbHotel() => Thumb("hotel", new Vector3(-1.9f, 1.75f, -2.6f), new Vector3(.45f, 1.22f, .9f), 54);
        // 四张桌子：空桌子俯看，再蹲低一点看桌边和桌腿（椅子藏起来）
        static Camera Table(string where, bool low) => At(where, () =>
        {
            var t = PawsFactories.Table(null, 5, where); GameObject.Find("Lamp/Body").SetActive(false); GameObject.Find("Lamp/Cord").SetActive(false); if (low) for (int i = 0; i < 5; i++) t.SeatRoot(i).gameObject.SetActive(false); var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = low ? new Vector3(-.95f, .98f, -1.75f) : new Vector3(.25f, 2.25f, -1.25f); c.transform.LookAt(new Vector3(0, low ? .42f : .70f, low ? 0 : -.02f)); c.fieldOfView = low ? 46 : 44; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = WorldTuning.Ink; return c;
        });
        [PawsShot("table_a_diner")] static Camera TableA1() => Table("diner", false); [PawsShot("table_b_diner")] static Camera TableB1() => Table("diner", true);
        [PawsShot("table_a_train")] static Camera TableA2() => Table("train", false); [PawsShot("table_b_train")] static Camera TableB2() => Table("train", true);
        [PawsShot("table_a_terrace")] static Camera TableA3() => Table("terrace", false); [PawsShot("table_b_terrace")] static Camera TableB3() => Table("terrace", true);
        [PawsShot("table_a_hotel")] static Camera TableA4() => Table("hotel", false); [PawsShot("table_b_hotel")] static Camera TableB4() => Table("hotel", true);
        /// <summary>手搁在桌上、从桌边垂下去：看会不会和列车那圈铜栏打架。</summary>
        [PawsShot("table_c_train")] static Camera TableC() => At("train", () => Sit(6, 3, -1, -1, Poses).Camera);
        [PawsShot("table_d_train")] static Camera TableD() => At("train", () => { Sit(4, 0, 0, 0, Poses).Camera.gameObject.SetActive(false); var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = new Vector3(.62f, 1.10f, .45f); c.transform.LookAt(new Vector3(.82f, .72f, -.10f)); c.fieldOfView = 50; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = WorldTuning.Ink; return c; });
        // 低画质下头微微转一点点（不到一个像素），两张一比就知道细缝会不会闪
        static Camera Low(string where, float yaw) => At(where, () => Sit(5, 0, yaw, .3f).Camera);
        [PawsShot("table_low_terrace_1", Width = 1344, Height = 756, Samples = 1)] static Camera Low1() => Low("terrace", .30f); [PawsShot("table_low_terrace_2", Width = 1344, Height = 756, Samples = 1)] static Camera Low2() => Low("terrace", .3005f);
        [PawsShot("table_low_train_1", Width = 1344, Height = 756, Samples = 1)] static Camera Low3() => Low("train", .30f); [PawsShot("table_low_train_2", Width = 1344, Height = 756, Samples = 1)] static Camera Low4() => Low("train", .3005f);
        // 三个新地方：坐着看、往两边看、抬头看、从屋角看、低画质没有的东西不拍
        [PawsShot("place_train_fp")] static Camera TrainFp() => At("train", () => Sit(5).Camera);
        [PawsShot("place_train_side")] static Camera TrainSide() => At("train", () => Sit(6, 0, -1, .1f).Camera);
        [PawsShot("place_train_seat2")] static Camera TrainSeat() => At("train", () => Sit(5, 2, 0, .8f).Camera);
        [PawsShot("place_train_room")] static Camera TrainRoom() => At("train", () => Free(new Vector3(-3.0f, 1.75f, -1.2f), new Vector3(.9f, 1.0f, .55f), 66));
        [PawsShot("place_terrace_fp")] static Camera TerraceFp() => At("terrace", () => Sit(5).Camera);
        [PawsShot("place_terrace_side")] static Camera TerraceSide() => At("terrace", () => Sit(6, 0, 1, .1f).Camera);
        [PawsShot("place_terrace_seat2")] static Camera TerraceSeat() => At("terrace", () => Sit(5, 2, 0, .8f).Camera);
        [PawsShot("place_terrace_room")] static Camera TerraceRoom() => At("terrace", () => Free(new Vector3(-1.9f, 1.85f, -2.3f), new Vector3(.5f, 1.05f, .8f), 66));
        [PawsShot("place_hotel_fp")] static Camera HotelFp() => At("hotel", () => Sit(5).Camera);
        [PawsShot("place_hotel_side")] static Camera HotelSide() => At("hotel", () => Sit(6, 0, 1, .1f).Camera);
        [PawsShot("place_hotel_seat2")] static Camera HotelSeat() => At("hotel", () => Sit(5, 2, 0, .8f).Camera);
        [PawsShot("place_hotel_room")] static Camera HotelRoom() => At("hotel", () => Free(new Vector3(-2.6f, 1.95f, -2.6f), new Vector3(.7f, 1.05f, .8f), 66));
        [PawsShot("place_zz_train", Width = 64, Height = 36)] static Camera BudgetTrain() => At("train", Budget);
        [PawsShot("place_zz_terrace", Width = 64, Height = 36)] static Camera BudgetTerrace() => At("terrace", Budget);
        [PawsShot("place_zz_hotel", Width = 64, Height = 36)] static Camera BudgetHotel() => At("hotel", Budget);
        [PawsShot("world_close")] static Camera Close() => Free(new Vector3(.52f, 1.12f, -.62f), new Vector3(.03f, .72f, -.13f), 48, 4);
        [PawsShot("world_place")] static Camera Place() { var c = Free(new Vector3(0, 1.30f, -1.02f), new Vector3(.03f, .72f, -.52f), 46, 4); foreach (var r in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r != c) r.transform.parent.gameObject.SetActive(false); return c; }
    }
}
