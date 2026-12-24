using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>抓人的画面：顶上谁是警长、满屏的“抓住了”、指人时的名单和圈、对错。只负责显示，规则在 SheriffGame。</summary>
    public sealed class SheriffView
    {
        // ---- 可调 ----
        /// <summary>大字弹进来、淡出各多久（秒），刚弹出时放大几倍，画面抖多少（设计像素）。</summary>
        const float PopSeconds = 0.13f, FadeSeconds = 0.18f, PopScale = 1.7f, Shake = 13f;
        const float ChipWidth = 158, ChipHeight = 50;

        sealed class Chip { public int Seat; public RectTransform Box; public Shape Face; public Text Name, Key; }
        readonly SheriffDirector dir; readonly Camera cam; readonly RectTransform canvas, stage, tag, splash, bang, point, verdict; readonly CanvasGroup splashFade; readonly Text tagText, tip, word, reason; readonly Shape ring, timeFill, wordBack, tagBack; static readonly Color dark = new Color(.08f, .07f, .11f, .88f); readonly List<Chip> chips = new List<Chip>();
        string nudge; float nudgeLeft; bool atMe;
        SheriffGame G => dir.Game;

        public SheriffView(SheriffDirector d, Camera c)
        {
            dir = d; cam = c; var g = new GameObject("SheriffHud", typeof(RectTransform)); g.transform.SetParent(d.transform, false); var v = g.AddComponent<Canvas>(); v.renderMode = RenderMode.ScreenSpaceCamera; v.worldCamera = c; v.planeDistance = Mathf.Max(c.nearClipPlane * 1.5f, .055f); v.sortingOrder = 20;   // 盖在按键面板上，菜单下面
            var s = g.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(FlowStyle.W, FlowStyle.H); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; canvas = (RectTransform)g.transform;

            var hoop = Ui.Oval(canvas, 0, 0, 100, 100, FlowStyle.None, 9, "Ring"); hoop.Rough = 2.2f; ring = hoop;
            stage = Ui.Box(canvas, "Stage", 0, 0, FlowStyle.W, FlowStyle.H); stage.anchorMin = stage.anchorMax = new Vector2(.5f, 1); stage.pivot = new Vector2(.5f, 1); stage.anchoredPosition = Vector2.zero;

            // 顶上的小牌：谁是警长。自己当警长时换成金底，一眼就看得出来
            tagBack = Ui.Rect(stage, 560, 14, 480, 42, dark, 0, 7, "Tag"); tag = tagBack.rectTransform; Star(tag, 8, 2, 38, FlowStyle.Lamp, 3f); tagText = Ui.Label(tag, "", 48, 1, 422, 40, 21, FlowStyle.Cream, TextAnchor.MiddleCenter);

            // 指人：一句话、名单、剩余时间
            float w = Mathf.Max(620, dir.Others.Count * (ChipWidth + 12) + 28); var p = Ui.Rect(stage, (FlowStyle.W - w) / 2, 10, w, 118, new Color(.07f, .06f, .10f, .93f), 4, 10, "Point"); p.Line = FlowStyle.Lamp; point = p.rectTransform; tip = Ui.Label(point, "", 16, 5, w - 32, 38, 23, FlowStyle.LampLight, TextAnchor.MiddleCenter);
            float x = (w - dir.Others.Count * (ChipWidth + 12) + 12) / 2;
            for (int i = 0; i < dir.Others.Count; i++)
            {
                int seat = dir.Others[i]; var face = Ui.Rect(point, x + i * (ChipWidth + 12), 45, ChipWidth, ChipHeight, FlowStyle.Cream, 4, 8, "Chip" + seat); var chip = new Chip { Seat = seat, Box = face.rectTransform, Face = face };
                chip.Key = Ui.Label(chip.Box, (i + 1).ToString(), 6, 3, 34, ChipHeight - 6, 26, FlowStyle.Brick, TextAnchor.MiddleCenter); chip.Name = Ui.Label(chip.Box, dir.ShortOf(seat), 40, 3, ChipWidth - 50, ChipHeight - 6, 24, FlowStyle.Ink, TextAnchor.MiddleCenter); chips.Add(chip);
            }
            Ui.Rect(point, 16, 103, w - 32, 7, FlowStyle.Dusk, 0, 0, "Track"); timeFill = Ui.Rect(point, 16, 103, w - 32, 7, FlowStyle.Lamp, 0, 0, "Time"); timeFill.Rough = 0; var tf = timeFill.rectTransform; tf.pivot = new Vector2(0, .5f); tf.anchoredPosition = new Vector2(16, tf.anchoredPosition.y);

            // 对错
            wordBack = Ui.Rect(stage, 500, 8, 600, 136, FlowStyle.Green, 6, 14, "Verdict"); verdict = wordBack.rectTransform; wordBack.Shadow = new Color(.04f, .03f, .06f, .8f); word = Ui.Title(verdict, "", 0, 0, 600, 92, 68, FlowStyle.Cream, TextAnchor.MiddleCenter, 6); reason = Ui.Label(verdict, "", 20, 88, 560, 40, 23, FlowStyle.Cream, TextAnchor.MiddleCenter);

            // 满屏的“抓住了”
            splash = Ui.Fill(canvas, "Splash"); splashFade = splash.gameObject.AddComponent<CanvasGroup>(); splashFade.blocksRaycasts = false; var veil = Ui.Fill(splash, "Veil").gameObject.AddComponent<Image>(); veil.color = new Color(.06f, .04f, .09f, .58f); veil.raycastTarget = false;
            bang = Ui.Box(splash, "Bang", 0, 0, FlowStyle.W, FlowStyle.H); bang.anchorMin = bang.anchorMax = new Vector2(.5f, .5f); bang.anchoredPosition = Vector2.zero;
            var rays = Ui.Box(bang, "Rays", 0, 0, FlowStyle.W, FlowStyle.H).gameObject.AddComponent<Strokes>(); rays.raycastTarget = false; var rng = new System.Random(3); float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            for (int i = 0; i < 84; i++) { float a = i * Mathf.PI * 2 / 84 + R(-.03f, .03f); var u = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); rays.Add(new Vector2(u.x * R(430, 620), u.y * R(210, 330)), u * R(1150, 1500), R(8, 30), i % 3 == 0 ? FlowStyle.LampLight : i % 3 == 1 ? FlowStyle.Lamp : FlowStyle.Cream); }
            var band = Ui.Box(bang, "Band", -260, 278, 2120, 344); band.localRotation = Quaternion.Euler(0, 0, 5); Slab(band, 0, 2120, 344, FlowStyle.Ink); Slab(band, 16, 2120, 312, FlowStyle.Lamp); Slab(band, 32, 2120, 280, FlowStyle.Brick);
            Star(band, 352, 82, 190, FlowStyle.Lamp, 8); Star(band, 1578, 72, 190, FlowStyle.Lamp, 8);
            var big = Ui.Title(band, Lang.T("抓住了"), 460, 28, 1200, 280, 232, FlowStyle.Cream, TextAnchor.MiddleCenter, 13); big.lineSpacing = 1;
            Changed(G.Phase); Refresh(0);
        }
        static void Slab(Transform p, float y, float w, float h, Color c) { var s = Ui.Rect(p, 0, y, w, h, c, 0, 0, "Slab"); s.Rough = 3; }
        /// <summary>五角星，和桌上的警徽一个样子。</summary>
        static void Star(Transform p, float x, float y, float size, Color fill, float line)
        {
            var xy = new float[20]; for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2 - i * Mathf.PI / 5, r = i % 2 == 0 ? .5f : .25f; xy[i * 2] = .5f + Mathf.Cos(a) * r; xy[i * 2 + 1] = .5f + Mathf.Sin(a) * r; }
            Ui.Poly(p, x, y, size, size, fill, line, xy);
        }

        /// <summary>正式开局时中间要放“轮到谁”，这块小牌靠到左边、“本机演示”那行的下面。</summary>
        public void DockTag() { tag.anchoredPosition = new Vector2(20 + tag.sizeDelta.x / 2, -58 - tag.sizeDelta.y / 2); }

        /// <summary>顶上小牌临时换一句话。</summary>
        public void Nudge(string text) { nudge = text; nudgeLeft = 1.8f; }

        /// <summary>进入新的一步时换内容，平时每帧只动位置。</summary>
        public void Changed(SheriffPhase p)
        {
            splash.gameObject.SetActive(p == SheriffPhase.Shout); point.gameObject.SetActive(p == SheriffPhase.Pointing); verdict.gameObject.SetActive(p == SheriffPhase.Verdict || p == SheriffPhase.Passing); tag.gameObject.SetActive(p == SheriffPhase.Watching); nudgeLeft = 0;
            if (p == SheriffPhase.Pointing) { atMe = false; tip.color = FlowStyle.LampLight; Put(tip, dir.IsMe(G.Sheriff) ? Lang.T("刚才是谁在藏牌？点那只动物，或按数字键") : Lang.F("{0}正在指人…", dir.NameOf(G.Sheriff))); foreach (var c in chips) { bool can = G.CanAccuse(c.Seat); Put(c.Name, can ? dir.ShortOf(c.Seat) : Lang.T("警长")); c.Key.enabled = dir.IsMe(G.Sheriff); } }
            if (p == SheriffPhase.Passing) { bool mine = dir.IsMe(G.Target); wordBack.color = FlowStyle.Night; Put(word, mine ? Lang.T("你当警长了") : Lang.F("{0}当警长", dir.ShortOf(G.Target))); Put(reason, mine ? Lang.F("{0}把警徽别到你胸口上", dir.NameOf(G.Sheriff)) : dir.IsMe(G.Sheriff) ? Lang.F("你把警徽别到{0}胸口上", dir.NameOf(G.Target)) : Lang.F("{0}把警徽别到{1}胸口上", dir.NameOf(G.Sheriff), dir.NameOf(G.Target))); }
            if (p != SheriffPhase.Verdict) return;
            bool right = G.Verdict == SheriffVerdict.Right; wordBack.color = right ? FlowStyle.Green : FlowStyle.BrickDeep; Put(word, right ? Lang.T("指对了") : G.Verdict == SheriffVerdict.Wrong ? Lang.T("指错了") : Lang.T("没指人")); bool me = G.Target >= 0 && dir.IsMe(G.Target); string who = G.Target < 0 || me ? "" : dir.NameOf(G.Target);
            string badge = !right || !G.PassBadge ? "" : me ? Lang.T("，警徽归你") : Lang.T("，警徽归他");
            Put(reason, right ? (!me ? Lang.F("{0}被抓了现行，牌收回手里", who) : Caught != "" ? Lang.F("你被抓了现行，{0} 收回你手里", Caught) : Lang.T("你被抓了现行，牌收回手里")) + badge : G.Verdict == SheriffVerdict.Wrong ? (me ? Lang.T("没抓到你的现行") : Lang.F("没抓到{0}的现行", who)) + Fine : Lang.T("时间到了，这次不算"));
        }

        /// <summary>自己被抓的是哪张牌，只有自己看得到名字。</summary>
        string Caught { get { foreach (var c in G.Hands(G.Target).Hand) if (c.Id == G.Returned && c.Known) return c.Face.DisplayName; return ""; } }
        string Fine => G.Fined > 0 ? dir.IsMe(G.Sheriff) ? Lang.F("，罚你摸 {0} 张牌", G.Fined) : Lang.F("，警长罚摸 {0} 张牌", G.Fined) : G.Pile != null && G.FineCards > 0 ? Lang.T("，牌堆空了，这次不罚") : "";

        public void Refresh(float dt)
        {
            dir.MoveBadge(dt); if (dir.InputBlocked) { if (canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false); return; }
            if (!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);
            switch (G.Phase)
            {
                case SheriffPhase.Watching:
                    if (tag.gameObject.activeSelf == G.Closed) tag.gameObject.SetActive(!G.Closed);
                    bool law = dir.IsMe(G.Sheriff); tagBack.color = law ? FlowStyle.Lamp : dark; tagText.color = law ? FlowStyle.Ink : FlowStyle.Cream; if (nudgeLeft > 0) { nudgeLeft -= dt; Put(tagText, nudge); }
                    else Put(tagText, !dir.IsMe(G.Sheriff) ? Lang.F("警长是 {0}，当心你的手", dir.NameOf(G.Sheriff)) : G.Cooldown > 0 ? Lang.T("刚才没抓对，等一下才能再吹哨") : Lang.T("你是警长　看到有人藏牌，马上按 F")); break;
                case SheriffPhase.Shout:
                    float t = G.Clock, pop = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / PopSeconds), 3); bool calm = GameSettings.Current.ReduceShake; float hit = calm ? 0 : Shake * Mathf.Clamp01(1 - (t - PopSeconds) / .28f) * (t < PopSeconds ? 0 : 1);
                    bang.localScale = Vector3.one * (calm ? 1 : Mathf.Lerp(PopScale, 1, pop)); bang.anchoredPosition = new Vector2(Mathf.Sin(t * 95), Mathf.Cos(t * 121)) * hit; splashFade.alpha = Mathf.Min(Mathf.Clamp01(t / .05f), Mathf.Clamp01((SheriffTiming.ShoutSeconds - t) / FadeSeconds)); break;
                case SheriffPhase.Pointing:
                    timeFill.rectTransform.localScale = new Vector3(G.Left, 1, 1); timeFill.color = G.Left < .3f ? FlowStyle.Brick : FlowStyle.Lamp;
                    if (atMe != dir.IsMe(G.Aim)) { atMe = !atMe; tip.color = atMe ? FlowStyle.Cream : FlowStyle.LampLight; Put(tip, atMe ? Lang.F("{0}正指着你！", dir.NameOf(G.Sheriff)) : Lang.F("{0}正在指人…", dir.NameOf(G.Sheriff))); }
                    foreach (var c in chips) { bool on = c.Seat == G.Aim, can = G.CanAccuse(c.Seat); c.Face.color = on ? FlowStyle.Lamp : can ? FlowStyle.Cream : FlowStyle.Grey; } break;
            }
            int at = G.Phase == SheriffPhase.Pointing && dir.IsMe(G.Sheriff) ? G.Aim : G.Phase == SheriffPhase.Verdict ? G.Target : -1; bool show = at >= 0 && !dir.IsMe(at) && OnScreen(at, out var mid, out var size) && Circle(mid, size); if (ring.gameObject.activeSelf != show) ring.gameObject.SetActive(show);
            if (show) ring.Paint(FlowStyle.None, G.Phase == SheriffPhase.Pointing ? FlowStyle.Lamp : G.Verdict == SheriffVerdict.Right ? new Color(.45f, .86f, .52f) : FlowStyle.Brick);
        }
        /// <summary>按画面比例钉住，窗口多大都不会歪。</summary>
        bool Circle(Vector2 mid, Vector2 size) { var r = ring.rectTransform; r.anchorMin = mid - size; r.anchorMax = mid + size; r.anchoredPosition = r.sizeDelta = Vector2.zero; return true; }
        static void Put(Text t, string s) { if (t.text != s) t.text = s; }

        // ---- 鼠标指着谁 ----
        /// <summary>这只动物的头和肩在画面上的椭圆：中心和半径，0–1。在身后时返回 false。</summary>
        public bool OnScreen(int seat, out Vector2 mid, out Vector2 size)
        {
            mid = size = Vector2.zero; var root = dir.RootOf(seat); Vector3 At(float y) => root.TransformPoint(new Vector3(0, y, .04f)); var core = At(1.12f); var c = cam.WorldToViewportPoint(core); if (c.z < .25f) return false;
            Vector3 top = cam.WorldToViewportPoint(At(1.42f)), low = cam.WorldToViewportPoint(At(.84f)), side = cam.WorldToViewportPoint(core + cam.transform.right * .245f); mid = new Vector2(c.x, (top.y + low.y) / 2); size = new Vector2(Mathf.Abs(side.x - c.x), Mathf.Abs(top.y - low.y) / 2); return true;
        }
        /// <summary>鼠标在哪张名单小牌或哪只动物上，没有是 -1。</summary>
        public int Pick(Vector2 screen)
        {
            foreach (var c in chips) if (RectTransformUtility.RectangleContainsScreenPoint(c.Box, screen, cam)) return G.CanAccuse(c.Seat) ? c.Seat : -1;
            Vector2 v = cam.ScreenToViewportPoint(screen); int best = -1; float near = 1;
            foreach (var c in chips) if (G.CanAccuse(c.Seat) && OnScreen(c.Seat, out var mid, out var size)) { float d = new Vector2((v.x - mid.x) / size.x, (v.y - mid.y) / size.y).magnitude; if (d < near) { near = d; best = c.Seat; } }
            return best;
        }
    }
}
