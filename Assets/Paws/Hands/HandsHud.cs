using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>本人的操作提示：左右各一块面板，中间一行提示。信息和试玩网页一致。按 1600×900 设计。</summary>
    public sealed class HandsHud
    {
        static readonly Color ground = PawsMat.Hex("#0B202299"), cell = PawsMat.Hex("#21403BD0"), track = PawsMat.Hex("#06161AFF"), cream = PawsMat.Hex("#FFF3DC"), soft = PawsMat.Hex("#BCD0C6"), full = PawsMat.Hex("#FFCD79");
        static readonly Color[] tone = { PawsMat.Hex("#FFC77A"), PawsMat.Hex("#79D7C8") };

        sealed class Side { public Text Phase, Tip; public Image[] Cells = new Image[4]; public Text[] Keys = new Text[4], Names = new Text[4]; public RectTransform Fill; public Image Bar; }
        readonly HandsController hands; readonly Side[] sides = new Side[2]; readonly Text top, count, drop; readonly RectTransform dropZone; readonly Image[] dropEdge = new Image[4];
        public Canvas Canvas { get; }

        public HandsHud(HandsController c, Camera cam, Transform parent)
        {
            hands = c; var g = new GameObject("HandsHud", typeof(RectTransform)); g.transform.SetParent(parent, false); Canvas = g.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceCamera; Canvas.worldCamera = cam; Canvas.planeDistance = Mathf.Max(cam.nearClipPlane * 1.6f, .06f); Canvas.sortingOrder = 10;
            var s = g.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1600, 900); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; var root = (RectTransform)g.transform;

            dropZone = Box("DropZone", root, new Vector2(.5f, 0), new Vector2(0, 900 * HandsTuning.DropLine), new Vector2(900, 230), Color.clear); drop = Label(dropZone, "", 22, true, TextAnchor.MiddleCenter, new Vector2(0, -8), new Vector2(600, 32), new Vector2(.5f, 1));
            dropEdge[0] = Box("Top", dropZone, new Vector2(.5f, 1), Vector2.zero, new Vector2(900, 3), cream).GetComponent<Image>(); dropEdge[1] = Box("Bottom", dropZone, new Vector2(.5f, 0), Vector2.zero, new Vector2(900, 3), cream).GetComponent<Image>();
            dropEdge[2] = Box("Left", dropZone, new Vector2(0, .5f), Vector2.zero, new Vector2(3, 230), cream).GetComponent<Image>(); dropEdge[3] = Box("Right", dropZone, new Vector2(1, .5f), Vector2.zero, new Vector2(3, 230), cream).GetComponent<Image>();
            var mid = Box("Hint", root, new Vector2(.5f, 0), new Vector2(0, 14), new Vector2(620, 60), ground);
            top = Label(mid, "", 20, true, TextAnchor.MiddleCenter, new Vector2(0, 10), new Vector2(610, 30), new Vector2(.5f, .5f)); count = Label(mid, "", 15, false, TextAnchor.MiddleCenter, new Vector2(0, -16), new Vector2(600, 22), new Vector2(.5f, .5f)); count.color = soft;
            for (int i = 0; i < 2; i++) sides[i] = Build(root, (HandSide)i);
        }

        Side Build(RectTransform root, HandSide h)
        {
            int i = (int)h; var v = new Side(); var p = Box("Hand" + h, root, new Vector2(i, 0), new Vector2(i == 0 ? 16 : -16, 14), new Vector2(456, 122), ground); var corner = new Vector2(0, 1);
            var name = Label(p, HandsModel.Name(h) + "手", 22, true, TextAnchor.MiddleLeft, new Vector2(16, -8), new Vector2(60, 32), corner); name.color = tone[i];
            v.Phase = Label(p, "", 17, true, TextAnchor.MiddleLeft, new Vector2(74, -8), new Vector2(150, 32), corner); v.Tip = Label(p, "", 14, false, TextAnchor.MiddleRight, new Vector2(196, -8), new Vector2(246, 32), corner); v.Tip.color = soft;
            for (int j = 0; j < 4; j++)
            {
                var a = (HandAction)(j + 1); var c = Box("Key" + j, p, corner, new Vector2(14 + j * 108, -46), new Vector2(104, 46), cell); v.Cells[j] = c.GetComponent<Image>();
                v.Keys[j] = Label(c, HandsModel.Key(h, a), 20, true, TextAnchor.MiddleCenter, new Vector2(4, 0), new Vector2(30, 46), corner); v.Keys[j].color = tone[i];
                v.Names[j] = Label(c, HandsModel.ActionName(a), 17, false, TextAnchor.MiddleCenter, new Vector2(33, 0), new Vector2(66, 46), corner);
            }
            var t = Box("Track", p, corner, new Vector2(14, -102), new Vector2(428, 8), track); v.Fill = Box("Fill", t, new Vector2(0, .5f), Vector2.zero, new Vector2(428, 8), tone[i]); v.Bar = v.Fill.GetComponent<Image>(); return v;
        }

        public void Show(bool on) => Canvas.gameObject.SetActive(on);

        public void Refresh()
        {
            var m = hands.Model; Put(top, m.TopText()); Put(count, "手牌 " + m.Hand.Count + "　藏好 " + m.Hidden.Count + "　打出 " + m.Played.Count + (m.Pocket > .5f ? "　余牌在胸袋" : ""));
            for (int i = 0; i < 2; i++)
            {
                var h = (HandSide)i; var v = sides[i]; var s = m[h]; Put(v.Phase, m.PhaseText(h)); Put(v.Tip, m.TipText(h));
                for (int j = 0; j < 4; j++) { bool on = s.Action == (HandAction)(j + 1) && !s.Stop.HasValue; v.Cells[j].color = on ? tone[i] : cell; v.Names[j].color = on ? track : cream; v.Keys[j].color = on ? track : tone[i]; }
                float f = m.Meter(h); v.Fill.localScale = new Vector3(f, 1, 1); v.Bar.color = s.Hides && !s.Stop.HasValue && f >= HandTiming.ProbeSeconds / HandTiming.ActionSeconds ? full : tone[i];
            }
            dropZone.gameObject.SetActive(m.Dragging); if (m.Dragging) { Put(drop, m.DropReady ? "松开出牌" : "拖到这里出牌"); foreach (var e in dropEdge) e.color = drop.color = m.DropReady ? PawsMat.Hex("#B4F7C6") : PawsMat.Hex("#FFF3DC99"); }
        }
        static void Put(Text t, string s) { if (t.text != s) t.text = s; }

        // ---- 拼界面的小工具 ----
        /// <summary>corner 同时是锚点和自己的轴心。</summary>
        public static RectTransform Box(string name, RectTransform parent, Vector2 corner, Vector2 pos, Vector2 size, Color c)
        {
            var g = new GameObject(name, typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = corner; r.anchoredPosition = pos; r.sizeDelta = size;
            var i = g.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return r;
        }
        public static Text Label(RectTransform parent, string s, int size, bool bold, TextAnchor align, Vector2 pos, Vector2 box, Vector2 corner)
        {
            var g = new GameObject("Text", typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = corner; r.anchoredPosition = pos; r.sizeDelta = box;
            var t = g.AddComponent<Text>(); t.font = bold ? PawsFont.Bold : PawsFont.Regular; t.fontSize = size; t.alignment = align; t.color = cream; t.text = s; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }
    }
}
