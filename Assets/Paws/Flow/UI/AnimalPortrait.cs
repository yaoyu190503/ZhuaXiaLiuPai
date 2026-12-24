using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Flow
{
    /// <summary>用色块拼的动物头像，形状和颜色读 AnimalCatalog。不认识的耳形、嘴形按圆的画。</summary>
    public static class AnimalPortrait
    {
        public static RectTransform Draw(Transform parent, AnimalRecord a, float x, float y, float size, bool muted = false)
        {
            var o = Ui.Box(parent, "Portrait_" + a.Id, x, y, size, size); float u = size / 100f, ln = Mathf.Max(2f, 2.4f * u);
            Color C(string hex) { var c = PawsMat.Hex(hex); return muted ? FlowStyle.Mix(new Color(c.grayscale, c.grayscale, c.grayscale), FlowStyle.Night, .45f) : c; }
            Color fur = C(a.Fur), light = C(a.FurLight), dark = C(a.Accent), cloth = C(a.Cloth), scarf = C(a.Scarf);
            string ears = (a.Ears ?? "").ToLowerInvariant(), muz = (a.Muzzle ?? "").ToLowerInvariant(), head = (a.Head ?? "").ToLowerInvariant();
            bool Has(string s, params string[] keys) { foreach (var k in keys) if (s.Contains(k)) return true; return false; }
            Shape Ov(Transform p, float px, float py, float w, float h, Color c, float l) => Ui.Oval(p, px * u, py * u, w * u, h * u, c, l);
            Shape Po(Transform p, float px, float py, float w, float h, Color c, float l, params float[] xy) => Ui.Poly(p, px * u, py * u, w * u, h * u, c, l, xy);

            Po(o, 5, 77, 90, 35, cloth, ln, .24f, 1, .76f, 1, .95f, .66f, 1, 0, 0, 0, .05f, .66f);
            for (int s = 0; s < 2; s++)
            {
                var side = Ui.Box(o, "Ear", 0, 0, size, size); if (s == 1) side.localScale = new Vector3(-1, 1, 1);
                if (Has(ears, "none", "hidden")) { }
                else if (Has(ears, "horn")) { Po(side, 20, 4, 18, 30, light, ln, .1f, 1, .9f, .1f, .4f, 0); Ov(side, 6, 32, 24, 13, fur, ln); }
                else if (Has(ears, "point", "tri", "cat", "tuft", "sharp")) { Po(side, 14, 4, 32, 40, fur, ln, .12f, 1, 1, .32f, .1f, 0); Po(side, 20, 14, 17, 24, dark, 0, .1f, 1, 1, .32f, .1f, 0); if (Has(ears, "tuft")) Po(side, 14, -5, 9, 17, dark, 0, .3f, 1, 1, 0, .1f, 0); }
                else if (Has(ears, "long", "rabbit", "fold", "lop", "drop", "flop")) { bool up = Has(ears, "up", "rabbit") && !Has(ears, "fold", "lop", "drop"); Ov(side, up ? 24 : 6, up ? -10 : 26, 18, 46, fur, ln); }
                else if (Has(ears, "eye", "frog")) { Ov(side, 16, 8, 26, 26, fur, ln); }
                else { Ov(side, 13, 12, 27, 27, fur, ln); Ov(side, 19, 18, 15, 15, light, 0); }
            }
            if (Has(head, "wedge", "narrow", "tri")) Po(o, 15, 18, 70, 66, fur, ln, .22f, 1, .78f, 1, 1, .62f, .86f, .26f, .62f, 0, .38f, 0, .14f, .26f, 0, .62f);
            else if (Has(head, "square", "flat", "block", "wide")) Ui.Rect(o, 14 * u, 20 * u, 72 * u, 62 * u, fur, ln, 16 * u);
            else Ov(o, 14, 17, 72, 66, fur, ln);
            if (Has(muz, "long", "wedge", "narrow", "snout")) Po(o, 27, 46, 46, 38, light, ln * .8f, .5f, 1, .86f, .86f, 1, .5f, .68f, 0, .32f, 0, 0, .5f, .14f, .86f);
            else if (Has(muz, "square", "wide", "flat", "big")) Ui.Rect(o, 27 * u, 50 * u, 46 * u, 30 * u, light, ln * .8f, 9 * u);
            else Ov(o, 30, 50, 40, 29, light, ln * .8f);
            Ov(o, 43, 52, 14, 9.5f, dark, 0);
            var k = Ui.Box(o, "Lines", 0, 0, size, size).gameObject.AddComponent<Strokes>(); k.raycastTarget = false; Vector2 V(float px, float py) => new Vector2((px - 50) * u, (50 - py) * u);
            k.Add(V(50, 60), V(50, 69), 3 * u, dark); for (int s = -1; s <= 1; s += 2) { k.Add(V(50, 68), V(50 + s * 7, 71), 3 * u, dark); k.Add(V(50 + s * 6, 71), V(50 + s * 12, 66), 3 * u, dark); }
            for (int s = -1; s <= 1; s += 2)
            {
                Ov(o, 50 + s * 16 - 5.5f, 39, 11, 11, FlowStyle.Cream, ln * .7f); Ov(o, 50 + s * 16 - 2.4f + s * -1.2f, 41.5f, 5, 6.5f, FlowStyle.Ink, 0);
                k.Add(V(50 + s * 10, s < 0 ? 33.5f : 31), V(50 + s * 23, s < 0 ? 34 : 33), 4 * u, dark); for (int j = 0; j < 2; j++) k.Add(V(50 + s * 17, 64 + j * 5), V(50 + s * 33, 61 + j * 8), 1.8f * u, dark);
            }
            k.transform.SetAsLastSibling();
            Po(o, 21, 79, 58, 14, scarf, ln, .04f, .8f, .5f, 1, .96f, .8f, 1, .2f, .5f, 0, 0, .2f); return o;
        }
    }
}
