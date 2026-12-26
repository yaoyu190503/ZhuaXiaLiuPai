using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>小游戏上面盖的那一层现在是哪一张：没有、等人到齐、名次、打完了正要回去、作废、这台电脑上看不见。</summary>
    public enum PartySheet { None, Wait, Ranking, Home, Broken, Lame }

    /// <summary>小游戏开头和结尾的那层：等人到齐，打完的名次，出了毛病的说明。每个小游戏都一样，不用各写各的。</summary>
    public sealed class PartyCurtain
    {
        readonly RectTransform root, sheet; readonly PartySetup s; readonly Action home; readonly RoomState room; Text left; string shown = "";
        /// <summary>现在亮着的是哪一张。</summary>
        public PartySheet Now { get; private set; } public string Left => left != null ? left.text : "";

        public PartyCurtain(Transform parent, Camera eye, PartySetup setup, Action home, RoomState room)
        {
            s = setup; this.home = home; this.room = room; var g = new GameObject("PartyCurtain", typeof(RectTransform)); g.transform.SetParent(parent, false); var c = g.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = eye; c.planeDistance = Mathf.Max(eye.nearClipPlane * 1.5f, .055f); c.sortingOrder = 30; g.AddComponent<GraphicRaycaster>();
            var k = g.AddComponent<CanvasScaler>(); k.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; k.referenceResolution = new Vector2(FlowStyle.W, FlowStyle.H); k.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; root = (RectTransform)g.transform; sheet = Ui.Box(root, "Sheet", 0, 0, 760, 300); sheet.anchorMin = sheet.anchorMax = sheet.pivot = new Vector2(.5f, .5f);
        }
        /// <summary>局面变了。lame：这台电脑上小游戏的画面出错了。</summary>
        public void Show(PartyState now, bool lame)
        {
            bool uses = PartyGames.Find(s.Session.Game)?.UsesChips ?? false; var want = now.Broken ? PartySheet.Broken : now.Stage == PartyStage.Done ? uses && !lame ? PartySheet.Ranking : PartySheet.Home : lame ? PartySheet.Lame : now.Stage == PartyStage.Wait ? PartySheet.Wait : PartySheet.None; string key = Lang.Now + want + string.Join(",", now.Purses.Select(p => p.Peer + ":" + p.Net + p.Chips + p.Gone)); if (want == PartySheet.Ranking ? key == shown : want == Now) return; shown = key; Now = want; Ui.Clear(sheet); left = null; if (want == PartySheet.None || want == PartySheet.Home && now.Left <= 0) return;
            if (want == PartySheet.Ranking) { Ranking(now); return; } string text = want == PartySheet.Wait ? Lang.T("等大家都坐好…") : want == PartySheet.Broken ? Lang.T("这一局出了毛病，不算。推上桌的筹码都退回来了，马上回大堂。") : want == PartySheet.Lame ? Lang.T("这个小游戏在你这台电脑上出了毛病。等这一局打完，会自己回大堂。") : Lang.T("打完了，回大堂"); Size(760, want == PartySheet.Wait || want == PartySheet.Home ? 110 : 150, 70); var c = Ui.Rect(sheet, 0, 0, 760, sheet.sizeDelta.y, new Color(.08f, .07f, .11f, .93f), 4, 12, "Wait"); c.Line = FlowStyle.Lamp; Ui.Para(c.transform, Ui.Glue(text), 40, 12, 680, sheet.sizeDelta.y - 24, 29, FlowStyle.Cream, TextAnchor.MiddleCenter);
        }
        void Size(float w, float h, float up) { sheet.sizeDelta = new Vector2(w, h); sheet.anchoredPosition = new Vector2(0, up); }

        /// <summary>名次：这一局谁多了、谁少了，手里还有多少。电脑的筹码是酒店出的，只写输赢。</summary>
        void Ranking(PartyState now)
        {
            var l = now.Purses.OrderByDescending(p => p.Net).ToList(); float h = 256 + l.Count * 66; Size(760, h, 0); var c = Ui.Card(sheet, 0, 0, 760, h, FlowStyle.NightDeep, "Ranking"); Ui.Title(c, Lang.T(GameCatalog.Find(s.Session.Game).Name), 30, 10, 560, 74, 42, FlowStyle.Cream); Ui.Seal(c, Lang.T("名次"), 676, 6, 30);
            Ui.Label(c, Lang.T("这一局"), 390, 72, 150, 34, 18, FlowStyle.CreamDim, TextAnchor.MiddleRight, false); Ui.Label(c, Lang.T("手里还有"), 556, 72, 150, 34, 18, FlowStyle.CreamDim, TextAnchor.MiddleRight, false);
            for (int i = 0; i < l.Count; i++)
            {
                var p = l[i]; var who = s.Of(p.Peer); if (who == null) continue; float y = 112 + i * 66; bool mine = who == s.Me; Ui.Rect(c, 20, y, 696, 58, mine ? FlowStyle.LampDeep : FlowStyle.Dusk, 3, 8, "Row"); var ink = mine ? FlowStyle.Ink : FlowStyle.Cream; Ui.Badge(c, (1 + l.Count(o => o.Net > p.Net)).ToString(), 30, y + 7, 44, i == 0, 24);
                Ui.Label(c, p.Gone ? Lang.F("{0}（走了）", who.Name) : who.Name, 90, y + 2, 300, 54, 25, ink); Ui.Label(c, Chips.Net(p.Net), 390, y + 2, 150, 54, 28, mine ? FlowStyle.Ink : p.Net > 0 ? FlowStyle.LampLight : p.Net < 0 ? FlowStyle.SkyBlue : FlowStyle.Cream, TextAnchor.MiddleRight); Ui.Label(c, who.Bot || p.Gone ? "—" : Chips.Say(p.Chips), 556, y + 2, 150, 54, 23, ink, TextAnchor.MiddleRight);
            }
            float low = 124 + l.Count * 66; left = Ui.Label(c, "", 30, low, 380, 70, 22, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false); if (room == null || room.IAmHost) Ui.Button(c, Lang.T("回大堂"), 436, low, 280, 70, Look.Lamp, () => home(), 30, "PartyHome"); else { Ui.Label(c, Lang.T("一起回大堂"), 436, low, 280, 70, 24, FlowStyle.LampLight, TextAnchor.MiddleRight); }
        }
        public void Step(PartyState now, float dt, bool clear)
        {
            if (left != null) { string t = Lang.F("{0} 秒后回大堂", Mathf.CeilToInt(now.Left)); if (left.text != t) left.text = t; } if (sheet.gameObject.activeSelf != clear) sheet.gameObject.SetActive(clear);
        }
    }
}
