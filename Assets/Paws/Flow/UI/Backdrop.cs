using UnityEngine;

namespace Paws.Flow
{
    /// <summary>雨夜背景：底色、雨、一盏吊灯、灯光和桌面。每一页的灯角度不同，跟牌面一个路子。</summary>
    public sealed class Backdrop
    {
        public readonly RectTransform Root; Strokes rain; float fall;

        /// <param name="lampX">灯的位置，从页面左边算</param><param name="lampY">灯罩下沿，从页面上边算</param><param name="angle">灯的倾斜，正数把光打向右边</param>
        public Backdrop(Transform parent, Color sky, float lampX, float lampY, float angle, float lampSize = 1f, float tableY = 720, bool lamp = true)
        {
            Root = Ui.Fill(parent, "Backdrop"); var bg = Root.gameObject.AddComponent<UnityEngine.UI.Image>(); bg.color = sky; bg.raycastTarget = true;
            var c = Ui.Box(Root, "Center", 0, 0, FlowStyle.W, FlowStyle.H); c.anchorMin = c.anchorMax = new Vector2(.5f, .5f); c.anchoredPosition = Vector2.zero;
            var rng = new System.Random(7); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // 雨单独一层画布，每帧下落时不牵连整页重画
            var rr = Ui.Fill(Root, "Rain"); rr.gameObject.AddComponent<Canvas>(); rain = Ui.Fill(rr, "Drops").gameObject.AddComponent<Strokes>(); rain.raycastTarget = false; rain.WrapHeight = 1080;
            for (int i = 0; i < 240; i++) { float x = R(-900, 900), y = R(-540, 540), l = R(14, 30); rain.Add(new Vector2(x, y), new Vector2(x - l * .22f, y - l), R(2.5f, 4.5f), FlowStyle.Mix(sky, FlowStyle.SkyBlue, R(.35f, .75f))); }
            var front = Ui.Box(Root, "Front", 0, 0, FlowStyle.W, FlowStyle.H); front.anchorMin = front.anchorMax = new Vector2(.5f, .5f); front.anchoredPosition = Vector2.zero; front.gameObject.AddComponent<Canvas>();

            if (lamp)
            {
                var beam = Ui.Box(front, "Beam", lampX - 5, lampY - 5, 10, 10); beam.localRotation = Quaternion.Euler(0, 0, angle);
                float L = 1500, a = 118 * lampSize, b = a + L * .36f; var cone = Ui.Poly(beam, 5 - b, 5, b * 2, L, FlowStyle.Lamp, 0, .5f - a / b * .5f, 1, .5f + a / b * .5f, 1, 1, 0, 0, 0); cone.Rough = 3;
                var ray = Ui.Box(beam, "Rays", 0, 0, 10, 10).gameObject.AddComponent<Strokes>(); ray.raycastTarget = false;
                for (int i = 0; i < 230; i++) { float d = R(40, 1120), k = R(-.93f, .93f), len = R(26, 74) * (.6f + d / 900), w0 = Mathf.Lerp(a, b, d / L), w1 = Mathf.Lerp(a, b, (d + len) / L); ray.Add(new Vector2(k * w0, -d), new Vector2(k * w1, -d - len), R(4, 8), R(0, 1) < .8f ? FlowStyle.LampLight : FlowStyle.LampDeep); }
            }

            // 桌面往两边和下边多铺一些，16:10 和更宽的窗口也不露底
            var wood = Ui.Rect(front, -500, tableY, 2600, 700, FlowStyle.Wood, 7, 0, "Table"); wood.Rough = 2.5f; var grain = Ui.Box(wood.transform, "Grain", 0, 0, 2600, 700).gameObject.AddComponent<Strokes>(); grain.raycastTarget = false;
            if (lamp) { float px = lampX + Mathf.Tan(angle * Mathf.Deg2Rad) * (tableY + 60 - lampY), pw = 980 * Mathf.Lerp(.8f, 1.1f, lampSize - .5f); Ui.Oval(wood.transform, px + 500 - pw / 2, 14, pw, 170, FlowStyle.LampDeep, 0); Ui.Oval(wood.transform, px + 500 - pw * .36f, 30, pw * .72f, 118, FlowStyle.Lamp, 0); }
            for (int i = 0; i < 240; i++) { float x = R(-1290, 1200), y = R(60, 335), l = R(50, 220); grain.Add(new Vector2(x, y), new Vector2(x + l, y + R(-2, 2)), R(4, 9), R(0, 1) < .6f ? FlowStyle.WoodLight : FlowStyle.Mix(FlowStyle.Wood, FlowStyle.Ink, .45f)); }
            grain.transform.SetAsFirstSibling();
            if (lamp) Lamp(front, lampX, lampY, angle, lampSize);
        }

        static void Lamp(Transform p, float x, float y, float angle, float s)
        {
            var o = Ui.Box(p, "Lamp", x - 5, y - 5, 10, 10); o.localRotation = Quaternion.Euler(0, 0, angle); o.localScale = Vector3.one * s;
            Ui.Rect(o, 2, -900, 6, 800, FlowStyle.Ink, 0, 0, "Cord"); Ui.Oval(o, -62, -36, 134, 78, FlowStyle.LampLight, 0); Ui.Oval(o, -34, -24, 78, 52, FlowStyle.Cream, 0);
            Ui.Poly(o, -125, -122, 260, 124, FlowStyle.Ink, 6, .36f, 1, .64f, 1, .70f, .74f, 1, 0, 0, 0, .30f, .74f); Ui.Rect(o, -123, -8, 256, 12, FlowStyle.Cream, 4, 4, "Rim");
            var c = Ui.Box(o, "Cuts", 0, 0, 10, 10).gameObject.AddComponent<Strokes>(); c.raycastTarget = false;
            for (int i = 0; i < 15; i++) { float k = (i - 7) / 7f, top = 74 - (i % 3) * 14; c.Add(new Vector2(k * 100, 16), new Vector2(k * (100 - top * .82f), 16 + top * .8f), 6 - Mathf.Abs(k) * 2, FlowStyle.Lamp); }
        }

        public void Tick(float dt)
        {
            if (Paws.Core.GameSettings.Current.ReduceShake || rain == null) return;
            fall = Mathf.Repeat(fall + dt * FlowStyle.RainSpeed, 1080); rain.Fall = fall; rain.SetVerticesDirty();
        }
    }
}
