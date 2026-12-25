using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Shared;

namespace Paws.Characters.Editor
{
    /// <summary>动物组的截图。</summary>
    static class AnimalShots
    {
        static Light Lamp(Vector3 at, Vector3 look, Color c, float power, float angle = 70, bool shadow = true)
        {
            var l = new GameObject("Light").AddComponent<Light>(); l.type = LightType.Spot; l.transform.position = at; l.transform.LookAt(look); l.color = c; l.intensity = power; l.range = 8; l.spotAngle = angle; l.innerSpotAngle = angle * .6f; l.shadowBias = .03f; l.shadowNormalBias = .4f; l.shadows = shadow ? LightShadows.Soft : LightShadows.None; return l;
        }
        static Camera Cam(Vector3 at, Vector3 look, float fov)
        {
            var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = at; c.transform.LookAt(look); c.fieldOfView = fov; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = PawsMat.Hex("#4B5468"); return c;
        }
        static void Studio(Vector3 look)
        {
            Lamp(look + new Vector3(.9f, 1.1f, 1.5f), look, new Color(1, .93f, .84f), 5.6f).shadowStrength = .7f; Lamp(look + new Vector3(-1.5f, .3f, 1.2f), look, new Color(.70f, .80f, 1f), 2.6f, 80, false); Lamp(look + new Vector3(-.3f, 1.2f, -1.4f), look, new Color(1, .85f, .7f), 5, 70, false);
        }
        /// <summary>摄影棚里的一只，双手抬到桌面高度，手掌朝下。</summary>
        static ICharacterRig Sit(string id, Vector3 look) { Studio(look); return PawsFactories.Characters.Create(id, new GameObject("Seat").transform, 0); }

        static Camera Front(string id) { Sit(id, new Vector3(0, 1.05f, 0)); return Cam(new Vector3(0, 1.14f, 2.1f), new Vector3(0, 1.055f, 0), 23); }
        static Camera Side(string id) { Sit(id, new Vector3(0, 1.05f, 0)); return Cam(new Vector3(1.9f, 1.22f, .55f), new Vector3(0, 1.13f, .06f), 18); }
        static Camera Bust(string id) { Rest(Sit(id, new Vector3(0, 1.10f, 0))); return Cam(new Vector3(0, 1.20f, 2.1f), new Vector3(0, 1.145f, 0), 17.5f); }
        static Camera Turn(string id) { Rest(Sit(id, new Vector3(0, 1.10f, 0))); return Cam(new Vector3(1.6f, 1.30f, 1.2f), new Vector3(0, 1.165f, .02f), 17.5f); }
        static Camera Hand(string id, bool palmSide)
        {
            var r = Sit(id, new Vector3(.21f, 1.0f, .5f)); r.SetFirstPerson(true); var arm = r.Arm(HandSide.Right); arm.Shoulder.localRotation = Quaternion.Euler(20, 12, 0); arm.Elbow.localRotation = Quaternion.Euler(-75, 0, 0);
            var p = arm.Palm.TransformPoint(new Vector3(0, 0, .01f)); var n = arm.Palm.up * (palmSide ? -1 : 1); var from = p + n * .42f + arm.Palm.forward * .10f + arm.Palm.right * (palmSide ? .10f : -.12f);
            Lamp(p + n * .8f + Vector3.up * .5f + Vector3.right * .4f, p, new Color(1, .95f, .88f), 1.6f, 60); var c = Cam(from, p, 30); c.transform.rotation = Quaternion.LookRotation(p - from, arm.Palm.forward); return c;
        }

        [PawsShot("animal_fox_front")] static Camera FoxFront() => Front("fox");
        [PawsShot("animal_otter_front")] static Camera OtterFront() => Front("otter");
        // 第二轮的十八只：正面半身，以及检查用的侧面
        [PawsShot("animal_face_raccoon", Width = 640, Height = 720)] static Camera Face_raccoon() => Bust("raccoon");
        [PawsShot("animal_face_cat", Width = 640, Height = 720)] static Camera Face_cat() => Bust("cat");
        [PawsShot("animal_face_badger", Width = 640, Height = 720)] static Camera Face_badger() => Bust("badger");
        [PawsShot("animal_face_shiba", Width = 640, Height = 720)] static Camera Face_shiba() => Bust("shiba");
        [PawsShot("animal_face_beaver", Width = 640, Height = 720)] static Camera Face_beaver() => Bust("beaver");
        [PawsShot("animal_face_rabbit", Width = 640, Height = 720)] static Camera Face_rabbit() => Bust("rabbit");
        [PawsShot("animal_face_capybara", Width = 640, Height = 720)] static Camera Face_capybara() => Bust("capybara");
        [PawsShot("animal_face_hedgehog", Width = 640, Height = 720)] static Camera Face_hedgehog() => Bust("hedgehog");
        [PawsShot("animal_face_bear", Width = 640, Height = 720)] static Camera Face_bear() => Bust("bear");
        [PawsShot("animal_face_wolf", Width = 640, Height = 720)] static Camera Face_wolf() => Bust("wolf");
        [PawsShot("animal_face_goat", Width = 640, Height = 720)] static Camera Face_goat() => Bust("goat");
        [PawsShot("animal_face_pig", Width = 640, Height = 720)] static Camera Face_pig() => Bust("pig");
        [PawsShot("animal_face_ferret", Width = 640, Height = 720)] static Camera Face_ferret() => Bust("ferret");
        [PawsShot("animal_face_panda", Width = 640, Height = 720)] static Camera Face_panda() => Bust("panda");
        [PawsShot("animal_face_lynx", Width = 640, Height = 720)] static Camera Face_lynx() => Bust("lynx");
        [PawsShot("animal_face_sloth", Width = 640, Height = 720)] static Camera Face_sloth() => Bust("sloth");
        [PawsShot("animal_face_sheep", Width = 640, Height = 720)] static Camera Face_sheep() => Bust("sheep");
        [PawsShot("animal_face_frog", Width = 640, Height = 720)] static Camera Face_frog() => Bust("frog");
        [PawsShot("animal_face_fox", Width = 640, Height = 720)] static Camera Face_fox() => Bust("fox");
        [PawsShot("animal_face_otter", Width = 640, Height = 720)] static Camera Face_otter() => Bust("otter");
        [PawsShot("animal_turn_fox", Width = 640, Height = 720)] static Camera Turn_fox() => Turn("fox");
        [PawsShot("animal_turn_raccoon", Width = 640, Height = 720)] static Camera Turn_raccoon() => Turn("raccoon");
        [PawsShot("animal_turn_cat", Width = 640, Height = 720)] static Camera Turn_cat() => Turn("cat");
        [PawsShot("animal_turn_badger", Width = 640, Height = 720)] static Camera Turn_badger() => Turn("badger");
        [PawsShot("animal_turn_shiba", Width = 640, Height = 720)] static Camera Turn_shiba() => Turn("shiba");
        [PawsShot("animal_turn_beaver", Width = 640, Height = 720)] static Camera Turn_beaver() => Turn("beaver");
        [PawsShot("animal_turn_rabbit", Width = 640, Height = 720)] static Camera Turn_rabbit() => Turn("rabbit");
        [PawsShot("animal_turn_capybara", Width = 640, Height = 720)] static Camera Turn_capybara() => Turn("capybara");
        [PawsShot("animal_turn_hedgehog", Width = 640, Height = 720)] static Camera Turn_hedgehog() => Turn("hedgehog");
        [PawsShot("animal_turn_bear", Width = 640, Height = 720)] static Camera Turn_bear() => Turn("bear");
        [PawsShot("animal_turn_wolf", Width = 640, Height = 720)] static Camera Turn_wolf() => Turn("wolf");
        [PawsShot("animal_turn_goat", Width = 640, Height = 720)] static Camera Turn_goat() => Turn("goat");
        [PawsShot("animal_turn_pig", Width = 640, Height = 720)] static Camera Turn_pig() => Turn("pig");
        [PawsShot("animal_turn_ferret", Width = 640, Height = 720)] static Camera Turn_ferret() => Turn("ferret");
        [PawsShot("animal_turn_panda", Width = 640, Height = 720)] static Camera Turn_panda() => Turn("panda");
        [PawsShot("animal_turn_lynx", Width = 640, Height = 720)] static Camera Turn_lynx() => Turn("lynx");
        [PawsShot("animal_turn_sloth", Width = 640, Height = 720)] static Camera Turn_sloth() => Turn("sloth");
        [PawsShot("animal_turn_sheep", Width = 640, Height = 720)] static Camera Turn_sheep() => Turn("sheep");
        [PawsShot("animal_turn_frog", Width = 640, Height = 720)] static Camera Turn_frog() => Turn("frog");
        [PawsShot("animal_fox_side")] static Camera FoxSide() => Side("fox");
        [PawsShot("animal_otter_side")] static Camera OtterSide() => Side("otter");
        [PawsShot("animal_fox_hand_back")] static Camera FoxBack() => Hand("fox", false);
        [PawsShot("animal_fox_hand_palm")] static Camera FoxPalm() => Hand("fox", true);
        [PawsShot("animal_otter_hand_back")] static Camera OtterBack() => Hand("otter", false);
        [PawsShot("animal_otter_hand_palm")] static Camera OtterPalm() => Hand("otter", true);

        [PawsShot("animal_fox_behind")] static Camera Behind() { Sit("fox", new Vector3(0, 1.05f, 0)); Lamp(new Vector3(-1, 2f, -1.6f), new Vector3(0, .95f, 0), Color.white, 6); return Cam(new Vector3(.9f, 1.35f, -1.9f), new Vector3(0, .98f, 0), 26); }
        /// <summary>手指握拢，指间夹一张白卡，看牌会不会被手指穿过。</summary>
        [PawsShot("animal_fox_hand_grip")] static Camera Grip()
        {
            var r = Sit("fox", new Vector3(.21f, 1.0f, .5f)); var arm = r.Arm(HandSide.Right); arm.Shoulder.localRotation = Quaternion.Euler(20, 12, 0); arm.Elbow.localRotation = Quaternion.Euler(-75, 0, 0);
            for (int i = 0; i < 5; i++) arm.Fingers[i].localRotation = Quaternion.Euler(26, 0, 0);
            Prim.Make(PrimitiveType.Cube, "Card", arm.CardGrip, Vector3.zero, new Vector3(SeatMetrics.CardWidth, SeatMetrics.CardHeight, SeatMetrics.CardThickness), PawsMat.Lit("#DCE6F2")); var p = arm.Palm.position; Lamp(p + new Vector3(.7f, .6f, .9f), p, new Color(1, .95f, .88f), 1.6f, 60); return Cam(p + new Vector3(.36f, .12f, .32f), p + new Vector3(0, .02f, 0), 32);
        }
        /// <summary>本人视角：头壳和围巾藏起来，看得到自己的围裙、双臂和手。</summary>
        [PawsShot("animal_fox_self")] static Camera Self()
        {
            var t = StubTable.Create(new GameObject("Table").transform, 5); var o = PawsFactories.Characters.Create("otter", t.SeatRoot(3), 3); Rest(o); var r = PawsFactories.Characters.Create("fox", t.SeatRoot(0), 0); Rest(r); r.SetFirstPerson(true);
            var e = r.Anchor(RigAnchor.Eye).position; var c = Cam(e, e + new Vector3(0, -.62f, .9f), 62); c.backgroundColor = new Color(.08f, .09f, .13f); return c;
        }

        // ---------- 自定义角色 ----------
        static readonly string[] sample = { "fox", "sheep", "frog", "hedgehog", "rabbit", "sloth", "bear", "goat" };
        /// <summary>一排八只，各穿一件，看戴得对不对。</summary>
        static Camera Rack(System.Func<int, AnimalLook> look, bool side = false)
        {
            var o = new Vector3(0, 1.12f, 0); Lamp(o + new Vector3(2.2f, 2.2f, 4), o, new Color(1, .94f, .86f), 34, 80).range = 14; Lamp(o + new Vector3(-3.4f, .8f, 3.4f), o, new Color(.72f, .82f, 1f), 12, 80, false).range = 14; Lamp(o + new Vector3(0, 2.4f, -3), o, new Color(1, .85f, .7f), 14, 90, false).range = 14;
            for (int i = 0; i < 8; i++) { var seat = new GameObject("Seat").transform; seat.SetPositionAndRotation(new Vector3((1.5f - i % 4) * .52f, i < 4 ? .56f : 0, i < 4 ? -.4f : 0), Quaternion.Euler(0, side ? 62 : 8 - i % 4 * 5, 0)); PawsFactories.Characters.Create(sample[i], seat, 0, look(i)); }
            Prim.Make(PrimitiveType.Cube, "Bar", null, new Vector3(0, .42f + .55f, -.12f), new Vector3(4, .98f, .1f), PawsMat.Lit("#3A3440")); return Cam(new Vector3(0, 1.62f, 7f), new Vector3(0, 1.42f, 0), 9.6f);
        }
        static string At(System.Collections.Generic.IReadOnlyList<LookItem> l, int i) => l[1 + i % (l.Count - 1)].Id;
        [PawsShot("look_hats", Width = 1920, Height = 1080)] static Camera Hats() => Rack(i => new AnimalLook { Hat = At(LookCatalog.Hats, i) });
        [PawsShot("look_hats2", Width = 1920, Height = 1080)] static Camera Hats2() => Rack(i => new AnimalLook { Hat = At(LookCatalog.Hats, i + 3), Neck = "bare" });
        [PawsShot("look_hats_side", Width = 1920, Height = 1080)] static Camera HatsSide() => Rack(i => new AnimalLook { Hat = At(LookCatalog.Hats, i), Earring = "hoop", Glasses = "round" }, true);
        [PawsShot("look_ears", Width = 1920, Height = 1080)] static Camera Earrings() => Rack(i => new AnimalLook { Earring = At(LookCatalog.Earrings, i), Glasses = At(LookCatalog.Glasses, i), Neck = LookCatalog.Necks[1 + i % 4].Id, Outfit = At(LookCatalog.Outfits, i) });
        [PawsShot("look_sizes", Width = 1920, Height = 1080)] static Camera Sizes() => Rack(i => new AnimalLook { Eyes = i % 2 == 0 ? 1.25f : .8f, Nose = i % 2 == 0 ? 1.4f : .7f, Ears = i % 2 == 0 ? 1.3f : .7f, Fur = LookCatalog.FurColors[(i * 4 + 11) % 15].Id, Cloth = LookCatalog.ClothColors[(i * 3 + 1) % 15].Id, Trim = LookCatalog.ClothColors[(i * 5 + 7) % 15].Id, Outfit = LookCatalog.Outfits[i % 4].Id });

        // ---------- 身体、衣服和眼睛 ----------
        /// <summary>两排五只站在一起看上半身。turn 是整体转多少度，180 看后背。</summary>
        static Camera Bodies(int from, float turn, System.Func<int, AnimalLook> look, System.Func<int, string> who = null, bool rest = true)
        {
            var o = new Vector3(0, .9f, 0); Lamp(o + new Vector3(2.2f, 2.0f, 4), o, new Color(1, .94f, .86f), 34, 80).range = 14; Lamp(o + new Vector3(-3.4f, .8f, 3.4f), o, new Color(.72f, .82f, 1f), 13, 80, false).range = 14; Lamp(o + new Vector3(0, 2.4f, -3), o, new Color(1, .85f, .7f), 14, 90, false).range = 14;
            for (int i = 0; i < 10; i++)
            {
                var seat = new GameObject("Seat").transform; seat.SetPositionAndRotation(new Vector3((2 - i % 5) * .70f, i < 5 ? .78f : 0, i < 5 ? -.7f : 0), Quaternion.Euler(0, turn, 0)); string id = who != null ? who(i) : AnimalCatalog.All[(from + i) % 20].Id; var r = PawsFactories.Characters.Create(id, seat, 0, look(i)); if (rest) Rest(r);
                foreach (var t in r.Root.GetComponentsInChildren<MeshRenderer>()) if (i < 5 && t.name == "Torso") t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            for (int i = 0; i < 2; i++) Prim.Make(PrimitiveType.Cube, "Bar", null, new Vector3(0, i * .78f + .32f, .46f - i * .7f), new Vector3(8, .72f, .1f), PawsMat.Lit("#3A3440")); return Cam(new Vector3(0, 1.55f, 8.6f), new Vector3(0, 1.40f, 0), 11.6f);
        }
        static AnimalLook Bare(int i) => new AnimalLook { Outfit = "bare", Neck = "bare" };
        [PawsShot("body_bare_a", Width = 1920, Height = 1000)] static Camera BareA() => Bodies(0, 0, Bare);
        [PawsShot("body_bare_b", Width = 1920, Height = 1000)] static Camera BareB() => Bodies(10, 0, Bare);
        [PawsShot("body_back_a", Width = 1920, Height = 1000)] static Camera BackA() => Bodies(0, 150, Bare);
        [PawsShot("body_back_b", Width = 1920, Height = 1000)] static Camera BackB() => Bodies(10, 150, Bare);
        [PawsShot("body_usual_a", Width = 1920, Height = 1000)] static Camera UsualA() => Bodies(0, 12, i => null);
        [PawsShot("body_usual_b", Width = 1920, Height = 1000)] static Camera UsualB() => Bodies(10, 12, i => null);
        static readonly string[] wearers = { "fox", "cat", "bear", "raccoon", "panda", "wolf", "shiba", "rabbit", "sheep", "frog" };
        /// <summary>六件正装，每件穿在两只动物身上，脖子跟着衣服配。</summary>
        static AnimalLook Smart(int i) => new AnimalLook { Outfit = LookCatalog.Outfits[9 + (i < 5 ? i : i - 5 + (i == 5 ? 5 : -1)) % 6].Id, Hat = i == 1 || i == 7 ? "tophat" : "", Cloth = i == 0 ? "#2F4C7A" : i == 2 ? "#A23B4E" : i == 3 ? "#B8392E" : "" };
        static readonly string[] smart = { "fox", "cat", "rabbit", "panda", "raccoon", "bear", "sheep", "otter", "frog", "goat" };
        [PawsShot("body_smart", Width = 1920, Height = 1000)] static Camera SmartFront() => Bodies(0, 0, Smart, i => smart[i], false);
        [PawsShot("body_smart_rest", Width = 1920, Height = 1000)] static Camera SmartRest() => Bodies(0, 24, Smart, i => smart[i]);
        [PawsShot("body_smart_back", Width = 1920, Height = 1000)] static Camera SmartBack() => Bodies(0, 180, Smart, i => smart[i]);
        static AnimalLook Wear(int i) => new AnimalLook { Outfit = LookCatalog.Outfits[i % LookCatalog.Outfits.Count].Id, Neck = "bare" };
        [PawsShot("body_wear", Width = 1920, Height = 1000)] static Camera WearFront() => Bodies(0, 14, Wear, i => wearers[i]);
        [PawsShot("body_wear_back", Width = 1920, Height = 1000)] static Camera WearBack() => Bodies(0, 160, Wear, i => wearers[i]);

        /// <summary>同一只的眼睛：平常、看左、看右下、半闭、闭上。</summary>
        static Camera EyeRow(params string[] ids)
        {
            var o = new Vector3(0, 1.2f, 0); Lamp(o + new Vector3(1.6f, 1.8f, 3.4f), o, new Color(1, .94f, .86f), 22, 80).range = 14; Lamp(o + new Vector3(-2.6f, .6f, 3f), o, new Color(.72f, .82f, 1f), 8, 80, false).range = 14;
            for (int row = 0; row < ids.Length; row++) for (int i = 0; i < 5; i++)
            {
                var seat = new GameObject("Seat").transform; seat.position = new Vector3((2 - i) * .46f, (ids.Length - 1 - row) * .42f, 0); var r = PawsFactories.Characters.Create(ids[row], seat, 0, new AnimalLook { Neck = "bare" }); var e = r.Root.GetComponentInChildren<EyeLife>();
                foreach (var m in r.Root.GetComponentsInChildren<MeshRenderer>()) if (!m.transform.IsChildOf(r.Head)) m.enabled = false;
                if (i > 0) e.Hold(i == 1 ? new Vector2(-20, 2) : i == 2 ? new Vector2(16, -15) : Vector2.zero, i == 3 ? .55f : i == 4 ? 1 : 0);
            }
            float mid = 1.2f + (ids.Length - 1) * .21f; return Cam(new Vector3(0, mid, 9f), new Vector3(0, mid, 0), ids.Length * 2.75f);
        }
        [PawsShot("eyes_a", Width = 1920, Height = 1380)] static Camera EyesA() => EyeRow("fox", "cat", "rabbit", "sloth");
        [PawsShot("eyes_b", Width = 1920, Height = 1380)] static Camera EyesB() => EyeRow("frog", "goat", "panda", "beaver");

        /// <summary>同一只的耳朵：平常、头刚从左边甩过来、刚从右边甩过来、点头、抖右耳。</summary>
        static Camera EarRow(params string[] ids)
        {
            var o = new Vector3(0, 1.2f, 0); Lamp(o + new Vector3(1.6f, 1.8f, 3.4f), o, new Color(1, .94f, .86f), 22, 80).range = 14; Lamp(o + new Vector3(-2.6f, .6f, 3f), o, new Color(.72f, .82f, 1f), 8, 80, false).range = 14;
            for (int row = 0; row < ids.Length; row++) for (int i = 0; i < 5; i++)
            {
                var seat = new GameObject("Seat").transform; seat.position = new Vector3((2 - i) * .52f, (ids.Length - 1 - row) * .46f, 0); var r = PawsFactories.Characters.Create(ids[row], seat, 0, new AnimalLook { Neck = "bare", Earring = row == 0 ? "hoop" : "" }); var e = r.Root.GetComponentInChildren<EarLife>(); foreach (var m in r.Root.GetComponentsInChildren<MeshRenderer>()) if (!m.transform.IsChildOf(r.Head)) m.enabled = false;
                var from = i == 1 ? new Vector3(0, -60, 0) : i == 2 ? new Vector3(0, 60, 0) : i == 3 ? new Vector3(-38, 0, 0) : Vector3.zero; r.Head.localEulerAngles = from; for (int k = 0; k < 10; k++) e.Advance(1 / 60f, false); if (i == 4) e.Flick(1); for (int k = 1; k <= (i == 4 ? 4 : 13); k++) { r.Head.localRotation = Quaternion.Euler(from * (1 - Mathf.Clamp01(k / 11f))); e.Advance(1 / 60f, false); }
            }
            float mid = 1.26f + (ids.Length - 1) * .23f; return Cam(new Vector3(0, mid, 9f), new Vector3(0, mid, 0), ids.Length * 3.1f);
        }
        [PawsShot("ears_a", Width = 1920, Height = 1380)] static Camera EarsA() => EarRow("fox", "rabbit", "goat", "pig");
        [PawsShot("ears_b", Width = 1920, Height = 1380)] static Camera EarsB() => EarRow("lynx", "cat", "bear", "wolf");

        /// <summary>同一只的鼻子：平常、头刚从左边甩过来、刚从右边甩过来、点头、嗅一下。</summary>
        static Camera NoseRow(params string[] ids)
        {
            var o = new Vector3(0, 1.2f, 0); Lamp(o + new Vector3(1.6f, 1.8f, 3.4f), o, new Color(1, .94f, .86f), 22, 80).range = 14; Lamp(o + new Vector3(-2.6f, .6f, 3f), o, new Color(.72f, .82f, 1f), 8, 80, false).range = 14;
            for (int row = 0; row < ids.Length; row++) for (int i = 0; i < 5; i++)
            {
                var seat = new GameObject("Seat").transform; seat.position = new Vector3((2 - i) * .42f, (ids.Length - 1 - row) * .40f, 0); var r = PawsFactories.Characters.Create(ids[row], seat, 0, new AnimalLook { Neck = "bare" }); var e = r.Root.GetComponentInChildren<NoseLife>(); foreach (var m in r.Root.GetComponentsInChildren<Renderer>()) if (!m.transform.IsChildOf(r.Head)) m.enabled = false;
                var face = Quaternion.Euler(0, 24, 0); var from = i == 1 ? new Vector3(0, -60, 0) : i == 2 ? new Vector3(0, 60, 0) : i == 3 ? new Vector3(-38, 0, 0) : Vector3.zero; r.Head.localRotation = face * Quaternion.Euler(from); for (int k = 0; k < 10; k++) e.Advance(1 / 60f, false); if (i == 4) e.Sniff(); for (int k = 1; k <= (i == 4 ? 5 : 12); k++) { r.Head.localRotation = face * Quaternion.Euler(from * (1 - Mathf.Clamp01(k / 11f))); e.Advance(1 / 60f, i == 4); }
            }
            float mid = 1.22f + (ids.Length - 1) * .20f; return Cam(new Vector3(0, mid, 9f), new Vector3(0, mid, 0), ids.Length * 2.6f);
        }
        [PawsShot("nose_a", Width = 1920, Height = 1380)] static Camera NoseA() => NoseRow("fox", "bear", "pig", "otter");
        [PawsShot("nose_b", Width = 1920, Height = 1380)] static Camera NoseB() => NoseRow("cat", "frog", "capybara", "hedgehog");

        /// <summary>同一只的嘴：闭着、小声、大声、收圆、侧面看大声。</summary>
        static Camera MouthRow(params string[] ids)
        {
            var o = new Vector3(0, 1.2f, 0); Lamp(o + new Vector3(1.6f, 1.8f, 3.4f), o, new Color(1, .94f, .86f), 22, 80).range = 14; Lamp(o + new Vector3(-2.6f, .6f, 3f), o, new Color(.72f, .82f, 1f), 8, 80, false).range = 14;
            for (int row = 0; row < ids.Length; row++) for (int i = 0; i < 5; i++)
            {
                var seat = new GameObject("Seat").transform; seat.position = new Vector3((2 - i) * .46f, (ids.Length - 1 - row) * .42f, 0); var r = PawsFactories.Characters.Create(ids[row], seat, 0, new AnimalLook { Neck = "bare" }); foreach (var m in r.Root.GetComponentsInChildren<MeshRenderer>()) if (!m.transform.IsChildOf(r.Head)) m.enabled = false;
                r.Root.GetComponentInChildren<MouthLife>().Hold(i == 0 ? 0 : i == 1 ? .4f : 1, i == 3 ? 1 : 0); if (i == 4) r.Head.localRotation = Quaternion.Euler(0, 42, 0);
            }
            float mid = 1.2f + (ids.Length - 1) * .21f; return Cam(new Vector3(0, mid, 9f), new Vector3(0, mid, 0), ids.Length * 2.75f);
        }
        [PawsShot("mouth_a", Width = 1920, Height = 1500)] static Camera MouthA() => MouthRow("otter", "fox", "raccoon", "cat", "badger");
        [PawsShot("mouth_b", Width = 1920, Height = 1500)] static Camera MouthB() => MouthRow("shiba", "beaver", "rabbit", "capybara", "hedgehog");
        [PawsShot("mouth_c", Width = 1920, Height = 1500)] static Camera MouthC() => MouthRow("bear", "wolf", "goat", "pig", "ferret");
        [PawsShot("mouth_d", Width = 1920, Height = 1500)] static Camera MouthD() => MouthRow("panda", "lynx", "sloth", "sheep", "frog");

        /// <summary>八只动物的右手背，比毛色和毛的长短。</summary>
        [PawsShot("body_hands", Width = 1920, Height = 900)] static Camera Hands()
        {
            string[] ids = { "fox", "cat", "raccoon", "panda", "sheep", "lynx", "pig", "frog", "bear", "shiba", "ferret", "sloth" }; var o = new Vector3(0, 1.0f, 0); Lamp(o + new Vector3(1.2f, 2.6f, 2f), o, new Color(1, .94f, .86f), 16, 80).range = 9; Lamp(o + new Vector3(-2, 1.4f, 2.2f), o, new Color(.72f, .82f, 1f), 7, 80, false).range = 9;
            for (int i = 0; i < 12; i++) { var seat = new GameObject("Seat").transform; var r = PawsFactories.Characters.Create(ids[i], seat, 0, new AnimalLook { Outfit = "bare" }); r.SetFirstPerson(true); var a = r.Arm(HandSide.Right); a.Shoulder.SetPositionAndRotation(new Vector3((i % 6 - 2.5f) * -.27f, i < 6 ? 1.32f : .72f, 0), Quaternion.LookRotation(Vector3.up, Vector3.forward)); a.Elbow.localRotation = a.Wrist.localRotation = Quaternion.identity; foreach (var m in r.Root.GetComponentsInChildren<MeshRenderer>()) if (!m.transform.IsChildOf(a.Shoulder)) m.enabled = false; }
            return Cam(new Vector3(0, 1.40f, 6f), new Vector3(0, 1.40f, 0), 12.6f);
        }

        /// <summary>二十只排成两排，比配色。没做头形的先用最接近的头。</summary>
        [PawsShot("animal_lineup", Width = 1920, Height = 1080)] static Camera Lineup()
        {
            Studio(new Vector3(0, 1.1f, 0)); foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) { l.type = LightType.Directional; l.intensity *= .11f; l.shadows = LightShadows.None; }
            for (int i = 0; i < 20; i++) { var seat = new GameObject("Seat").transform; seat.position = new Vector3((4.5f - i % 10) * .60f, i < 10 ? .76f : 0, i < 10 ? -.6f : 0); PawsFactories.Characters.Create(AnimalCatalog.All[i].Id, seat, 0); }
            for (int i = 0; i < 2; i++) Prim.Make(PrimitiveType.Cube, "Bar", null, new Vector3(0, i * .76f + .36f, .30f - i * .6f), new Vector3(8, .72f, .2f), PawsMat.Lit("#3A3440"));
            return Cam(new Vector3(0, 1.75f, 9f), new Vector3(0, 1.44f, 0), 21.5f);
        }

        /// <summary>二十只的黑色剪影，顺序同资料编号，看不靠颜色能不能分出来。</summary>
        [PawsShot("animal_silhouette", Width = 1920, Height = 480)] static Camera Silhouette()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = Color.black; RenderSettings.reflectionIntensity = 0; var black = PawsMat.Glow(Color.black, 0);
            for (int i = 0; i < 20; i++) { var seat = new GameObject("Seat").transform; seat.position = new Vector3((4.5f - i % 10) * .47f, i < 10 ? .56f : 0, 0); PawsFactories.Characters.Create(AnimalCatalog.All[i].Id, seat, 0); }
            foreach (var m in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) { var l = m.sharedMaterials; for (int i = 0; i < l.Length; i++) l[i] = black; m.sharedMaterials = l; m.enabled = m.name == "Shell" || m.name == "Scarf"; }
            var c = Cam(new Vector3(0, 1.485f, 20f), new Vector3(0, 1.485f, 0), 3.6f); c.backgroundColor = new Color(.86f, .85f, .82f); return c;
        }

        /// <summary>正式餐馆的六人桌，从 0 号位平时的视角看过去。第一个是自己，后面五只按座位顺序。</summary>
        static Camera Diner(params string[] ids)
        {
            var t = PawsFactories.Table(new GameObject("Table").transform, 6); Camera eye = null;
            for (int i = 0; i < 6; i++) { var r = PawsFactories.Characters.Create(ids[i], t.SeatRoot(i), i); Rest(r); t.SetNamePlate(i, AnimalCatalog.Find(ids[i]).DisplayName); if (i == 0) { r.SetFirstPerson(true); eye = PawsFactories.SeatCamera(r).Camera; } }
            return eye;
        }
        [PawsShot("animal_diner_a", Width = 1920, Height = 1080)] static Camera DinerA() => Diner("otter", "raccoon", "goat", "frog", "panda", "hedgehog");
        [PawsShot("animal_diner_b", Width = 1920, Height = 1080)] static Camera DinerB() => Diner("fox", "beaver", "wolf", "sheep", "rabbit", "pig");
        [PawsShot("animal_diner_c", Width = 1920, Height = 1080)] static Camera DinerC() => Diner("otter", "badger", "bear", "capybara", "sloth", "cat");
        [PawsShot("animal_diner_d", Width = 1920, Height = 1080)] static Camera DinerD() => Diner("bear", "ferret", "shiba", "lynx", "fox", "otter");

        /// <summary>坐在 0 号位看对面两只，用占位桌。</summary>
        [PawsShot("animal_across")] static Camera Across()
        {
            var t = StubTable.Create(new GameObject("Table").transform, 5); int n = 0;
            foreach (var id in new[] { "fox", "otter" }) { var r = PawsFactories.Characters.Create(id, t.SeatRoot(2 + n), 2 + n); n++; Rest(r); }
            var p = SeatMetrics.Seat(0, 5); var c = Cam(p.position + p.rotation * SeatMetrics.Eye, new Vector3(0, .92f, .55f), 50); c.backgroundColor = new Color(.08f, .09f, .13f); return c;
        }
        /// <summary>双手平放在桌面。</summary>
        static void Rest(ICharacterRig r)
        {
            foreach (HandSide s in new[] { HandSide.Left, HandSide.Right })
            {
                var a = r.Arm(s); float m = s == HandSide.Right ? 1 : -1; Vector3 w = SeatMetrics.For(new Vector3(.17f, .765f, .36f), s), sh = SeatMetrics.For(SeatMetrics.Shoulder, s), d = w - sh; float L = d.magnitude;
                float x = (L * L + a.UpperLength * a.UpperLength - a.ForeLength * a.ForeLength) / (2 * L), h = Mathf.Sqrt(Mathf.Max(0, a.UpperLength * a.UpperLength - x * x)); var pole = Vector3.ProjectOnPlane(new Vector3(m * .8f, -.6f, -.2f), d).normalized; var e = sh + d.normalized * x + pole * h;
                Quaternion W(Vector3 f) => r.Root.rotation * Quaternion.LookRotation(f, Vector3.up); a.Shoulder.rotation = W(e - sh); a.Elbow.rotation = W(w - e); a.Wrist.rotation = W(new Vector3(-m * .25f, -.03f, 1));
            }
        }
    }
}
