using UnityEngine;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>桌子上方的黑色吊灯，和整桌的灯光。造型取自牌面“灯下黑”。</summary>
    static class PendantLamp
    {
        const float H = .19f;
        static Mesh Shell(bool inside) => Shapes.Cached("LampShell" + inside, () =>
        {
            float R = WorldTuning.LampRadius;
            var outer = Shapes.Side(new Vector3(R - .006f, 0), new Vector3(R + .004f, 0, .004f), new Vector3(R + .004f, .012f, .004f), new Vector3(R * .80f, .055f, .05f), new Vector3(.075f, .135f, .05f), new Vector3(.045f, .150f, .01f), new Vector3(.045f, H, .012f), new Vector3(.012f, H + .012f));
            if (!inside) return Shapes.Loft(Shapes.Circle(64), outer, false, true);
            var inner = Shapes.Side(new Vector3(.010f, .150f), new Vector3(.060f, .128f, .03f), new Vector3(R * .78f, .046f, .05f), new Vector3(R - .006f, 0));
            return Shapes.Loft(Shapes.Circle(64), inner, false, false);   // 从上往下画，面就朝里
        });

        /// <summary>只有外形，吧台上方的小灯也用它。</summary>
        public static Transform Shade(string name, Transform parent, Vector3 rim, float scale, float glow)
        {
            var t = Prim.Node(name, parent, rim); var k = Prim.Node("Body", t); k.localScale = Vector3.one * scale;
            Shapes.Put("Shade", k, Shell(false), PawsMat.Lit(WorldTuning.Ink, .42f), shadow: false);
            Shapes.Put("Lining", k, Shell(true), PawsMat.Glow(PawsMat.Hex("#C9822B"), glow * .55f), shadow: false);
            Shapes.Put("Bulb", k, Shapes.Turned("Bulb", 24, true, true, new Vector3(.004f, -.012f), new Vector3(.034f, -.012f, .03f), new Vector3(.036f, .045f, .03f), new Vector3(.016f, .085f, .01f), new Vector3(.016f, .125f)), PawsMat.Glow(PawsMat.Hex("#FFE2A6"), glow * 1.5f), shadow: false);
            float cord = WorldTuning.Ceiling - rim.y - (H + .01f) * scale;
            Shapes.Put("Cord", t, Shapes.Turned("Cord" + cord.ToString("F3"), 10, false, false, new Vector3(.005f, 0), new Vector3(.005f, cord)), PawsMat.Lit(WorldTuning.Ink, .2f), new Vector3(0, (H + .01f) * scale, 0), shadow: false);
            Shapes.Put("Canopy", t, Shapes.Turned("Canopy", 32, true, false, new Vector3(.03f, 0), new Vector3(.055f, .004f, .01f), new Vector3(.062f, .03f)), PawsMat.Lit(WorldTuning.Ink, .3f), new Vector3(0, WorldTuning.Ceiling - rim.y - .03f, 0), shadow: false);
            return t;
        }

        public static void Build(Transform parent)
        {
            var root = Shade("Lamp", parent, new Vector3(0, WorldTuning.LampRim, 0), 1f, 1.35f);
            var key = Spot("Key", root, new Vector3(0, .05f, 0), Vector3.down, WorldTuning.LampInner, WorldTuning.LampOuter, WorldTuning.LampRange, WorldTuning.LampPower, WorldTuning.LampColor);
            key.shadows = LightShadows.Soft; key.shadowStrength = .82f; key.shadowNearPlane = .1f;
            // 从桌面往上的反光，照不到桌面自己，所以桌面不会发白
            Spot("Bounce", root, new Vector3(0, SeatMetrics.TableTop - .02f - WorldTuning.LampRim, 0), Vector3.up, 150, 178, 2.6f, WorldTuning.BouncePower, WorldTuning.BounceColor);
        }

        public static Light Spot(string name, Transform parent, Vector3 pos, Vector3 dir, float inner, float outer, float range, float power, Color c)
        {
            var l = Prim.Node(name, parent, pos, Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > .9f ? Vector3.forward : Vector3.up)).gameObject.AddComponent<Light>();
            l.type = LightType.Spot; l.spotAngle = outer; l.innerSpotAngle = inner; l.range = range; l.intensity = power; l.color = c; l.shadows = LightShadows.None; return l;
        }
        public static Light Point(string name, Transform parent, Vector3 pos, float range, float power, Color c)
        {
            var l = Prim.Node(name, parent, pos).gameObject.AddComponent<Light>(); l.type = LightType.Point; l.range = range; l.intensity = power; l.color = c; l.shadows = LightShadows.None; return l;
        }
    }
}
