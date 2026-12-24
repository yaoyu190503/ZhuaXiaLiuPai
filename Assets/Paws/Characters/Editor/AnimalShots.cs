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
            var l = new GameObject("Light").AddComponent<Light>(); l.type = LightType.Spot; l.transform.position = at; l.transform.LookAt(look); l.color = c; l.intensity = power; l.range = 8; l.spotAngle = angle; l.innerSpotAngle = angle * .6f; l.shadows = shadow ? LightShadows.Soft : LightShadows.None; return l;
        }
        static Camera Cam(Vector3 at, Vector3 look, float fov)
        {
            var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = at; c.transform.LookAt(look); c.fieldOfView = fov; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = PawsMat.Hex("#4B5468"); return c;
        }
        static void Studio(Vector3 look)
        {
            Lamp(look + new Vector3(.9f, 1.1f, 1.5f), look, new Color(1, .93f, .82f), 22); Lamp(look + new Vector3(-1.5f, .3f, 1.2f), look, new Color(.70f, .80f, 1f), 8, 80, false); Lamp(look + new Vector3(-.3f, 1.2f, -1.4f), look, new Color(1, .85f, .7f), 16, 70, false);
        }
        /// <summary>摄影棚里的一只，双手抬到桌面高度，手掌朝下。</summary>
        static ICharacterRig Sit(string id, Vector3 look) { Studio(look); return PawsFactories.Characters.Create(id, new GameObject("Seat").transform, 0); }

        static Camera Front(string id) { Sit(id, new Vector3(0, 1.05f, 0)); return Cam(new Vector3(0, 1.14f, 2.1f), new Vector3(0, 1.00f, 0), 23); }
        static Camera Side(string id) { Sit(id, new Vector3(0, 1.05f, 0)); return Cam(new Vector3(1.9f, 1.22f, .55f), new Vector3(0, 1.08f, .03f), 19); }
        static Camera Hand(string id, bool palmSide)
        {
            var r = Sit(id, new Vector3(.21f, 1.0f, .5f)); var arm = r.Arm(HandSide.Right); arm.Shoulder.localRotation = Quaternion.Euler(20, 12, 0); arm.Elbow.localRotation = Quaternion.Euler(-75, 0, 0);
            var p = arm.Palm.TransformPoint(new Vector3(0, 0, .01f)); var n = arm.Palm.up * (palmSide ? -1 : 1); var from = p + n * .42f + arm.Palm.forward * .10f + arm.Palm.right * (palmSide ? .10f : -.12f);
            Lamp(p + n * .8f + Vector3.up * .5f + Vector3.right * .4f, p, new Color(1, .95f, .88f), 5, 50); var c = Cam(from, p, 30); c.transform.rotation = Quaternion.LookRotation(p - from, arm.Palm.forward); return c;
        }

        [PawsShot("animal_fox_front")] static Camera FoxFront() => Front("fox");
        [PawsShot("animal_otter_front")] static Camera OtterFront() => Front("otter");
        [PawsShot("animal_fox_side")] static Camera FoxSide() => Side("fox");
        [PawsShot("animal_otter_side")] static Camera OtterSide() => Side("otter");
        [PawsShot("animal_fox_hand_back")] static Camera FoxBack() => Hand("fox", false);
        [PawsShot("animal_fox_hand_palm")] static Camera FoxPalm() => Hand("fox", true);
        [PawsShot("animal_otter_hand_back")] static Camera OtterBack() => Hand("otter", false);
        [PawsShot("animal_otter_hand_palm")] static Camera OtterPalm() => Hand("otter", true);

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
