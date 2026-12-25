using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Flow
{
    /// <summary>
    /// 用色块拼的动物头像，候场小卡片和选动物的格子用它认脸，长相跟着动物组的 3D 头走。头形、耳朵、口鼻认 AnimalCatalog 里的零件名；
    /// 眼圈、门牙、角这类记号直接看“特征”那句话里写了什么。不认识的零件按圆的画。
    /// </summary>
    public static class AnimalPortrait
    {
        public static RectTransform Draw(Transform parent, AnimalRecord a, float x, float y, float size, bool muted = false, AnimalLook look = null)
        {
            look = look ?? new AnimalLook(); a = look.Dress(a);
            var o = Ui.Box(parent, "Portrait_" + a.Id, x, y, size, size); float u = size / 100f, ln = Mathf.Max(2f, 2.4f * u);
            Color C(string hex) { var c = PawsMat.Hex(hex); return muted ? FlowStyle.Mix(new Color(c.grayscale, c.grayscale, c.grayscale), FlowStyle.Night, .45f) : c; }
            Color fur = C(a.Fur), light = C(a.FurLight), dark = C(a.Accent), cloth = C(a.Cloth), scarf = C(a.Scarf), bone = C("#F1E3C2"), pink = C("#E39A97"), ink = FlowStyle.Ink;
            bool Mark(string word) => a.Marks != null && a.Marks.Contains(word);
            Shape Ov(Transform p, float px, float py, float w, float h, Color c, float l) => Ui.Oval(p, px * u, py * u, w * u, h * u, c, l);
            Shape Po(Transform p, float px, float py, float w, float h, Color c, float l, params float[] xy) => Ui.Poly(p, px * u, py * u, w * u, h * u, c, l, xy);
            Shape Re(Transform p, float px, float py, float w, float h, Color c, float l, float cut) => Ui.Rect(p, px * u, py * u, w * u, h * u, c, l, cut * u);

            // 身子
            string wear = look.OutfitFor(a), neck = look.NeckFor(a); bool formal = wear is "suit" or "tux" or "tang" or "trench" or "pilot", sleeves = formal || wear is "tee" or "stripe" or "aloha" or "overtee" or "apron" or "sweater"; Color plain = FlowStyle.Mix(C("#F1E8D6"), dark, .10f);
            Po(o, 5, 77, 90, 35, !sleeves ? Mark(/*raw*/"卷毛") ? light : fur : wear is "stripe" or "overtee" or "apron" ? plain : cloth, ln, .24f, 1, .76f, 1, .95f, .66f, 1, 0, 0, 0, .05f, .66f);
            if (!sleeves) Ov(o, 33, 78, 34, 34, light, 0);
            if (wear == "stripe") for (int i = 0; i < 3; i++) Re(o, i == 0 ? 15 : 8, 86 + i * 9, i == 0 ? 70 : 84, 4, cloth, 0, 0);
            if (wear == "aloha") for (int i = 0; i < 6; i++) Ov(o, 13 + i * 13.4f, 90 + i % 2 * 10, 6, 6, plain, 0);
            if (wear == "sweater") Re(o, 9, 97, 82, 5, scarf, 0, 0);
            if (wear == "vest") Po(o, 21, 77.5f, 58, 34.5f, cloth, ln * .8f, .10f, 1, .24f, 1, .5f, .30f, .76f, 1, .90f, 1, 1, 0, 0, 0);
            if (wear is "overalls" or "overtee" or "apron") { Re(o, 27, 78, 7, 20, cloth, ln * .7f, 0); Re(o, 66, 78, 7, 20, cloth, ln * .7f, 0); Re(o, 24, 95, 52, 17, cloth, ln * .8f, 2); }
            if (formal || wear == "gown") Smart();
            if (wear == "bare") Po(o, 22, 78, 40, 34, cloth, 0, 0, 1, .18f, 1, 1, 0, .82f, 0);

            // 头后面：刺冠、卷毛
            if (Mark(/*raw*/"刺"))
            {
                var pts = new float[52]; for (int i = 0; i < 26; i++) { float t = i / 26f * Mathf.PI * 2, r = i % 2 == 0 ? .5f : .36f; pts[i * 2] = .5f + Mathf.Sin(t) * r; pts[i * 2 + 1] = .5f + Mathf.Cos(t) * r; }
                Ui.Poly(o, 1 * u, 0, 98 * u, 88 * u, dark, ln, pts);
            }
            // 耳朵和角，左右对称
            Color ear = Mark(/*raw*/"黑耳") ? dark : fur; float inset = a.Head == "slim" ? 6 : 0;
            for (int s = 0; s < 2; s++)
            {
                var side = Ui.Box(o, "Ear", inset * u * (s == 0 ? 1 : -1), 0, size, size); if (s == 1) side.localScale = new Vector3(-1, 1, 1);
                if (Mark(/*raw*/"角")) Po(side, 26, -4, 15, 28, bone, ln, .45f, 0, 1, .1f, .55f, .62f, .1f, 1, 0, .5f);
                switch (a.Ears)
                {
                    case "none": break;
                    case "small": Ov(side, 15, 13, 21, 21, ear, ln); Ov(side, 20, 18, 11, 11, dark, 0); break;
                    case "cat": Po(side, 13, 5, 31, 34, ear, ln, .14f, 1, 1, .4f, .06f, 0); Po(side, 18, 13, 18, 20, light, 0, .14f, 1, 1, .4f, .06f, 0); break;
                    case "pointed": Po(side, 13, -3, 29, 46, ear, ln, .12f, 1, 1, .3f, .1f, 0); Po(side, 18, 8, 16, 28, dark, 0, .12f, 1, 1, .3f, .1f, 0); break;
                    case "tufted": Po(side, 13, 3, 30, 38, ear, ln, .12f, 1, 1, .32f, .1f, 0); Po(side, 12, -9, 9, 20, dark, 0, .2f, 1, 1, 0, .1f, 0); break;
                    // 兔子两只长耳朵竖着，左边那只折下来一半
                    case "lop": case "folded" when a.Id == "rabbit":
                        if (s == 1) { Ov(side, 22, -11, 18, 46, ear, ln); Ov(side, 27, -5, 8, 34, pink, 0); }
                        else { Ov(side, 23, -5, 17, 40, ear, ln); Ov(side, 29, 3, 7, 26, pink, 0); Po(side, 7, -7, 30, 31, ear, ln, 1, .72f, .82f, 1, .45f, .94f, .12f, .5f, 0, .06f, .22f, 0, .5f, .38f); }
                        break;
                    case "folded": Po(side, 8, 10, 28, 28, ear, ln, .55f, 1, 1, .55f, .5f, .35f, .05f, 0, .05f, .7f); break;
                    case "side": Ov(side, -5, 30, 28, 15, ear, ln); break;
                    // 扁头的圆耳又小又靠下，贴在脸两侧，水獭就是这样；圆头的圆耳大，长在头顶
                    case "round" when a.Head == "wide": Ov(side, 3, 29, 19, 19, ear, ln); Ov(side, 8, 34, 9, 9, dark, 0); break;
                    default: Ov(side, 11, 10, 29, 29, ear, ln); Ov(side, 18, 17, 15, 15, Mark(/*raw*/"黑耳") ? dark : light, 0); break;
                }
            }
            // 头
            switch (a.Head)
            {
                case "wedge": Po(o, 13, 17, 74, 67, fur, ln, .22f, 1, .78f, 1, 1, .6f, .84f, .24f, .62f, 0, .38f, 0, .16f, .24f, 0, .6f); break;
                case "block": Re(o, 16, 16, 68, 67, fur, ln, 15); break;
                case "wide": Ov(o, 7, 23, 86, 58, fur, ln); Ov(o, 17, 49, 66, 30, light, 0); break;
                case "broad": Ov(o, 10, 15, 80, 69, fur, ln); break;
                case "slim": Ov(o, 22, 12, 56, 72, fur, ln); break;
                case "flat": Ov(o, 8, 28, 84, 54, fur, ln); break;
                default: Ov(o, 14, 16, 72, 68, fur, ln); break;
            }
            if (Mark(/*raw*/"卷毛")) for (int i = 0; i < 7; i++) { float t = (i - 3) / 3f; Ov(o, 50 + t * 24 - 10, 10 + Mathf.Abs(t) * 9 - (i % 2) * 5, 20, 18, light, ln); }
            if (Mark(/*raw*/"白纹")) Po(o, 42, 17, 16, 42, light, 0, .15f, 1, .85f, 1, 1, 0, 0, 0);
            if (Mark(/*raw*/"圈")) { Po(o, 20, 34, 27, 23, dark, 0, .55f, 1, 1, .7f, .92f, .2f, .5f, 0, 0, .1f, .1f, .65f); Po(o, 53, 34, 27, 23, dark, 0, .45f, 1, 0, .7f, .08f, .2f, .5f, 0, 1, .1f, .9f, .65f); }
            if (a.Id == "goat") Ov(o, 44, 15, 12, 30, light, 0);
            if (a.Id == "ferret") Po(o, 23, 35, 54, 18, dark, 0, .08f, .95f, .4f, .8f, .6f, .8f, .92f, .95f, 1, .4f, .85f, 0, .6f, .3f, .4f, .3f, .15f, 0, 0, .4f);
            if (Mark(/*raw*/"垂眼")) { Ov(o, 22, 34, 56, 26, light, 0); Ov(o, 22, 40, 21, 13, dark, 0); Ov(o, 57, 40, 21, 13, dark, 0); }

            // 口鼻
            var k = Ui.Box(o, "Lines", 0, 0, size, size).gameObject.AddComponent<Strokes>(); k.raycastTarget = false; Vector2 V(float px, float py) => new Vector2((px - 50) * u, (50 - py) * u);
            bool nose = true; float ny = 52;
            switch (a.Muzzle)
            {
                case "long": Po(o, 27, 47, 46, 38, light, ln * .8f, .5f, 1, .86f, .86f, 1, .5f, .68f, 0, .32f, 0, 0, .5f, .14f, .86f); ny = 54; break;
                case "medium": Ov(o, 32, 49, 36, 33, light, ln * .8f); break;
                case "button": Ov(o, 34, 54, 32, 23, light, ln * .8f); ny = 54; break;
                case "block": Re(o, 27, 48, 46, 34, light, ln * .8f, 8); Ov(o, 38, 53, 5, 7, dark, 0); Ov(o, 57, 53, 5, 7, dark, 0); nose = false; break;
                case "snout": Ov(o, 33, 51, 34, 23, light, ln); Ov(o, 41, 58, 6, 9, dark, 0); Ov(o, 53, 58, 6, 9, dark, 0); nose = false; break;
                case "wide": Ov(o, 16, 54, 68, 26, light, 0); Ov(o, 45, 55, 3, 3, dark, 0); Ov(o, 52, 55, 3, 3, dark, 0); nose = false; break;
                case "short" when a.Head == "wide": Ov(o, 25, 50, 28, 23, light, ln * .8f); Ov(o, 47, 50, 28, 23, light, ln * .8f); Ov(o, 40, 48, 20, 12, dark, 0); nose = false; k.Add(V(50, 58), V(50, 68), 3 * u, ink); break;
                default: Ov(o, 29, 50, 42, 30, light, ln * .8f); break;
            }
            if (a.Id == "rabbit") { Re(o, 45, 74, 5, 8, FlowStyle.Cream, ln * .5f, 1); Re(o, 50, 74, 5, 8, FlowStyle.Cream, ln * .5f, 1); }
            if (a.Id == "cat") for (int i = -1; i <= 1; i++) k.Add(V(50 + i * 9, 19 + Mathf.Abs(i)), V(50 + i * 8, 28 - Mathf.Abs(i)), 4 * u, dark);
            if (Mark(/*raw*/"门牙")) { Re(o, 43, 70, 7, 12, FlowStyle.Cream, ln * .6f, 1); Re(o, 50, 70, 7, 12, FlowStyle.Cream, ln * .6f, 1); }
            if (nose) { Ov(o, 43, ny, 14, 9.5f, a.Id is "cat" or "rabbit" or "ferret" ? C("#D9777A") : dark, 0); k.Add(V(50, ny + 8), V(50, ny + 17), 3 * u, ink); }
            for (int s = -1; s <= 1; s += 2)
            {
                if (a.Muzzle == "wide") { k.Add(V(50, 68), V(50 + s * 20, 67), 3.4f * u, ink); k.Add(V(50 + s * 18, 67.5f), V(50 + s * 31, 60), 3.4f * u, ink); }
                else if (a.Muzzle == "snout") k.Add(V(50, 78), V(50 + s * 10, 76), 3 * u, ink);
                else { float my = nose ? ny + 16 : 71; k.Add(V(50, my), V(50 + s * 7, my + 3), 3 * u, ink); k.Add(V(50 + s * 6, my + 3), V(50 + s * 12, my - 2), 3 * u, ink); }
                if (Mark(/*raw*/"胡须")) for (int j = 0; j < 3; j++) k.Add(V(50 + s * 18, 59 + j * 4), V(50 + s * (Mark(/*raw*/"短胡须") ? 31 : 45), (Mark(/*raw*/"短胡须") ? 57 : 54) + j * (Mark(/*raw*/"短胡须") ? 5 : 8)), 2.2f * u, ink);
                else if (a.Id is "rabbit" or "ferret" || a.Ears == "cat" || a.Ears == "tufted" || a.Ears == "pointed") for (int j = 0; j < 2; j++) k.Add(V(50 + s * 18, 64 + j * 5), V(50 + s * 36, 60 + j * 8), 1.8f * u, ink);
            }

            // 眼睛和眉毛
            bool pop = Mark(/*raw*/"凸眼");
            for (int s = -1; s <= 1; s += 2)
            {
                float ex = 50 + s * (pop ? 21 : a.Head == "slim" ? 13 : 16), ey = pop ? 27 : 44, r = pop ? 9 : 5.5f; if (pop) Ov(o, ex - 14, ey - 14, 28, 27, fur, ln);
                Ov(o, ex - r, ey - r, r * 2, r * 2, FlowStyle.Cream, ln * .7f); Ov(o, ex - r * .44f - s * 1.2f, ey - r * .42f, r * .9f, r * 1.18f, ink, 0);
                if (Mark(/*raw*/"垂眼")) Po(o, ex - 7.5f, ey - 8, 15, 8, dark, 0, 0, 1, 1, 1, s > 0 ? 1 : .95f, s > 0 ? 0 : .25f, s > 0 ? .05f : 0, s > 0 ? .25f : 0);
                if (pop) continue; Color brow = Mark(/*raw*/"圈") ? light : dark; float by = 34;
                if (Mark(/*raw*/"斜眉")) k.Add(V(50 + s * 8, 38), V(50 + s * 27, 29), 5.5f * u, brow);
                else if (Mark(/*raw*/"断眉") && s < 0) { k.Add(V(41, 34), V(34, 32.5f), 5 * u, brow); k.Add(V(31, 32.5f), V(26, 34), 5 * u, brow); }
                else if (Mark(/*raw*/"卷眉")) { Ov(o, ex - 5, by - 6, 10, 8, light, 0); }
                else if (!Mark(/*raw*/"垂眼")) k.Add(V(50 + s * 10, s < 0 ? by - .5f : by - 3), V(50 + s * 23, s < 0 ? by : by - 1), 4 * u, brow);
            }
            k.transform.SetAsLastSibling();
            if (neck == "scarf") Po(o, 21, 80, 58, 14, scarf, ln, .04f, .8f, .5f, 1, .96f, .8f, 1, .2f, .5f, 0, 0, .2f);
            if (a.Id == "goat") Po(o, 43, 79, 14, 15, light, ln * .8f, 0, 1, 1, 1, .8f, .45f, .5f, 0, .2f, .45f); Wear(); return o;

            // 正装：翻领、盘扣、毛领、抹胸
            void Smart()
            {
                Color white = C("#F7F1E4"), gold = C("#EDB43A"), flap = cloth.grayscale < .26f ? FlowStyle.Mix(cloth, white, .22f) : FlowStyle.Mix(cloth, ink, .34f);
                if (wear == "gown") { Re(o, 32, 78, 3.4f, 20, cloth, ln * .5f, 0); Re(o, 64.6f, 78, 3.4f, 20, cloth, ln * .5f, 0); Po(o, 21, 91, 58, 21, cloth, ln * .8f, 0, .62f, .14f, .92f, .30f, 1, .5f, .66f, .70f, 1, .86f, .92f, 1, .62f, .96f, 0, .04f, 0); for (int i = 0; i < 5; i++) Ov(o, 29 + i * 9.6f, 101 + i % 2 * 5, 2.6f, 2.6f, i % 2 == 0 ? white : gold, 0); return; }
                if (wear == "tang") { Re(o, 48.8f, 80, 2.4f, 32, scarf, 0, 0); for (int i = 0; i < 2; i++) { Re(o, 40, 96 + i * 8, 20, 2.6f, scarf, 0, 0); Ov(o, 47.6f, 94.8f + i * 8, 4.8f, 4.8f, gold, ln * .5f); } Re(o, 31, 79, 38, 9, cloth, ln * .8f, 2); Re(o, 32, 79, 36, 2.6f, scarf, 0, 0); return; }
                bool wide = wear is "trench" or "pilot"; Po(o, 34, 78, 32, wide ? 24 : 34, white, 0, 0, 1, 1, 1, .5f, wear == "tux" ? -.12f : 0);
                if (wear == "pilot") { Re(o, 48.6f, 100, 2.8f, 12, gold, ln * .4f, 0); Po(o, 22, 78, 24, 21, white, ln * .8f, 0, 1, .62f, 1, 1, .30f, .62f, 0, .18f, .30f); Po(o, 54, 78, 24, 21, white, ln * .8f, 1, 1, .38f, 1, 0, .30f, .38f, 0, .82f, .30f); return; }
                for (int s = 0; s < 2; s++)
                {
                    float[] l = wear == "tux" ? new[] { .12f, 1, .42f, 1, 1, 0, .84f, .02f, .20f, .52f } : new[] { .16f, 1, .42f, 1, 1, 0, .80f, .04f, .0f, .46f, .22f, .56f, .06f, .68f }; if (s == 1) for (int i = 0; i < l.Length; i += 2) l[i] = 1 - l[i];
                    Po(o, s == 0 ? 25 : 50, 78, 25, wide ? 25 : 34, flap, ln * .7f, l);
                }
                if (wear == "trench") for (int i = 0; i < 2; i++) Ov(o, 38 + i * 20, 104, 4, 4, ink, 0); else for (int i = 0; i < 3; i++) Po(o, 69 + i * 3, 94 - i % 2 * 1.5f, 4.4f, 6, white, 0, 0, 0, .5f, 1, 1, 0);
            }
            // 自定义角色戴的东西，和 3D 那边同一份编号
            void Wear()
            {
                Color gold = C("#EDB43A"), pale = C("#F7F1E4"), straw = C("#E4BF72"), lens = C("#14121A"), band = FlowStyle.Mix(scarf, scarf.grayscale > .55f ? ink : pale, .62f); float t = a.Head == "slim" ? 12 : a.Head == "flat" ? 27 : a.Head == "wide" ? 23 : 16; if (Mark(/*raw*/"卷毛")) t = 8;
                if (neck == "bowtie") { Po(o, 33, 80, 17, 15, scarf, ln, 0, .05f, 1, .4f, 1, .6f, 0, .95f); Po(o, 50, 80, 17, 15, scarf, ln, 1, .05f, 0, .4f, 0, .6f, 1, .95f); Ov(o, 45.5f, 83, 9, 9, band, ln * .8f); }
                else if (neck == "tie") { Po(o, 44, 82, 12, 26, scarf, ln, .3f, 0, .7f, 0, 1, .75f, .5f, 1, 0, .75f); Re(o, 44.5f, 79, 11, 7, scarf, ln, 2); }
                else if (neck == "collar") { Re(o, 27, 80, 46, 7, scarf, ln * .8f, 2); Ov(o, 45, 83, 10, 10, gold, ln * .8f); }
                else if (neck == "pearls") for (int i = 0; i < 9; i++) { float q = (i - 4) / 4f; Ov(o, 50 + q * 19 - 2.6f, 89 - q * q * 8, 5.2f, 5.2f, pale, ln * .5f); }
                bool pop2 = Mark(/*raw*/"凸眼"); float dx = pop2 ? 21 : a.Head == "slim" ? 13 : 16, y = pop2 ? 27 : 44;
                for (int s = -1; s <= 1; s += 2)
                {
                    if (look.Glasses == "round") Ov(o, 50 + s * dx - 11, y - 11, 22, 22, FlowStyle.None, ln * 1.1f).Line = ink; else if (look.Glasses == "shades") Re(o, 50 + s * dx - 12, y - 9, 24, 18, lens, ln, 5); else if (look.Glasses == "monocle" && s > 0) Ov(o, 50 + dx - 11, y - 11, 22, 22, FlowStyle.None, ln * 1.1f).Line = gold;
                    if (look.Earring == "") continue; bool high = a.Ears != "none" && a.Ears != "side" && a.Ears != "folded" && a.Head != "wide"; float ex2 = 50 + s * (a.Head == "slim" && a.Ears != "side" ? 31 : high ? 38 : 42), ey2 = high ? 34 : 56;
                    if (look.Earring == "hoop") Ov(o, ex2 - 5, ey2 - 5, 10, 10, FlowStyle.None, ln * 1.2f).Line = gold; else if (look.Earring == "pearl") Ov(o, ex2 - 4, ey2 - 4, 8, 8, pale, ln * .7f); else if (look.Earring == "bell") Ov(o, ex2 - 4.5f, ey2 - 4.5f, 9, 9, gold, ln * .7f); else Po(o, ex2 - 6, ey2 - 6, 12, 12, gold, ln * .6f, .5f, 1, .64f, .66f, 1, .62f, .74f, .4f, .82f, 0, .5f, .22f, .18f, 0, .26f, .4f, 0, .62f, .36f, .66f);
                }
                if (look.Glasses == "round" || look.Glasses == "shades") Re(o, 50 - dx + 11, y - 2, dx * 2 - 22, 3.4f, ink, 0, 0);
                switch (look.Hat)
                {
                    case "beret": Ov(o, 26, t - 10, 46, 17, scarf, ln); Re(o, 46, t - 14, 4, 6, scarf, ln * .7f, 1); break;
                    case "fedora": Po(o, 33, t - 17, 34, 20, scarf, ln, .06f, 0, .10f, .8f, .28f, 1, .5f, .8f, .72f, 1, .9f, .8f, .94f, 0); Re(o, 33.5f, t - 3, 33, 5, band, 0, 0); Ov(o, 20, t, 60, 8, scarf, ln); break;
                    case "tophat": Po(o, 34, t - 28, 32, 32, scarf, ln, .08f, 0, 0, 1, 1, 1, .92f, 0); Re(o, 36, t - 4, 28, 6, band, 0, 0); Po(o, 21, t - 1, 58, 9, scarf, ln, .06f, .9f, 0, .55f, .22f, 0, .78f, 0, 1, .55f, .94f, .9f, .74f, .45f, .26f, .45f); break;
                    case "chef": Re(o, 36, t - 10, 28, 15, pale, ln, 2); Ov(o, 28, t - 24, 22, 20, pale, ln); Ov(o, 50, t - 24, 22, 20, pale, ln); Ov(o, 38, t - 28, 24, 24, pale, ln); Re(o, 38.5f, t - 10, 23, 8, pale, 0, 2); break;
                    case "beanie": Ov(o, 43, t - 23, 14, 13, pale, ln); Po(o, 27, t - 13, 46, 18, scarf, ln, 0, 0, .06f, .6f, .3f, 1, .7f, 1, .94f, .6f, 1, 0); Re(o, 25, t, 50, 8, band, ln, 3); break;
                    case "straw": Ov(o, 35, t - 13, 30, 22, straw, ln); Re(o, 35, t - 3, 30, 5, scarf, 0, 0); Ov(o, 14, t, 72, 9, straw, ln); break;
                    case "crown": Po(o, 33, t - 15, 34, 20, gold, ln, .08f, 0, 0, 1, .27f, .45f, .5f, 1, .73f, .45f, 1, 1, .92f, 0); Ov(o, 47, t - 4, 6, 6, scarf, ln * .5f); break;
                    case "bow": Po(o, 60, t - 9, 13, 14, scarf, ln, 0, .1f, 1, .45f, 1, .6f, 0, 1); Po(o, 73, t - 9, 13, 14, scarf, ln, 1, .1f, 0, .45f, 0, .6f, 1, 1); Ov(o, 69, t - 6, 8, 8, band, ln * .7f); break;
                    case "flower": for (int i = 0; i < 6; i++) { float q = i * Mathf.PI / 3; Ov(o, 22 + Mathf.Cos(q) * 6 - 4.5f, t + 6 + Mathf.Sin(q) * 6 - 4.5f, 9, 9, scarf, ln * .6f); } Ov(o, 18, t + 2, 8, 8, gold, ln * .6f); break;
                }
            }
        }
    }
}
