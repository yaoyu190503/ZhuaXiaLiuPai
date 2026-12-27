using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>大堂里画在屏幕上的：中间的小点、面前这样东西能干什么、别人头顶的名字、左下角的按键。</summary>
    public sealed class HallHud
    {
        // ---- 可调 ----
        /// <summary>名字离眼睛多高；多远开始淡、多远看不见（米）。</summary>
        const float Above = .47f, Fade = 6.5f, Gone = 10f;
        static readonly Color back = new Color(.08f, .07f, .11f, .86f);

        public readonly Canvas Canvas; readonly RectTransform root, prompt, sit, keys, sideBox; readonly CanvasGroup group, sitGroup; readonly Text what, sitWhat, how, side; readonly Shape cap; readonly Camera cam; readonly GameObject dotBox; string said = "", sitSaid = ""; float shown, sitShown;
        sealed class Tag { public RectTransform Box; public CanvasGroup Group; public Text Name; }
        readonly Dictionary<int, Tag> tags = new Dictionary<int, Tag>();
        /// <summary>现在提示的是什么，没有就是空的。检查用。</summary>
        public string Said => said;
        /// <summary>空格那一条写的是什么，没有就是空的。</summary>
        public string SitSaid => sitSaid;
        /// <summary>左下角那几行按键有多宽。超过 KeysMost 就会自己换行，还会被中间的消息条压住。</summary>
        public float KeysWide => how.preferredWidth; public const float KeysMost = 366;

        public HallHud(Camera c, Transform parent)
        {
            cam = c; var g = new GameObject("HallHud", typeof(RectTransform)); g.transform.SetParent(parent, false); Canvas = g.AddComponent<Canvas>(); Canvas.renderMode = RenderMode.ScreenSpaceCamera; Canvas.worldCamera = c; Canvas.planeDistance = Mathf.Max(c.nearClipPlane * 1.6f, .06f); Canvas.sortingOrder = 10;
            var s = g.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(FlowStyle.W, FlowStyle.H); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; root = (RectTransform)g.transform;
            var names = Ui.Fill(root, "Names"); names.SetAsFirstSibling(); var dot = Ui.Oval(root, 0, 0, 9, 9, new Color(.98f, .93f, .82f, .85f), 2, "Dot").rectTransform; At(dot, new Vector2(.5f, .5f), Vector2.zero); dotBox = dot.gameObject;
            prompt = Ui.Rect(root, 0, 0, 400, 62, back, 0, 9, "Prompt").rectTransform; At(prompt, new Vector2(.5f, 0), new Vector2(0, 138)); group = prompt.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0;
            cap = Ui.Rect(prompt, 10, 9, 44, 44, FlowStyle.Lamp, 4, 7, "Cap"); Ui.Label(cap.transform, "E", 0, 0, 44, 44, 26, FlowStyle.Ink, TextAnchor.MiddleCenter); what = Ui.Label(prompt, "", 70, 1, 320, 60, 27, FlowStyle.Cream);
            sit = Ui.Rect(root, 0, 0, 400, 52, back, 0, 8, "SitPrompt").rectTransform; At(sit, new Vector2(.5f, 0), new Vector2(0, 78)); sitGroup = sit.gameObject.AddComponent<CanvasGroup>(); sitGroup.alpha = 0; Ui.Label(Ui.Rect(sit, 8, 7, 84, 38, FlowStyle.Cream, 4, 7, "Cap").transform, Lang.T("空格"), 0, 0, 84, 38, 21, FlowStyle.Ink, TextAnchor.MiddleCenter).name = "CapText"; sitWhat = Ui.Label(sit, "", 104, 1, 320, 50, 24, FlowStyle.Cream);
            keys = Ui.Rect(root, 0, 0, 390, 92, back, 0, 7, "KeyLine").rectTransform; At(keys, Vector2.zero, new Vector2(20, 16)); how = Ui.Label(keys, "", 16, 2, 360, 64, 19, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false); Left(how, 16, 360, 88);
            sideBox = Ui.Rect(root, 0, 0, 200, 66, back, 0, 7, "TableKeys").rectTransform; At(sideBox, new Vector2(1, 0), new Vector2(-20, 76)); side = Ui.Label(sideBox, "", 16, 1, 180, 62, 19, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false); sideBox.gameObject.SetActive(false); Write();
        }
        /// <summary>字从左边 x 开始排，宽 w。字多字少，左边都对齐。</summary>
        static void Left(Text t, float x, float w, float h) { var r = t.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, .5f); r.anchoredPosition = new Vector2(x, 0); r.sizeDelta = new Vector2(w, h); }
        static void At(RectTransform r, Vector2 corner, Vector2 at) { r.anchorMin = r.anchorMax = r.pivot = corner; r.anchoredPosition = at; }
        /// <summary>换了语言，重新写一遍。</summary>
        public void Write() { how.text = Lang.T("W A S D 走　Shift 跑　空格 跳\n按住 Q 抽烟　右键 揍人\nE 用一下　G 挑游戏　Tab 房间码"); float w = Mathf.Min(how.preferredWidth, KeysMost); keys.sizeDelta = new Vector2(w + 32, 92); Left(how, 16, w + 4, 88); side.text = Lang.T("按住 Q 抽烟\n右键 揍人"); w = side.preferredWidth; sideBox.sizeDelta = new Vector2(w + 32, 66); Left(side, 16, w + 4, 62); said = sitSaid = ""; sit.Find("Cap/CapText").GetComponent<Text>().text = Lang.T("空格"); }

        /// <summary>这一处按 E 会怎样。</summary>
        public static string Say(HallSpot s)
        {
            switch (s.Do)
            {
                case HallDo.Game: { if (s.Id == "") return Lang.T("挑个游戏，叫大家坐下"); var g = GameCatalog.Find(s.Id); return g.Ready ? Lang.F("叫大家来玩{0}", Lang.T(g.Name)) : Lang.F("看看{0}（还在筹备）", Lang.T(g.Name)); }
                case HallDo.Place: return Lang.F("去{0}打一局", PlaceCatalog.NameOf(s.Id));
                case HallDo.Shop: return Lang.T("看看道具商店"); case HallDo.Chips: return Lang.T("去筹码柜台，算题能赚筹码"); case HallDo.Desk: return Lang.T("问问前台：房间码和客人"); case HallDo.Mirror: return Lang.T("照照镜子，换身打扮"); default: return Lang.T("推门离开大酒店");
            }
        }
        /// <summary>面前这一处。没有就收起来。</summary>
        public void Prompt(HallSpot s, float dt)
        {
            string say = s != null ? Say(s) : ""; if (say != said) { said = say; if (say != "") { what.text = say; float w = Mathf.Min(what.preferredWidth, 700); Left(what, 70, w + 4, 60); prompt.sizeDelta = new Vector2(w + 96, 62); shown = Mathf.Min(shown, .4f); } }
            shown = Mathf.MoveTowards(shown, say != "" ? 1 : 0, dt * 7); group.alpha = shown; prompt.localScale = Vector3.one * (GameSettings.Current.ReduceShake ? 1 : Mathf.Lerp(.92f, 1, shown));
        }
        /// <summary>空格那一条：near 是能坐下的位子，on 是已经坐着的。</summary>
        public void Sit(HallSeat near, HallSeat on, float dt)
        {
            string say = on != null ? Lang.T("站起来") : near == null ? "" : near.Game != "" ? Lang.F("坐下玩{0}", Lang.T(GameCatalog.Find(near.Game).Name)) : Lang.T("坐下"); if (say != sitSaid) { sitSaid = say; if (say != "") { sitWhat.text = say; float w = Mathf.Min(sitWhat.preferredWidth, 700); Left(sitWhat, 104, w + 4, 50); sit.sizeDelta = new Vector2(w + 128, 52); sitShown = Mathf.Min(sitShown, .4f); } }
            sitShown = Mathf.MoveTowards(sitShown, say != "" ? 1 : 0, dt * 7); sitGroup.alpha = sitShown;
            bool table = on != null && on.Game != ""; if (dotBox.activeSelf == table) { dotBox.SetActive(!table); keys.gameObject.SetActive(!table); sideBox.gameObject.SetActive(table); At(sit, table ? new Vector2(1, 0) : new Vector2(.5f, 0), table ? new Vector2(-20, 16) : new Vector2(0, 78)); }   // 坐在牌桌边时中间没有小点，这一条挪到右下角，让出底下那排按钮
        }
        /// <summary>有页面打开时整个收起来。</summary>
        public void Show(bool on) { if (Canvas.enabled != on) Canvas.enabled = on; }

        /// <summary>别人的名字挂在头顶上。</summary>
        public void Name(int id, string name, Vector3 eye)
        {
            if (!tags.TryGetValue(id, out var t))
            {
                t = tags[id] = new Tag(); var b = Ui.Rect(root.Find("Names"), 0, 0, 200, 34, new Color(.08f, .07f, .11f, .72f), 0, 6, "Name"); t.Box = b.rectTransform; t.Box.anchorMin = t.Box.anchorMax = new Vector2(.5f, .5f); t.Box.pivot = new Vector2(.5f, 0); t.Group = b.gameObject.AddComponent<CanvasGroup>(); t.Name = Ui.Label(t.Box, "", 12, 0, 176, 34, 21, FlowStyle.Cream, TextAnchor.MiddleCenter);
            }
            if (t.Name.text != name) { t.Name.text = name; float w = Mathf.Min(t.Name.preferredWidth, 300); Left(t.Name, 12, w + 4, 34); t.Box.sizeDelta = new Vector2(w + 28, 34); }
            var v = cam.WorldToViewportPoint(eye + Vector3.up * Above); float far = v.z; bool on = far > .2f && far < Gone; t.Group.alpha = on ? 1 - Mathf.InverseLerp(Fade, Gone, far) : 0; if (!on) return;
            t.Box.anchorMin = t.Box.anchorMax = new Vector2(v.x, v.y); t.Box.anchoredPosition = Vector2.zero; t.Box.localScale = Vector3.one * Mathf.Clamp(3.2f / far, .62f, 1.15f);
        }
        public void Forget(int id) { if (tags.TryGetValue(id, out var t)) { Ui.Remove(t.Box.gameObject); tags.Remove(id); } }
    }
}
