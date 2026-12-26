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
        static Camera Gait(string id, float speed, string outfit = "")
        {
            for (int i = 0; i < 6; i++) { var look = new AnimalLook { Outfit = outfit }; float stride = .30f + .27f * speed, full = stride / speed; Go(id, new Vector3((i - 2.5f) * 1.02f, 0, 0), 90, speed, 1.2f + full * i / 6f, look); } return Cam(new Vector3(0, 1.0f, 7.4f), new Vector3(0, .72f, 0), 25);
        }
        [PawsShot("walk_gait_walk")] static Camera G1() => Gait("fox", WalkMetrics.Walk);
        [PawsShot("walk_gait_run")] static Camera G2() => Gait("cat", WalkMetrics.Run);
        [PawsShot("walk_gait_gown")] static Camera G3() => Gait("rabbit", WalkMetrics.Walk, "gown");
        [PawsShot("walk_gait_bare")] static Camera G4() => Gait("raccoon", WalkMetrics.Walk, "bare");
        [PawsShot("walk_wear")] static Camera Wear()
        {
            string[] who = { "wolf", "rabbit", "shiba", "badger", "lynx", "panda", "goat", "fox" }, wear = { "suit", "gown", "tang", "trench", "pilot", "apron", "sweater", "bare" };
            for (int i = 0; i < 8; i++) Go(who[i], new Vector3((i % 4 - 1.5f) * .95f, 0, i < 4 ? -1.1f : .5f), i % 2 == 0 ? 25 : -25, i < 4 ? 0 : 1.6f, .9f, new AnimalLook { Outfit = wear[i] }); return Cam(new Vector3(0, 2.1f, 5.6f), new Vector3(0, .72f, 0), 30);
        }
    }
}
