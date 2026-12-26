using System;
using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>
    /// 一位玩家给自己的动物做的打扮。空字符串就是动物本来的样子，所以旧存档读进来不会变样。
    /// 只管好看：眼高、手长、嘴和后颈的位置都不变，不影响谁更容易藏牌。
    /// </summary>
    [Serializable]
    public sealed class AnimalLook
    {
        /// <summary>眼睛、鼻子、耳朵的大小，1 是原样。范围见 LookCatalog。</summary>
        public float Eyes = 1, Nose = 1, Ears = 1;
        /// <summary>颜色，#RRGGBB：主毛色（蛙是皮肤）、浅色毛、衣服、配饰（帽子和围巾一起变）。</summary>
        public string Fur = "", Light = "", Cloth = "", Trim = "";
        /// <summary>装饰和衣服的编号，见 LookCatalog。</summary>
        public string Hat = "", Earring = "", Glasses = "", Neck = "", Outfit = "";

        /// <summary>身上穿的是哪件：没挑过就是这只动物平常穿的。</summary>
        public string OutfitFor(AnimalRecord a) => Outfit != "" ? Outfit : a.Outfit;
        /// <summary>脖子上戴的是哪样：没挑过就跟着衣服配，西服配领带，平常衣服配围巾。</summary>
        public string NeckFor(AnimalRecord a) => Neck != "" ? Neck : LookCatalog.NeckWith(OutfitFor(a));
        /// <summary>没挑颜色时衣服是什么颜色：礼服是黑的，风衣是卡其的，其他跟着动物。</summary>
        public string OwnCloth(AnimalRecord a) { string tone = LookCatalog.ToneOf(OutfitFor(a)); return tone != "" ? tone : a.Cloth; }

        public AnimalLook Clone() => (AnimalLook)MemberwiseClone();
        /// <summary>两份打扮一样不一样，也用来判断要不要重新搭模型。</summary>
        public string Key => ShapeKey + "|" + Fur + "|" + Light + "|" + Cloth + "|" + Trim + "|" + Hat + "|" + Earring + "|" + Glasses + "|" + Neck + "|" + Outfit;
        /// <summary>只有五官大小会改变头的形状。按 5% 一档，免得拖一下滑条做出几百个头。</summary>
        public string ShapeKey => Step(Eyes) + "_" + Step(Nose) + "_" + Step(Ears);
        public bool PlainShape => Step(Eyes) == 100 && Step(Nose) == 100 && Step(Ears) == 100;
        public bool Plain => Key == new AnimalLook().Key;
        static int Step(float v) => (int)Math.Round(v * 20) * 5;

        /// <summary>存档被改坏、或者别人发来的打扮不认识时，拉回认识的范围。null 当作没打扮。</summary>
        public static AnimalLook Clean(AnimalLook l)
        {
            l = l == null ? new AnimalLook() : l.Clone(); float F(float v, LookRange r) => float.IsNaN(v) ? 1 : Math.Max(r.Min, Math.Min(r.Max, Step(v) / 100f));
            l.Eyes = F(l.Eyes, LookCatalog.Eyes); l.Nose = F(l.Nose, LookCatalog.Nose); l.Ears = F(l.Ears, LookCatalog.Ears);
            string C(string hex) { if (string.IsNullOrEmpty(hex) || hex.Length != 7 || hex[0] != '#') return ""; for (int i = 1; i < 7; i++) if (!Uri.IsHexDigit(hex[i])) return ""; return hex.ToUpperInvariant(); }
            l.Fur = C(l.Fur); l.Light = C(l.Light); l.Cloth = C(l.Cloth); l.Trim = C(l.Trim);
            string I(string id, IReadOnlyList<LookItem> from) { foreach (var x in from) if (x.Id == id) return id; return ""; }
            l.Hat = I(l.Hat, LookCatalog.Hats); l.Earring = I(l.Earring, LookCatalog.Earrings); l.Glasses = I(l.Glasses, LookCatalog.Glasses); l.Neck = I(l.Neck, LookCatalog.Necks); l.Outfit = I(l.Outfit, LookCatalog.Outfits); return l;
        }

        /// <summary>把打扮里的颜色套到动物资料上，得到一份新的资料。3D 模型和 2D 头像都用它，颜色才对得上。</summary>
        public AnimalRecord Dress(AnimalRecord a)
        {
            var r = a.Clone(); if (Light != "") r.FurLight = Light; r.Cloth = Cloth != "" ? Cloth : OwnCloth(a); if (Trim != "") r.Scarf = Trim;
            if (Fur != "") { r.Fur = Fur; r.Paw = PawFor(a, Fur); } return r;
        }
        /// <summary>换了毛色以后手的颜色：本来和身体一个色系的跟着变，本来就是深色“手套”的（狐狸、浣熊）留着。</summary>
        static string PawFor(AnimalRecord a, string fur)
        {
            int[] f = Rgb(a.Fur), p = Rgb(a.Paw), n = Rgb(fur); int far = 0; for (int i = 0; i < 3; i++) far += Math.Abs(f[i] - p[i]); if (far > 170) return a.Paw;
            float k = (p[0] * 3 + p[1] * 6 + p[2] + 1f) / (f[0] * 3 + f[1] * 6 + f[2] + 1f); string s = "#"; foreach (int c in n) s += Math.Min(255, (int)(c * k)).ToString("X2"); return s;
        }
        static int[] Rgb(string hex) => new[] { Convert.ToInt32(hex.Substring(1, 2), 16), Convert.ToInt32(hex.Substring(3, 2), 16), Convert.ToInt32(hex.Substring(5, 2), 16) };
    }

    public sealed class LookItem { readonly string zh; public readonly string Id; public string Name => Lang.T(zh); public LookItem(string id, string name) { Id = id; zh = name; } }
    public sealed class LookRange { public readonly float Min, Max; public LookRange(float min, float max) { Min = min; Max = max; } }

    /// <summary>打扮能选的东西。加新的：这里加一行，再到 Characters/Wardrobe.cs 里把它做出来。编号存在玩家的存档里，定了就别改。</summary>
    public static class LookCatalog
    {
        static LookItem I(string id, string name) => new LookItem(id, name);
        public static readonly LookRange Eyes = new LookRange(.80f, 1.25f), Nose = new LookRange(.70f, 1.40f), Ears = new LookRange(.70f, 1.30f);
        public static readonly IReadOnlyList<LookItem> Hats = new[] { I("", "不戴"), I("beret", "贝雷帽"), I("fedora", "礼帽"), I("chef", "厨师帽"), I("beanie", "毛线帽"), I("straw", "草帽"), I("crown", "小皇冠"), I("bow", "蝴蝶结"), I("flower", "小花"), I("tophat", "高礼帽") };
        public static readonly IReadOnlyList<LookItem> Earrings = new[] { I("", "不戴"), I("hoop", "金耳环"), I("pearl", "珍珠"), I("star", "星星"), I("bell", "铃铛") };
        public static readonly IReadOnlyList<LookItem> Glasses = new[] { I("", "不戴"), I("round", "圆眼镜"), I("shades", "墨镜"), I("monocle", "单片镜") };
        /// <summary>空的是“配衣服”：平常衣服配围巾，正装各有各的，见 NeckWith。</summary>
        public static readonly IReadOnlyList<LookItem> Necks = new[] { I("", "配衣服"), I("scarf", "围巾"), I("bowtie", "领结"), I("tie", "领带"), I("pearls", "项链"), I("collar", "铃铛圈"), I("bare", "不戴") };
        /// <summary>衣服没有“空”这一项：存档里是空的就穿动物平常那件（AnimalRecord.Outfit）。</summary>
        public static readonly IReadOnlyList<LookItem> Outfits = new[] { I("overalls", "背带裤"), I("tee", "T 恤"), I("stripe", "条纹 T 恤"), I("aloha", "花衬衫"), I("overtee", "T 恤背带裤"), I("vest", "马甲"), I("apron", "围裙"), I("sweater", "毛衣"), I("bare", "不穿"), I("suit", "西服"), I("tux", "礼服"), I("gown", "晚礼裙"), I("tang", "唐装"), I("trench", "风衣"), I("pilot", "飞行夹克") };
        /// <summary>正装自己的讲究：脖子配什么、本来是什么颜色（空的就跟着动物）。没写在这里的配围巾。</summary>
        static readonly Dictionary<string, (string Neck, string Tone)> manners = new Dictionary<string, (string, string)>
        {
            ["suit"] = ("tie", ""), ["tux"] = ("bowtie", "#2B2430"), ["gown"] = ("pearls", ""), ["tang"] = ("bare", ""), ["trench"] = ("tie", "#A98755"), ["pilot"] = ("bare", "#6B4229"), ["dealer"] = ("bowtie", ""),
        };
        public static string NeckWith(string outfit) => manners.TryGetValue(outfit, out var m) ? m.Neck : "scarf";
        public static string ToneOf(string outfit) => manners.TryGetValue(outfit, out var m) ? m.Tone : "";
        /// <summary>色板。每一行第一格是“本色”，界面自己加。</summary>
        public static readonly IReadOnlyList<LookItem> FurColors = new[]
        {
            I("#F4EEE2", "雪白"), I("#E9D3A6", "奶油"), I("#D9A05B", "沙黄"), I("#F2A23A", "蜜橘"), I("#DD6B2F", "狐红"), I("#A2502F", "栗红"), I("#7A5238", "可可"), I("#4A342A", "深棕"),
            I("#9AA0AA", "银灰"), I("#5D6675", "石板灰"), I("#35313D", "炭黑"), I("#F0A8B4", "桃粉"), I("#B79AD6", "薰衣草"), I("#7FB2D9", "天蓝"), I("#7FC4A4", "薄荷"),
        };
        public static readonly IReadOnlyList<LookItem> ClothColors = new[]
        {
            I("#38746A", "松绿"), I("#5C7A3E", "橄榄"), I("#2F4C7A", "海军蓝"), I("#4C6E8F", "牛仔蓝"), I("#7FB2D9", "天蓝"), I("#6C4A8C", "葡萄紫"), I("#A23B4E", "酒红"), I("#D9483A", "番茄红"),
            I("#E88F3A", "南瓜"), I("#E5BE46", "芥末黄"), I("#EFE2C0", "米白"), I("#8A5A2E", "皮革棕"), I("#43333A", "深咖"), I("#2B2430", "墨黑"), I("#E39AB0", "樱花粉"),
        };
    }
}
