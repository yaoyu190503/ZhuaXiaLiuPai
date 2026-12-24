using System.Collections.Generic;
using UnityEngine;

namespace Paws.Shared
{
    /// <summary>
    /// 统一取材质。所有颜色都从 Resources/Paws 里的底材质复制，打包时着色器才不会丢。
    /// 不要在运行时用 Shader.Find。
    /// </summary>
    public static class PawsMat
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static Material Base(string n) { var m = Resources.Load<Material>("Paws/" + n); if (m == null) Debug.LogError("缺少底材质 " + n + "，请运行菜单 爪下留牌/重建全部"); return m; }

        public static Color Hex(string hex) { return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta; }

        public static Material Lit(Color c, float smoothness = 0.15f)
        {
            string k = "L" + ColorUtility.ToHtmlStringRGBA(c) + smoothness.ToString("F2");
            if (cache.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(Base("BaseLit")) { name = k, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smoothness); return cache[k] = m;
        }
        public static Material Lit(string hex, float smoothness = 0.15f) => Lit(Hex(hex), smoothness);

        /// <summary>毛。网格要用 Characters 里的 Coat 做，普通网格套上它不会长毛。</summary>
        public static Material Fur(Color c)
        {
            string k = "F" + ColorUtility.ToHtmlStringRGBA(c);
            if (cache.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(Base("BaseFur")) { name = k, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; m.SetColor("_BaseColor", c); return cache[k] = m;
        }

        public static Material Glow(Color c, float power = 1.5f)
        {
            string k = "G" + ColorUtility.ToHtmlStringRGBA(c) + power.ToString("F2");
            if (cache.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(Base("BaseGlow")) { name = k, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; m.SetColor("_BaseColor", c); m.SetColor("_EmissionColor", c.linear * power); return cache[k] = m;
        }

        /// <summary>半透明，做烟和玻璃。颜色的 A 就是不透明度。</summary>
        public static Material Clear(Color c)
        {
            string k = "C" + ColorUtility.ToHtmlStringRGBA(c);
            if (cache.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(Base("BaseClear")) { name = k, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; m.SetColor("_BaseColor", c); return cache[k] = m;
        }

        public static Material Textured(Texture2D t, float smoothness = 0.1f)
        {
            string k = "T" + t.GetInstanceID();
            if (cache.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(Base("BaseCard")) { name = k, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; m.SetTexture("_BaseMap", t); m.SetFloat("_Smoothness", smoothness); return cache[k] = m;
        }
    }

    /// <summary>牌面贴图。图还没到位时返回 null，由使用者画纯色占位。</summary>
    public static class CardArt
    {
        public static Texture2D Front(Paws.Core.CardFace face) => Resources.Load<Texture2D>("Paws/Cards/" + face.ArtName);
        public static Texture2D Back() => Resources.Load<Texture2D>("Paws/Cards/" + Paws.Core.CardCatalog.BackArtName);
    }

    public static class PawsFont
    {
        static Font regular, bold;
        public static Font Regular => regular != null ? regular : regular = Resources.Load<Font>("Paws/NotoSansSC-Regular");
        public static Font Bold => bold != null ? bold : bold = Resources.Load<Font>("Paws/NotoSansSC-Bold");
    }
}
