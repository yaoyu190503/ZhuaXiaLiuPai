using UnityEngine;
using UnityEngine.Rendering.Universal;
using Paws.Core;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>桌子上方的黑色吊灯，和整桌的灯光。造型取自牌面“灯下黑”。</summary>
    static class PendantLamp
    {
        const float H = .19f;
        // 灯光按层跳过一些东西（只在 Forward 渲染路径下有效）：灯罩不被自己的灯照亮，桌子中央不吃桌面反光。用的是引擎自带的层号，不用改工程设置
        internal const int CentreLayer = 1; const int LampLayer = 4, NotLamp = ~(1 << LampLayer);
        static Mesh Shell(bool inside) => Shapes.Cached("LampShell" + inside, () =>
        {
            float R = WorldTuning.LampRadius;
            var outer = Shapes.Side(new Vector3(R - .006f, 0), new Vector3(R + .004f, 0, .004f), new Vector3(R + .004f, .012f, .004f), new Vector3(R * .80f, .055f, .05f), new Vector3(.075f, .135f, .05f), new Vector3(.045f, .150f, .01f), new Vector3(.045f, H, .012f), new Vector3(.012f, H + .012f));
            if (!inside) return Shapes.Loft(Shapes.Circle(64), outer, false, true);
            var inner = Shapes.Side(new Vector3(.010f, .150f), new Vector3(.060f, .128f, .03f), new Vector3(R * .78f, .046f, .05f), new Vector3(R - .006f, 0));
            return Shapes.Loft(Shapes.Circle(64), inner, false, false);   // 从上往下画，面就朝里
        });

        /// <summary>只有外形，吧台上方的小灯也用它。</summary>
        public static Transform Shade(string name, Transform parent, Vector3 rim, float scale, float glow, float ceiling = WorldTuning.Ceiling)
        {
            var t = Prim.Node(name, parent, rim); var k = Prim.Node("Body", t); k.localScale = Vector3.one * scale;
            Shapes.Put("Shade", k, Shell(false), PawsMat.Lit(WorldTuning.Ink, .42f), shadow: false);
            Shapes.Put("Lining", k, Shell(true), WorldTuning.Glow("#E8962E", glow * .75f), shadow: false);
            Shapes.Put("Bulb", k, Shapes.Turned("Bulb", 24, true, true, new Vector3(.004f, -.012f), new Vector3(.046f, -.012f, .040f), new Vector3(.046f, .070f, .040f), new Vector3(.014f, .076f)), WorldTuning.Glow("#FFE3AE", glow * 1.2f), shadow: false);
            Shapes.Put("Socket", k, Shapes.Turned("Socket", 24, true, false, new Vector3(.018f, .062f), new Vector3(.024f, .064f, .003f), new Vector3(.024f, .15f)), PawsMat.Lit(WorldTuning.Ink, .3f), shadow: false);
            float cord = ceiling - rim.y - (H + .01f) * scale;
            Shapes.Put("Cord", t, Shapes.Turned("Cord" + cord.ToString("F3"), 10, false, false, new Vector3(.005f, 0), new Vector3(.005f, cord)), PawsMat.Lit(WorldTuning.Ink, .2f), new Vector3(0, (H + .01f) * scale, 0), shadow: false);
            Shapes.Put("Canopy", t, Shapes.Turned("Canopy", 32, true, false, new Vector3(.03f, 0), new Vector3(.055f, .004f, .01f), new Vector3(.062f, .03f)), PawsMat.Lit(WorldTuning.Ink, .3f), new Vector3(0, ceiling - rim.y - .03f, 0), shadow: false);
            return t;
        }

        public static void Build(Transform parent, float ceiling = WorldTuning.Ceiling)
        {
            var root = Shade("Lamp", parent, new Vector3(0, WorldTuning.LampRim, 0), 1f, 1.35f, ceiling);
            var key = Spot("Key", root, new Vector3(0, WorldTuning.LampLift, 0), Vector3.down, WorldTuning.LampInner, WorldTuning.LampOuter, WorldTuning.LampRange, WorldTuning.LampPower, WorldTuning.LampColor);
            key.shadows = LightShadows.Soft; key.shadowStrength = .82f; key.cullingMask = NotLamp; key.shadowNearPlane = .2f; key.shadowBias = WorldTuning.ShadowBias; key.shadowNormalBias = WorldTuning.ShadowNormalBias;
            key.gameObject.AddComponent<UniversalAdditionalLightData>().usePipelineSettings = false;
            // 从桌面往上的反光，照不到桌面自己，所以桌面不会发白
            var bounce = Spot("Bounce", root, new Vector3(0, SeatMetrics.TableTop - .02f - WorldTuning.LampRim, 0), Vector3.up, 150, 178, 2.6f, WorldTuning.BouncePower, WorldTuning.BounceColor); bounce.cullingMask = NotLamp & ~(1 << CentreLayer);   // 离账盘和桌铃太近，会照得发白
            Spot("Up", root, new Vector3(0, .40f, 0), Vector3.up, 60, 172, 4f, WorldTuning.UpPower, WorldTuning.LampColor).cullingMask = NotLamp;
            foreach (var t in root.Find("Body").GetComponentsInChildren<Transform>()) t.gameObject.layer = LampLayer;
        }

        /// <summary>画质“低”时省掉的：影子不再柔化，关掉吧台和天花板两盏小灯。影子不能全关，不然灯光会穿过桌面，把垂到桌下的手照亮。</summary>
        internal sealed class ByQuality : MonoBehaviour
        {
            void OnEnable() { GameSettings.Changed += Apply; Apply(); }
            void OnDisable() => GameSettings.Changed -= Apply;
            void Apply()
            {
                bool low = GameSettings.Current.Quality == 0;
                foreach (var l in GetComponentsInChildren<Light>(true)) if (l.name == "Key") l.shadows = low ? LightShadows.Hard : LightShadows.Soft; else if (l.name == "Up" || l.name == "BarGlow") l.enabled = !low;
            }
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
