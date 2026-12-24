using UnityEngine;
using UnityEngine.UI;

namespace Paws.Shared
{
    /// <summary>
    /// 英语、德语用的文字：放不下就自己缩小或者换行，但不会把一个单词从中间切开。中文照旧用 Unity 自带的 Text。
    /// 同一句话英文、德文往往比中文长一倍，框的大小又都是按中文定的，所以要靠它。
    /// </summary>
    public sealed class LatinText : Text
    {
        /// <summary>One 只写一行；Auto 先试一行，缩得太小就换行；Many 一段话，按框高来定字号。</summary>
        public enum Rows { One, Auto, Many }
        public Rows Mode = Rows.Auto;
        /// <summary>一行时最多缩到几成还算好看，再小就改成换行。最小字号。</summary>
        const float Squeeze = .78f; const int Least = 9;

        /// <summary>真正画出来的字号。</summary>
        public int Drawn { get { Fit(rectTransform.rect.size); return size; } }
        /// <summary>写成了几行放得下。false 表示缩到最小还是放不下。</summary>
        public bool Fits { get { Fit(rectTransform.rect.size); return fits; } }

        static readonly TextGenerator ruler = new TextGenerator(); string knownText; Vector2 knownBox; int knownSize, size; float knownScale; bool wrap, fits;

        float Wide(string s, int at) { var g = GetGenerationSettings(Vector2.zero); g.fontSize = at; g.resizeTextForBestFit = false; g.horizontalOverflow = HorizontalWrapMode.Overflow; g.updateBounds = false; return ruler.GetPreferredWidth(s, g) / pixelsPerUnit; }
        float Tall(string s, int at, float w) { var g = GetGenerationSettings(new Vector2(w, 0)); g.fontSize = at; g.resizeTextForBestFit = false; g.horizontalOverflow = HorizontalWrapMode.Wrap; g.updateBounds = false; return ruler.GetPreferredHeight(s, g) / pixelsPerUnit; }

        void Fit(Vector2 box)
        {
            string s = text ?? ""; if (s == knownText && box == knownBox && fontSize == knownSize && pixelsPerUnit == knownScale) return; knownText = s; knownBox = box; knownSize = fontSize; knownScale = pixelsPerUnit;
            size = fontSize; wrap = false; fits = true; if (font == null || s.Length == 0 || box.x <= 1) return;
            // 一行（自己带了换行的，就是最长的那一行）
            float need = Wide(s, fontSize); int one = fontSize; if (need > box.x) { one = Mathf.FloorToInt(fontSize * box.x / need); while (one > Least && Wide(s, one) > box.x) one--; }
            if (Mode == Rows.One || (Mode == Rows.Auto && one >= fontSize * Squeeze)) { size = Mathf.Max(one, Least); fits = one >= Least; return; }
            // 换行：最长的单词要放得下，整段的高度也要放得下
            string word = ""; foreach (string x in s.Split(' ', '\n', '\u00A0')) if (x.Length > 0 && (word == "" || Wide(x, fontSize) > Wide(word, fontSize))) word = x;
            int many = fontSize; while (many > Least && (Wide(word, many) > box.x || Tall(s, many, box.x) > box.y + many * .3f)) many--;   // 最后一行下面本来就空着一点，超出那点看不出来
            if (Mode == Rows.Auto && one >= many) { size = Mathf.Max(one, Least); fits = one >= Least; return; }
            size = many; wrap = true; fits = many > Least;
        }

        readonly UIVertex[] quad = new UIVertex[4];
        protected override void OnPopulateMesh(VertexHelper fill)
        {
            if (font == null) return; m_DisableFontTextureRebuiltCallback = true;   // 换字号会让字体贴图重排，这时不要再重画自己
            var box = rectTransform.rect.size; Fit(box); var g = GetGenerationSettings(box); g.resizeTextForBestFit = false; g.fontSize = size; g.verticalOverflow = VerticalWrapMode.Overflow; g.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            cachedTextGenerator.PopulateWithErrors(text, g, gameObject); var v = cachedTextGenerator.verts; float k = 1 / pixelsPerUnit; fill.Clear(); if (v.Count > 0)
            {
                var off = new Vector2(v[0].position.x, v[0].position.y) * k; off = PixelAdjustPoint(off) - off;
                for (int i = 0; i < v.Count; i++) { int c = i & 3; quad[c] = v[i]; quad[c].position *= k; quad[c].position.x += off.x; quad[c].position.y += off.y; if (c == 3) fill.AddUIVertexQuad(quad); }
            }
            m_DisableFontTextureRebuiltCallback = false;
        }
    }
}
