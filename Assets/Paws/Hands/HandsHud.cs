using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>本人的操作提示：左下角一块右手的按键面板，中间一行提示。上排空手，下排藏牌。按 1600×900 设计。</summary>
    public sealed class HandsHud
    {
        // 颜色取自牌面“灯下黑”第 6 版，和流程组的界面一致
        static readonly Color ink = PawsMat.Hex("#17121A"), ground = PawsMat.Hex("#17121AB8"), cell = PawsMat.Hex("#1A2747E6"), track = PawsMat.Hex("#2C1F3E"), cream = PawsMat.Hex("#F6EAD0"), soft = PawsMat.Hex("#DCCBA6"), lamp = PawsMat.Hex("#F2AE38"), brick = PawsMat.Hex("#E0452F");
        const float PanelWidth = 268, PanelHeight = 133, KeyWidth = 124, KeyHeight = 28;
        static readonly (HandAction act, bool carry, string name)[] acts = { (HandAction.Smoke, false, /*zh*/"抽烟"), (HandAction.TouchChin, false, /*zh*/"摸下巴"), (HandAction.Smoke, true, /*zh*/"抽烟藏牌"), (HandAction.TouchChin, true, /*zh*/"摸下巴藏牌") };

        readonly CutBox[] cells = new CutBox[4]; readonly CutBox hit; readonly Text hitText; readonly Text[] keys = new Text[4], names = new Text[4]; readonly Text phase, tip; readonly RectTransform fill; readonly Image bar;
        readonly HandsController hands; readonly Text top, count, drop; readonly CanvasGroup hint; readonly RectTransform dropZone; readonly Image[] dropEdge = new Image[4];
        public Canvas Canvas { get; }

        public HandsHud(HandsController c, Camera cam, Transform parent)
        {
            hands = c; var g = new GameObject("HandsHud", typeof(RectTransform)); g.transform.SetParent(parent, false); Canvas = g.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceCamera; Canvas.worldCamera = cam; Canvas.planeDistance = Mathf.Max(cam.nearClipPlane * 1.6f, .06f); Canvas.sortingOrder = 10;
            var s = g.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1600, 900); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; var root = (RectTransform)g.transform;

            dropZone = Box("DropZone", root, new Vector2(.5f, 0), new Vector2(0, 900 * HandsTuning.DropLine), new Vector2(900, 230), Color.clear); drop = Label(dropZone, "", 22, true, TextAnchor.MiddleCenter, new Vector2(0, -8), new Vector2(600, 32), new Vector2(.5f, 1)); var rim = drop.gameObject.AddComponent<Outline>(); rim.effectColor = ink; rim.effectDistance = new Vector2(2, -2);
            dropEdge[0] = Box("Top", dropZone, new Vector2(.5f, 1), Vector2.zero, new Vector2(900, 3), cream).GetComponent<Image>(); dropEdge[1] = Box("Bottom", dropZone, new Vector2(.5f, 0), Vector2.zero, new Vector2(900, 3), cream).GetComponent<Image>();
            dropEdge[2] = Box("Left", dropZone, new Vector2(0, .5f), Vector2.zero, new Vector2(3, 230), cream).GetComponent<Image>(); dropEdge[3] = Box("Right", dropZone, new Vector2(1, .5f), Vector2.zero, new Vector2(3, 230), cream).GetComponent<Image>();
            var mid = Cut("Hint", root, new Vector2(.5f, 0), new Vector2(0, 10), new Vector2(560, 34), PawsMat.Hex("#17121AE0"), 0, 7).rectTransform; hint = mid.gameObject.AddComponent<CanvasGroup>(); hint.alpha = 0;
            top = Label(mid, "", 17, true, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(550, 30), new Vector2(.5f, .5f));
            var tally = Cut("Count", root, Vector2.zero, new Vector2(16, HandsTuning.HudBottom + PanelHeight + 6), new Vector2(PanelWidth, 22), ground, 0, 6).rectTransform; count = Label(tally, "", 13, false, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(PanelWidth, 22), new Vector2(.5f, .5f)); count.color = soft;

            var p = Cut("Keys", root, Vector2.zero, new Vector2(16, HandsTuning.HudBottom), new Vector2(PanelWidth, PanelHeight), ground, 0, 8).rectTransform; var corner = new Vector2(0, 1);
            Label(p, Lang.T("右手"), 16, true, TextAnchor.MiddleLeft, new Vector2(10, -4), new Vector2(Lang.Latin ? 46 : 40, 22), corner).color = lamp; phase = Label(p, "", 14, true, TextAnchor.MiddleLeft, new Vector2(Lang.Latin ? 64 : 50, -4), new Vector2(Lang.Latin ? 82 : 90, 22), corner);
            tip = Label(p, "", 12, false, TextAnchor.MiddleRight, new Vector2(110, -4), new Vector2(PanelWidth - 120, 22), corner); tip.color = soft;
            for (int j = 0; j < 4; j++)
            {
                var q = cells[j] = Cut("Key" + j, p, corner, new Vector2(8 + j % 2 * (KeyWidth + 4), -28 - j / 2 * (KeyHeight + 3)), new Vector2(KeyWidth, KeyHeight), cell, 2, 5); keys[j] = Label(q.rectTransform, HandsModel.Key(acts[j].act, acts[j].carry), 15, true, TextAnchor.MiddleCenter, new Vector2(4, 0), new Vector2(22, KeyHeight), corner);
                names[j] = Label(q.rectTransform, Lang.T(acts[j].name), 14, true, TextAnchor.MiddleCenter, new Vector2(26, 0), new Vector2(KeyWidth - 30, KeyHeight), corner);
            }
            hit = Cut("KeyHit", p, corner, new Vector2(8, -28 - 2 * (KeyHeight + 3)), new Vector2(PanelWidth - 16, KeyHeight), cell, 2, 5); hitText = Label(hit.rectTransform, Lang.T("对着谁按鼠标右键，就揍谁"), 14, true, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(PanelWidth - 24, KeyHeight), new Vector2(.5f, .5f));
            var t = Box("Track", p, corner, new Vector2(8, -123), new Vector2(PanelWidth - 16, 5), track); fill = Box("Fill", t, new Vector2(0, .5f), Vector2.zero, new Vector2(PanelWidth - 16, 5), lamp); bar = fill.GetComponent<Image>();
        }

        public void Show(bool on) => Canvas.gameObject.SetActive(on);

        public void Refresh(float dt)
        {
            var m = hands.Model; bool news = m.HasNews; if (news) Put(top, m.TopText()); hint.alpha = Mathf.MoveTowards(hint.alpha, news ? 1 : 0, dt / (news ? .12f : .5f));   // 淡出时留着最后那句，不换字
            Put(count, Lang.F("手牌 {0}　藏好 {1}　打出 {2}", m.Hand.Count, m.Hidden.Count, m.Played.Count));
            Put(phase, m.PhaseText); Put(tip, m.TipText); var h = m.Paw; bool may = m.CanHide;
            for (int j = 0; j < 4; j++) { bool on = h.Action == acts[j].act && h.Carry == acts[j].carry && !h.Stop.HasValue, off = acts[j].carry && !may; cells[j].color = on ? lamp : off ? PawsMat.Hex("#1A274766") : cell; names[j].color = on ? ink : off ? PawsMat.Hex("#F6EAD055") : cream; keys[j].color = on ? ink : off ? PawsMat.Hex("#F2AE3855") : lamp; }
            hit.color = h.Punching ? brick : cell; hitText.color = cream; fill.localScale = new Vector3(m.Meter, 1, 1); bar.color = m.IsCatchable ? brick : lamp;
            dropZone.gameObject.SetActive(m.Dragging); if (m.Dragging) { bool no = m.Rule?.Invoke(m.Touch) != null; Put(drop, no ? Lang.T("这张现在不能出") : m.DropReady ? Lang.T("松开出牌") : Lang.T("拖到这里出牌")); foreach (var e in dropEdge) e.color = no ? brick : m.DropReady ? lamp : PawsMat.Hex("#F6EAD099"); drop.color = no ? cream : dropEdge[0].color; }
        }
        static void Put(Text t, string s) { if (t.text != s) t.text = s; }

        // ---- 拼界面的小工具 ----
        /// <summary>corner 同时是锚点和自己的轴心。</summary>
        public static RectTransform Box(string name, RectTransform parent, Vector2 corner, Vector2 pos, Vector2 size, Color c)
        {
            var g = new GameObject(name, typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = corner; r.anchoredPosition = pos; r.sizeDelta = size;
            var i = g.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return r;
        }
        static CutBox Cut(string name, RectTransform parent, Vector2 corner, Vector2 pos, Vector2 size, Color c, float line, float cut)
        {
            var g = new GameObject(name, typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = corner; r.anchoredPosition = pos; r.sizeDelta = size;
            var b = g.AddComponent<CutBox>(); b.color = c; b.Edge = ink; b.Line = line; b.Corner = cut; b.raycastTarget = false; return b;
        }
        public static Text Label(RectTransform parent, string s, int size, bool bold, TextAnchor align, Vector2 pos, Vector2 box, Vector2 corner)
        {
            var g = new GameObject("Text", typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = corner; r.anchoredPosition = pos; r.sizeDelta = box;
            var t = Lang.Latin ? g.AddComponent<LatinText>() : g.AddComponent<Text>(); if (t is LatinText l) l.Mode = LatinText.Rows.One; t.font = bold ? PawsFont.Bold : PawsFont.Regular; t.fontSize = size; t.alignment = align; t.color = cream; t.text = s; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }
    }

    /// <summary>切掉四角的小框，墨色粗描边，和牌面、流程界面同一种刻版味道。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class CutBox : MaskableGraphic
    {
        public Color Edge; public float Line, Corner;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); if (Line > 0) Fill(vh, Edge, 0); Fill(vh, color, Line);
        }
        void Fill(VertexHelper vh, Color c, float inset)
        {
            var r = GetPixelAdjustedRect(); float l = r.xMin + inset, b = r.yMin + inset, R = r.xMax - inset, t = r.yMax - inset, k = Mathf.Max(0, Corner - inset * .6f), m = k * .65f; int o = vh.currentVertCount;   // 相邻两角切得不一样深，像手刻的
            void P(float x, float y) => vh.AddVert(new Vector3(x, y), c, Vector2.zero);
            P(l + k, b); P(l, b + m); P(l, t - k); P(l + m, t); P(R - k, t); P(R, t - m); P(R, b + k); P(R - m, b);
            for (int i = 1; i < 7; i++) vh.AddTriangle(o, o + i, o + i + 1);
        }
    }
}
