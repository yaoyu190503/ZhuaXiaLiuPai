using System.Linq;
using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Shared;

namespace Paws.Characters.Editor
{
    /// <summary>站着和走路的动物。</summary>
    static class WalkerShots
    {
        static void Light(Vector3 at, Vector3 look, Color c, float power, bool shadow) { var l = new GameObject("Light").AddComponent<Light>(); l.type = LightType.Spot; l.transform.position = at; l.transform.LookAt(look); l.color = c; l.intensity = power; l.range = 14; l.spotAngle = 80; l.innerSpotAngle = 50; l.shadows = shadow ? LightShadows.Soft : LightShadows.None; }
        static Camera Cam(Vector3 at, Vector3 look, float fov)
        {
            Prim.Make(PrimitiveType.Cube, "Floor", null, new Vector3(0, -.05f, 0), new Vector3(12, .1f, 12), PawsMat.Lit("#6E675F", .1f)); Light(new Vector3(2.4f, 3.4f, 4.2f), new Vector3(0, .6f, 0), new Color(1, .94f, .86f), 14, true); Light(new Vector3(-3.4f, 2.2f, 2.4f), new Vector3(0, .7f, 0), new Color(.72f, .82f, 1), 7, false); Light(new Vector3(0, 3.2f, -4.2f), new Vector3(0, .8f, 0), new Color(1, .88f, .74f), 10, false);
            var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = at; c.transform.LookAt(look); c.fieldOfView = fov; c.nearClipPlane = .05f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = PawsMat.Hex("#4B5468"); return c;
        }
        /// <summary>走 seconds 秒，停在 at。速度是 speed，朝 yaw。</summary>
        internal static Walker Go(string id, Vector3 at, float yaw, float speed, float seconds, AnimalLook look = null, float view = 0)
        {
            var w = new Walker(AnimalCatalog.Find(id), AnimalLook.Clean(look), null); var d = Quaternion.Euler(0, yaw, 0) * Vector3.forward * speed; var p = at - d * seconds; w.Put(p, yaw); int n = Mathf.RoundToInt(seconds * 60); for (int i = 0; i < n; i++) { p += d / 60; w.Step(p, yaw + view, 4, 1 / 60f); } return w;
        }
        static readonly string[] All = AnimalCatalog.All.Select(a => a.Id).ToArray();
        static Camera Row(int from, float yaw, bool back)
        {
            for (int i = 0; i < 5; i++) Go(All[from + i], new Vector3((i - 2) * .82f, 0, 0), back ? 180 + yaw : yaw, 0, .5f); return Cam(new Vector3(0, 1.25f, 5.6f), new Vector3(0, .80f, 0), 25);
        }
        [PawsShot("walk_front_1")] static Camera F1() => Row(0, 0, false);
        [PawsShot("walk_front_2")] static Camera F2() => Row(5, 0, false);
        [PawsShot("walk_front_3")] static Camera F3() => Row(10, 0, false);
        [PawsShot("walk_front_4")] static Camera F4() => Row(15, 0, false);
        [PawsShot("walk_back_1")] static Camera B1() => Row(0, 28, true);
        [PawsShot("walk_back_2")] static Camera B2() => Row(5, 28, true);
        [PawsShot("walk_back_3")] static Camera B3() => Row(10, 28, true);
        [PawsShot("walk_back_4")] static Camera B4() => Row(15, 28, true);
        /// <summary>一个来回分六格。front：从正前面看。</summary>
        static Camera Gait(string id, float speed, string outfit = "", bool front = false)
        {
            for (int i = 0; i < 6; i++) { var look = new AnimalLook { Outfit = outfit }; float full = Walker.StrideOf(speed) / speed; Go(id, new Vector3((i - 2.5f) * (front ? .86f : 1.12f), 0, 0), front ? 0 : 90, speed, 1.2f + full * i / 6f, look); } return Cam(new Vector3(0, 1.0f, 7.4f), new Vector3(0, .72f, 0), front ? 21 : 27);
        }
        [PawsShot("walk_gait_walk")] static Camera G1() => Gait("fox", WalkMetrics.Walk);
        [PawsShot("walk_gait_run")] static Camera G2() => Gait("cat", WalkMetrics.Run);
        [PawsShot("walk_gait_walk_front")] static Camera G5() => Gait("fox", WalkMetrics.Walk, "", true);
        [PawsShot("walk_gait_run_front")] static Camera G6() => Gait("cat", WalkMetrics.Run, "", true);
        static readonly HallSeat Sofa = new HallSeat { High = .45f, Knee = .33f }, Stool = new HallSeat { High = .56f, Lean = 3, Knee = .20f, Foot = .16f, RestZ = .34f, RestY = .815f };
        /// <summary>抽烟：六个不同的时刻。view 是头往哪边转。</summary>
        static Camera Smokes(string id, float view, float speed, bool side, HallSeat seat = null, string outfit = "")
        {
            float[] when = { .28f, .62f, 1.4f, 2.05f, 3.2f, 5.0f }; for (int i = 0; i < 6; i++)
            {
                var at = new Vector3((i - 2.5f) * .95f, 0, 0); float yaw = side ? 62 : 0; var w = new Walker(AnimalCatalog.Find(id), AnimalLook.Clean(new AnimalLook { Outfit = outfit }), null) { Seat = seat, Smoking = true }; var d = Quaternion.Euler(0, yaw, 0) * Vector3.forward * speed; var p = at - d * when[i]; w.Put(p, yaw); var puff = new Paws.Hands.CigaretteView(null, 1); int seen = 0;
                for (float t = 0; t < when[i]; t += 1 / 60f) { p += d / 60; w.Step(p, yaw + view, 0, 1 / 60f); var s = w.Smoke; puff.Show(s.Out); puff.Set(s.At, s.At, 1, true, s.Heat); if (seen != s.Puffs) { seen = s.Puffs; puff.Exhale(s.Mouth, s.Way); } puff.Tick(1 / 60f); }
            }
            return Cam(new Vector3(0, 1.15f, 6.6f), new Vector3(0, .98f, 0), 27);
        }
        [PawsShot("walk_smoke_front")] static Camera Sm1() => Smokes("fox", 0, 0, false);
        [PawsShot("walk_smoke_side")] static Camera Sm2() => Smokes("cat", 0, 0, true);
        [PawsShot("walk_smoke_left")] static Camera Sm3() => Smokes("fox", -58, 0, false);
        [PawsShot("walk_smoke_right")] static Camera Sm4() => Smokes("bear", 58, 0, false);
        [PawsShot("walk_smoke_walk")] static Camera Sm5() => Smokes("panda", 0, WalkMetrics.Walk, true, null, "gown");
        [PawsShot("walk_smoke_sofa")] static Camera Sm6() => Smokes("rabbit", 0, 0, false, Sofa);
        [PawsShot("walk_smoke_stool")] static Camera Sm7() => Smokes("fox", 0, 0, false, Stool);
        /// <summary>跳一下：从离地到落地后，六个时刻。</summary>
        static Camera Jumps(string id, float speed, bool side, string outfit = "")
        {
            float all = 2 * WalkMetrics.JumpSpeed / WalkMetrics.Gravity; for (int i = 0; i < 6; i++)
            {
                var at = new Vector3((i - 2.5f) * 1.05f, 0, 0); float yaw = side ? 90 : 0, until = i < 5 ? all * (.08f + .22f * i) : all + .07f; var w = new Walker(AnimalCatalog.Find(id), AnimalLook.Clean(new AnimalLook { Outfit = outfit }), null); var d = Quaternion.Euler(0, yaw, 0) * Vector3.forward * speed; var p = at - d * (until + .8f); w.Put(p, yaw);
                for (float t = -.8f; t < until; t += 1 / 60f) { p += d / 60; p.y = t <= 0 ? 0 : Mathf.Max(0, WalkMetrics.JumpSpeed * t - .5f * WalkMetrics.Gravity * t * t); w.Step(p, yaw, 0, 1 / 60f); }
            }
            return Cam(new Vector3(0, 1.05f, 7.4f), new Vector3(0, .92f, 0), 28);
        }
        [PawsShot("walk_jump_front")] static Camera J1() => Jumps("fox", 0, false);
        [PawsShot("walk_jump_side")] static Camera J2() => Jumps("cat", 0, true);
        [PawsShot("walk_jump_run")] static Camera J3() => Jumps("fox", WalkMetrics.Run, true);
        [PawsShot("walk_jump_gown")] static Camera J4() => Jumps("rabbit", WalkMetrics.Walk, true, "gown");

        [PawsShot("walk_sit")] static Camera Sit()
        {
            string[] who = { "wolf", "rabbit", "shiba", "badger", "cat", "panda" }, wear = { "suit", "gown", "tang", "trench", "", "apron" };
            for (int i = 0; i < 6; i++) { var seat = i < 3 ? Sofa : Stool; var at = new Vector3((i - 2.5f) * .95f, 0, 0); Prim.Make(PrimitiveType.Cube, "Seat", null, at + Vector3.up * seat.High / 2, new Vector3(.34f, seat.High, .34f), PawsMat.Lit("#7A2F3B", .1f)); var w = new Walker(AnimalCatalog.Find(who[i]), new AnimalLook { Outfit = wear[i] }, null) { Seat = new HallSeat { High = seat.High, Lean = seat.Lean, Knee = seat.Knee, Foot = seat.Foot, RestZ = seat.RestZ, RestY = seat.RestY, Yaw = i % 3 == 1 ? 20 : i % 3 == 0 ? 60 : -50 } }; w.Put(at, w.Seat.Yaw); for (int n = 0; n < 30; n++) w.Step(at, w.Seat.Yaw, 4, 1 / 60f); }
            return Cam(new Vector3(0, 1.25f, 6.4f), new Vector3(0, .72f, 0), 25);
        }
        /// <summary>二十一点的庄家：正面、侧面、伸手发牌、背面。</summary>
        [PawsShot("walk_dealer")] static Camera Dealer()
        {
            for (int i = 0; i < 4; i++) { var w = Go(AnimalCatalog.Dealer, new Vector3((i - 1.5f) * 1.02f, 0, 0), i == 1 ? 62 : i == 3 ? 205 : 0, 0, .5f); if (i != 2) continue; for (int k = 0; k < 40; k++) { if (k == 2) w.Reach(HandSide.Left, new Vector3(.86f, .84f, .42f), 2); w.Step(w.Root.position, 20, 14, 1 / 60f); } }
            return Cam(new Vector3(0, 1.25f, 5.0f), new Vector3(0, .78f, 0), 24);
        }
        [PawsShot("walk_dealer_face")] static Camera DealerFace() { Go(AnimalCatalog.Dealer, new Vector3(-.30f, 0, 0), 0, 0, .5f); Go(AnimalCatalog.Dealer, new Vector3(.36f, 0, 0), -52, 0, .5f); return Cam(new Vector3(0, 1.30f, 2.6f), new Vector3(0, 1.10f, 0), 24); }
        [PawsShot("walk_gait_gown")] static Camera G3() => Gait("rabbit", WalkMetrics.Walk, "gown");
        [PawsShot("walk_gait_bare")] static Camera G4() => Gait("raccoon", WalkMetrics.Walk, "bare");
        [PawsShot("walk_wear")] static Camera Wear()
        {
            string[] who = { "wolf", "rabbit", "shiba", "badger", "lynx", "panda", "goat", "fox" }, wear = { "suit", "gown", "tang", "trench", "pilot", "apron", "sweater", "bare" };
            for (int i = 0; i < 8; i++) Go(who[i], new Vector3((i % 4 - 1.5f) * .95f, 0, i < 4 ? -1.1f : .5f), i % 2 == 0 ? 25 : -25, i < 4 ? 0 : 1.6f, .9f, new AnimalLook { Outfit = wear[i] }); return Cam(new Vector3(0, 2.1f, 5.6f), new Vector3(0, .72f, 0), 30);
        }
    }
}
