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

        /// <summary>贴在脸皮上的淤青。青在哪里、多浓，由 BruiseLife 每帧告诉它。</summary>
        public static Material Bruise() { if (cache.TryGetValue("Bruise", out var m) && m != null) return m; return cache["Bruise"] = new Material(Base("BaseBruise")) { name = "Bruise", hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; }

        /// <summary>眼珠。iris、pupil 是角度，lid 是上眼皮边缘的角度，wide 是瞳孔的横向比例。</summary>
        public static Material Eye(Color white, Color iris, float irisSize, float pupil, float wide, float lid)
        {
            string k = "E" + ColorUtility.ToHtmlStringRGBA(white) + ColorUtility.ToHtmlStringRGBA(iris) + irisSize.ToString("F0") + "_" + pupil.ToString("F0") + "_" + wide.ToString("F2") + "_" + lid.ToString("F0");
            if (cache.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(Base("BaseEye")) { name = k, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; m.SetColor("_BaseColor", white); m.SetColor("_Iris", iris); m.SetFloat("_IrisSize", irisSize * Mathf.Deg2Rad); m.SetFloat("_Pupil", pupil * Mathf.Deg2Rad); m.SetFloat("_PupilWide", wide); m.SetFloat("_Lid", Mathf.Sin(lid * Mathf.Deg2Rad)); return cache[k] = m;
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

        /// <summary>自己发光的图，不受灯光影响：背着灯也看得清。</summary>
        public static Material Shining(Texture2D t, float power = .80f)
        {
            string k = "S" + t.GetInstanceID() + power.ToString("F2");
            if (cache.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(Base("BaseGlow")) { name = k, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; m.SetColor("_BaseColor", Color.black); m.SetFloat("_Smoothness", 0); m.SetTexture("_EmissionMap", t); m.SetColor("_EmissionColor", Color.white * power); return cache[k] = m;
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
        /// <summary>左下角那一块在牌面图里的大小（图是 1024×2048）。红标签就在里面，换语言只换这一块。</summary>
        public const int TagWide = 256, TagTall = 512;
        static readonly System.Collections.Generic.Dictionary<string, Texture2D> worded = new System.Collections.Generic.Dictionary<string, Texture2D>();
        public static Texture2D Front(Paws.Core.CardFace face) => Load(face.ArtName);
        /// <summary>身份牌：警长或平民。</summary>
        public static Texture2D Role(bool sheriff) => Load(sheriff ? Paws.Core.CardCatalog.SheriffArtName : Paws.Core.CardCatalog.CitizenArtName);
        public static Texture2D Back() => Resources.Load<Texture2D>("Paws/Cards/" + Paws.Core.CardCatalog.BackArtName);

        /// <summary>原图上印的是中文。英语、德语时复制一份，把左下角那块换成这种语言的；换不了就用原图。</summary>
        static Texture2D Load(string name)
        {
            var plain = Resources.Load<Texture2D>("Paws/Cards/" + name); if (plain == null || !Paws.Core.Lang.Latin) return plain;
            string key = Paws.Core.Lang.Now + "/" + name; if (worded.TryGetValue(key, out var made) && made != null) return made;
            var tag = Resources.Load<Texture2D>("Paws/Cards/" + key); if (tag == null || tag.format != plain.format || tag.width != TagWide || tag.height != TagTall || (SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.Basic) == 0) return plain;
            made = new Texture2D(plain.width, plain.height, plain.graphicsFormat, plain.mipmapCount, UnityEngine.Experimental.Rendering.TextureCreationFlags.MipChain) { name = name, wrapMode = plain.wrapMode, filterMode = plain.filterMode, anisoLevel = plain.anisoLevel, hideFlags = HideFlags.DontSave };
            Graphics.CopyTexture(plain, made); for (int m = 0; TagWide >> m >= 4; m++) Graphics.CopyTexture(tag, 0, m, 0, 0, TagWide >> m, TagTall >> m, made, 0, m, 0, 0);   // 压缩过的图按 4×4 一格存，所以大小得是 4 的倍数
            return worded[key] = made;
        }
    }

    public static class PawsFont
    {
        static Font regular, bold;
        public static Font Regular => regular != null ? regular : regular = Resources.Load<Font>("Paws/NotoSansSC-Regular");
        public static Font Bold => bold != null ? bold : bold = Resources.Load<Font>("Paws/NotoSansSC-Bold");
    }
}
