using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Paws.Core;
using Paws.Shared;

namespace Paws.Flow
{
    /// <summary>搭界面的小工具。坐标一律从父物体左上角算起，单位是 1600×900 的设计像素。</summary>
    public static class Ui
    {
        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var g = new GameObject(name, typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(.5f, .5f); r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x + w / 2, -y - h / 2); return r;
        }
        public static RectTransform Fill(Transform parent, string name)
        {
            var r = Box(parent, name, 0, 0, 0, 0); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.sizeDelta = Vector2.zero; r.anchoredPosition = Vector2.zero; return r;
        }
        public static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Remove(t.GetChild(i).gameObject); }
        public static void Remove(GameObject g) { if (g == null) return; if (Application.isPlaying) { g.SetActive(false); g.transform.SetParent(null, false); UnityEngine.Object.Destroy(g); } else UnityEngine.Object.DestroyImmediate(g); }

        // ---- 色块 ----
        public static Shape Rect(Transform parent, float x, float y, float w, float h, Color fill, float line = FlowStyle.Line, float cut = 9, string name = "Rect")
        {
            var s = Box(parent, name, x, y, w, h).gameObject.AddComponent<Shape>(); s.color = fill; s.LineWidth = line; s.Cut = cut; s.Seed = Mathf.RoundToInt(x * 7 + y * 13 + w); s.raycastTarget = false; return s;
        }
        public static Shape Oval(Transform parent, float x, float y, float w, float h, Color fill, float line = FlowStyle.Line, string name = "Oval")
        { var s = Rect(parent, x, y, w, h, fill, line, 0, name); s.Kind = Shape.Form.Ellipse; return s; }
        public static Shape Poly(Transform parent, float x, float y, float w, float h, Color fill, float line, params float[] xy)
        {
            var s = Rect(parent, x, y, w, h, fill, line, 0, "Poly"); s.Kind = Shape.Form.Poly; s.Points = new Vector2[xy.Length / 2];
            for (int i = 0; i < s.Points.Length; i++) s.Points[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]); return s;
        }
        /// <summary>奶油色牌框：外面一圈奶油色，里面是有黑边的底色。返回里面那层。</summary>
        public static RectTransform Card(Transform parent, float x, float y, float w, float h, Color inner, string name = "Card")
        {
            var o = Rect(parent, x, y, w, h, FlowStyle.Cream, 0, 16, name); o.Shadow = new Color(.04f, .03f, .06f, .75f); o.ShadowOffset = new Vector2(6, -8);
            return Rect(o.transform, 12, 12, w - 24, h - 24, inner, 5, 9, "Inner").rectTransform;
        }

        // ---- 文字 ----
        public static Text Label(Transform parent, string text, float x, float y, float w, float h, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool bold = true)
        {
            var g = Box(parent, "Text", x, y, w, h).gameObject; var t = Lang.Latin ? g.AddComponent<LatinText>() : g.AddComponent<Text>(); return Style(t, text, size, color, align, bold);
        }
        static Text Style(Text t, string text, int size, Color color, TextAnchor align, bool bold)
        {
            t.font = bold ? PawsFont.Bold : PawsFont.Regular; t.text = text; t.color = color; t.alignment = align; t.raycastTarget = false;
            // 玩家的名字会显示在这里，不能当成富文本解析
            t.supportRichText = false; t.fontSize = FlowStyle.Size(size); t.resizeTextForBestFit = true; t.resizeTextMaxSize = t.fontSize; t.resizeTextMinSize = 10;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.lineSpacing = .92f; return t;
        }
        /// <summary>会换行的一段话。中文没有空格，自动缩放会把它当成一个长词缩得很小，所以这里不缩放。</summary>
        public static Text Para(Transform parent, string text, float x, float y, float w, float h, int size, Color color, TextAnchor align = TextAnchor.UpperLeft)
        { var t = Label(parent, Glue(text), x, y, w, h, size, color, align, false); t.resizeTextForBestFit = false; t.verticalOverflow = VerticalWrapMode.Overflow; t.lineSpacing = 1f; if (t is LatinText l) l.Mode = LatinText.Rows.Many; return t; }
        /// <summary>中文里夹着英文和数字时，两边的空格换成“不断行”的空格，不然一行没写满就会提早换行。</summary>
        public static string Glue(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf(' ') < 0) return s; var c = s.ToCharArray(); bool Han(int i) => i >= 0 && i < c.Length && c[i] >= 0x2E80;
            for (int i = 0; i < c.Length; i++) if (c[i] == ' ' && (Han(i - 1) || Han(i + 1))) c[i] = '\u00A0'; return new string(c);
        }
        /// <summary>大标题：粗黑描边加落影。</summary>
        public static Text Title(Transform parent, string text, float x, float y, float w, float h, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, float ink = 5)
        {
            var t = Label(parent, text, x, y, w, h, size, color, align); t.resizeTextForBestFit = false; t.fontSize = size; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; if (t is LatinText l) l.Mode = LatinText.Rows.One;
            var o = t.gameObject.AddComponent<InkOutline>(); o.Width = ink; o.Drop = new Vector2(ink * .8f, -ink * 1.1f); return t;
        }
        /// <summary>砖红印章：中文竖排两个字；英语、德语是一个短词，横着写再竖过来，占的地方一样大。</summary>
        public static RectTransform Seal(Transform parent, string two, float x, float y, float size, float tilt = -4)
        {
            var s = Rect(parent, x, y, size, size * 1.72f, FlowStyle.Brick, 0, 5, "Seal"); s.Rough = 2.4f; s.rectTransform.localRotation = Quaternion.Euler(0, 0, tilt); int fs = Mathf.RoundToInt(size * .74f);
            if (Lang.Latin) { float tall = size * 1.72f; var t = Label(s.transform, two.ToUpperInvariant(), (size - tall) / 2 + 4, (tall - size) / 2, tall - 8, size, 40, FlowStyle.Cream, TextAnchor.MiddleCenter); t.fontSize = Mathf.RoundToInt(size * .62f); ((LatinText)t).Mode = LatinText.Rows.One; t.rectTransform.localRotation = Quaternion.Euler(0, 0, -90); return s.rectTransform; }
            for (int i = 0; i < two.Length && i < 2; i++) { var t = Label(s.transform, two[i].ToString(), -10, size * (.04f + i * .80f), size + 20, size * .86f, 40, FlowStyle.Cream, TextAnchor.MiddleCenter); t.resizeTextForBestFit = false; t.fontSize = fs; t.verticalOverflow = VerticalWrapMode.Overflow; }
            return s.rectTransform;
        }
        /// <summary>灯牌：暖黄底、奶油圈，像牌面左上角的点数。</summary>
        public static Text Badge(Transform parent, string text, float x, float y, float size, bool round = true, int font = 0)
        {
            var a = round ? Oval(parent, x, y, size, size, FlowStyle.Cream, 0, "Badge") : Rect(parent, x, y, size, size, FlowStyle.Cream, 0, 7, "Badge");
            float q = size * .09f; if (round) Oval(a.transform, q, q, size - q * 2, size - q * 2, FlowStyle.Lamp, size * .055f); else Rect(a.transform, q, q, size - q * 2, size - q * 2, FlowStyle.Lamp, size * .055f, 4);
            var t = Label(a.transform, text, 0, -size * .02f, size, size, 40, FlowStyle.Ink, TextAnchor.MiddleCenter); t.resizeTextForBestFit = false; t.fontSize = font > 0 ? font : Mathf.RoundToInt(size * .56f); t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }
        public static RectTransform Paw(Transform parent, float x, float y, float s, Color fill, float line = 4)
        {
            var b = Box(parent, "Paw", x, y, s, s); float[] t = { .02f, .30f, .24f, .06f, .52f, .06f, .74f, .30f };
            for (int i = 0; i < 4; i++) Oval(b, t[i * 2] * s, t[i * 2 + 1] * s, s * .24f, s * .31f, fill, line);
            Poly(b, s * .20f, s * .45f, s * .60f, s * .50f, fill, line, .5f, 1f, .78f, .86f, .98f, .45f, .92f, .1f, .68f, .02f, .5f, .12f, .32f, .02f, .08f, .1f, .02f, .45f, .22f, .86f); return b;
        }
        /// <summary>换语言的三个小按钮，各写各的叫法，谁都认得出自己那个。靠右上角放。</summary>
        public static void Languages(FlowApp app, float x, float y)
        {
            const float w = 128, h = 48, gap = 8; for (int i = 0; i < Lang.All.Length; i++) { var l = Lang.All[i]; Button(app.Page.Root, l.Name, x + i * (w + gap), y, w, h, Look.Night, () => app.SetLanguage(l.Id), 23, "Lang_" + l.Id).Chosen = l.Id == Lang.Now; }
        }
        public const float LanguagesWide = 128 * 3 + 16;
        /// <summary>一张牌背。美术组的图到位后直接用图。</summary>
        public static RectTransform CardBack(Transform parent, float x, float y, float w, float tilt)
        {
            float h = w * 740f / 510f; var art = CardArt.Back(); var o = Rect(parent, x, y, w, h, FlowStyle.Cream, w * .025f, w * .07f, "CardBack"); o.rectTransform.localRotation = Quaternion.Euler(0, 0, tilt);
            if (art != null) { var img = Box(o.transform, "Art", 0, 0, w, h).gameObject.AddComponent<RawImage>(); img.texture = art; img.raycastTarget = false; return o.rectTransform; }
            float q = w * .07f; Rect(o.transform, q, q, w - q * 2, h - q * 2, FlowStyle.Sky, w * .025f, w * .05f).Line = FlowStyle.BackBlue;
            Oval(o.transform, w * .13f, w * .15f, w * .2f, w * .2f, FlowStyle.SkyBlue, w * .02f).Line = FlowStyle.BackBlue; Rect(o.transform, w * .67f, h - w * .35f, w * .2f, w * .2f, FlowStyle.SkyBlue, w * .02f, 3).Line = FlowStyle.BackBlue;
            var z = Box(o.transform, "Zig", 0, 0, w, h).gameObject.AddComponent<Strokes>(); z.raycastTarget = false; for (int i = 0; i < 8; i++) z.Add(new Vector2((-.32f + i * .08f) * w, (i % 2 == 0 ? -.03f : .05f) * w), new Vector2((-.24f + i * .08f) * w, (i % 2 == 0 ? .05f : -.03f) * w), w * .05f, FlowStyle.BackBlue);
            return o.rectTransform;
        }

        // ---- 按钮和输入 ----
        public static PawsButton Button(Transform parent, string text, float x, float y, float w, float h, Look look, Action click, int size = 28, string name = null)
        {
            var root = Box(parent, name ?? ("Btn_" + text), x, y, w, h); root.gameObject.AddComponent<HitArea>(); var b = root.gameObject.AddComponent<PawsButton>(); b.transition = Selectable.Transition.None; b.Style = look;
            b.Ring = Rect(root, -9, -9, w + 18, h + 18, FlowStyle.None, 6, 14, "Focus"); b.Ring.Line = FlowStyle.LampLight; b.Ring.enabled = false;
            b.Body = Box(root, "Body", 0, 0, w, h); b.Body.anchorMin = b.Body.anchorMax = new Vector2(.5f, .5f); b.Body.anchoredPosition = Vector2.zero; b.Face = Rect(b.Body, 0, 0, w, h, Color.white, Mathf.Clamp(h * .07f, 3, 5), 9, "Face");
            if (!string.IsNullOrEmpty(text)) { b.Label = Label(b.Body, text, 12, 2, w - 24, h - 4, size, FlowStyle.Ink, TextAnchor.MiddleCenter); b.Weight = b.Label.gameObject.AddComponent<InkOutline>(); b.Weight.Width = size * .017f; }
            if (click != null) b.onClick.AddListener(() => click()); b.Repaint(); return b;
        }

        /// <summary>输入框。按 Esc 只退出输入，不丢已经打的字。</summary>
        public static InputField Input(Transform parent, string value, string hint, float x, float y, float w, float h, int size, Action<string> changed, Action enter, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var root = Box(parent, "Input", x, y, w, h); var ring = Rect(root, -8, -8, w + 16, h + 16, FlowStyle.None, 6, 14, "Focus"); ring.Line = FlowStyle.LampLight; ring.enabled = false;
            var bg = Rect(root, 0, 0, w, h, FlowStyle.Cream, 5, 8, "Face"); bg.raycastTarget = true;
            var words = Fill(root, "Words");   // 竖条和选中的底色会自动排到“文字的上一层”里最靠后，所以文字要单独装一层，不然会被底板盖住
            var t = Style(Box(words, "Text", 22, 4, w - 44, h - 8).gameObject.AddComponent<Text>(), "", size, FlowStyle.Ink, align, true); t.resizeTextForBestFit = false; t.fontSize = size; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var p = Label(words, hint, 22, 4, w - 44, h - 8, size, new Color(.35f, .29f, .33f, .62f), align, false); p.fontSize = size; p.resizeTextMaxSize = size;
            var f = root.gameObject.AddComponent<InputField>(); f.transition = Selectable.Transition.None; f.targetGraphic = bg; f.textComponent = t; f.placeholder = p; f.lineType = InputField.LineType.SingleLine; f.characterLimit = 64;
            f.customCaretColor = true; f.caretColor = FlowStyle.Brick; f.caretWidth = 4; f.selectionColor = new Color(.95f, .68f, .22f, .55f); f.text = value ?? "";
            string typed = f.text;
            f.onValueChanged.AddListener(v => { if (f.wasCanceled) return; typed = v; changed?.Invoke(v); });
            f.onEndEdit.AddListener(_ => { if (f.wasCanceled && f.text != typed) f.SetTextWithoutNotify(typed); });
            f.onSubmit.AddListener(_ => enter?.Invoke()); var watch = root.gameObject.AddComponent<FocusRing>(); watch.Field = f; watch.Ring = ring; return f;
        }

        public static Slider Slide(Transform parent, float x, float y, float w, float h, float lo, float hi, float value, Action<float> changed)
        {
            var root = Box(parent, "Slider", x, y, w, h); root.gameObject.AddComponent<HitArea>(); var ring = Rect(root, -16, -4, w + 32, h + 8, FlowStyle.None, 5, 12, "Focus"); ring.Line = FlowStyle.LampLight; ring.enabled = false;
            Rect(root, 0, h / 2 - 8, w, 16, FlowStyle.NightDeep, 4, 5); var area = Box(root, "Area", 0, 0, w, h); var fill = Rect(area, 0, 0, 10, 16, FlowStyle.Lamp, 4, 5, "Fill"); var hr = Oval(area, 0, 0, h * .8f, 0, FlowStyle.Cream, 5, "Knob");
            var s = root.gameObject.AddComponent<Slider>(); s.transition = Selectable.Transition.None; s.fillRect = fill.rectTransform; s.handleRect = hr.rectTransform; s.minValue = lo; s.maxValue = hi; s.SetValueWithoutNotify(value);
            fill.rectTransform.sizeDelta = new Vector2(0, 16 - h); fill.rectTransform.anchoredPosition = Vector2.zero; hr.rectTransform.sizeDelta = new Vector2(h * .8f, -h * .2f); hr.rectTransform.anchoredPosition = Vector2.zero;
            s.onValueChanged.AddListener(v => changed(v)); var watch = root.gameObject.AddComponent<FocusRing>(); watch.Ring = ring; return s;
        }
    }

    /// <summary>输入框和滑条的焦点框。输入框被选中就亮，滑条只在用键盘时亮。</summary>
    public sealed class FocusRing : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        public InputField Field; public Shape Ring;
        public void OnSelect(BaseEventData e) { if (Ring != null) Ring.enabled = Field != null || PawsButton.KeyboardMode; }
        public void OnDeselect(BaseEventData e) { if (Ring != null) Ring.enabled = false; }
    }
}
