using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Flow
{
    /// <summary>
    /// 玩法介绍，四页：每种牌有什么用、怎么操作、出牌规则，还有二十一点。顶上的页签随时切换。
    /// 初始界面、“开一局”和牌桌菜单都能打开，返回时回到来的地方。
    /// </summary>
    public abstract class GuidePage : Page
    {
        protected readonly Action back; protected GuidePage(Action onBack) { back = onBack; }
        const float TabW = 186, TabGap = 10, TabRight = 1478;
        /// <summary>标题和页签。which：现在是第几页。</summary>
        protected void Tabs(int which, string seal)
        {
            Header(Lang.T("玩法介绍"), seal); float x = TabRight - TabW * 4 - TabGap * 3; void Tab(int i, string name, string text, Func<Page> to) { var b = Ui.Button(Root, text, x + i * (TabW + TabGap), 40, TabW, 60, i == which ? Look.Lamp : Look.Night, () => { if (i != which) App.Show(to()); }, 26, name); if (i == which) First = b; }
            Tab(0, "GuideCards", Lang.T("每种牌"), () => new CardsPage(back)); Tab(1, "GuideKeys", Lang.T("怎么操作"), () => new HelpPage(back)); Tab(2, "GuideRules", Lang.T("出牌规则"), () => new RulesPage(back)); Tab(3, "GuideTwenty", Lang.T("二十一点"), () => new TwentyPage(back));
        }
        public override void GoBack() => back();
    }

    /// <summary>每种牌有什么用：一种一格，左边牌面，右边分点说。</summary>
    public sealed class CardsPage : GuidePage
    {
        const float W = 484, H = 312, Gap = 14, ArtW = 134, ArtH = ArtW * 740 / 510;
        public CardsPage(Action onBack) : base(onBack) { }
        public override void Build()
        {
            Scene(FlowStyle.Plum, 800, 104, 8, .95f, 806); Tabs(0, Lang.T("认牌")); var deck = CardCatalog.BuildDeck();
            Kind(0, CardKind.Normal, FlowStyle.NightDeep, deck, Lang.T("没有特别的效果"), Lang.T("数字和桌上的挨着\n就能出"), Lang.T("1 和 5 也算挨着"));
            Kind(1, CardKind.Bell, FlowStyle.BrickDeep, deck, Lang.T("打出去，大家\n先把手收回来"), Lang.T("听到“叮”，\n马上按空格"), Lang.T("最慢的多摸 1 张"));
            Kind(2, CardKind.Extra, FlowStyle.Green, deck, Lang.T("除了出牌的人，\n每人摸 1 张"), Lang.T("这时候手能动，\n正好趁乱藏牌"), Lang.T("数字只有 1、3、5"));
            Kind(3, CardKind.Draw, FlowStyle.Wood, deck, Lang.T("选一个人，从你\n手里抽走 1 张"), Lang.T("他看不到牌面，\n只能蒙着抽"), Lang.T("抽走最后一张，\n你就赢了"));
            Kind(4, CardKind.Stick, FlowStyle.Green, deck, Lang.T("谁有同数字的，\n马上再贴 1 张"), Lang.T("自己也能贴，\n谁快算谁的"), Lang.T("从贴的人的下家\n接着出"));
            Kind(5, CardKind.Ledger, FlowStyle.Dusk, deck, Lang.T("只有警长能打"), Lang.T("别人只能偷偷藏掉"), Lang.T("只剩它时，摸 1 张\n盖章，以后就能打"));
        }
        void Kind(int i, CardKind k, Color color, List<CardItem> deck, params string[] points)
        {
            var c = Ui.Card(Root, 60 + i % 3 * (W + Gap), 142 + i / 3 * (H + Gap), W, H, color, "Kind_" + k); Ui.Label(c, CardCatalog.KindName(k), 24, 10, 250, 50, 34, FlowStyle.LampLight); Ui.Label(c, Lang.F("{0} 张", deck.Count(x => x.Face.Kind == k)), W - 24 - 180, 14, 158, 44, 23, FlowStyle.CreamDim, TextAnchor.MiddleRight, false);
            var o = Ui.Rect(c, 22, 72, ArtW, ArtH, FlowStyle.Cream, 4, 10, "Art"); o.Shadow = new Color(.04f, .03f, .06f, .7f); var art = CardArt.Front(new CardFace(k, CardCatalog.Numbers(k).First())); if (art != null) { var img = Ui.Box(o.transform, "Face", 0, 0, ArtW, ArtH).gameObject.AddComponent<UnityEngine.UI.RawImage>(); img.texture = art; img.raycastTarget = false; }
            const float top = 68, low = H - 24 - 16; float x = 22 + ArtW + 20, w = W - 24 - x - 34, all = 0; var says = points.Select(p => Ui.Para(c, p, x + 22, top, w, 64, 23, FlowStyle.Cream)).ToList(); var tall = says.Select(t => Lang.Latin ? 56 : t.preferredHeight).ToList(); foreach (float t in tall) all += t;
            float gap = Mathf.Clamp((low - top - all) / points.Length, 2, 15), y = top + gap / 2; for (int n = 0; n < says.Count; n++) { var r = says[n].rectTransform; r.sizeDelta = new Vector2(w, tall[n] + 4); r.anchoredPosition = new Vector2(r.anchoredPosition.x, -y - (tall[n] + 4) / 2); Ui.Oval(c, x, y + 9, 11, 11, FlowStyle.Lamp, 0, "Dot"); y += tall[n] + gap; }   // 行数不一样，按实际高度往下排
        }
    }

    /// <summary>二十一点怎么打。左边两张牌做样子，右边分点说。</summary>
    public sealed class TwentyPage : GuidePage
    {
        const float W = 484, H = 312, Gap = 14; public TwentyPage(Action onBack) : base(onBack) { }
        public override void Build()
        {
            Scene(FlowStyle.Plum, 800, 104, 8, .95f, 806); Tabs(3, Lang.T("庄家")); const int fish = 13, bone = 26, bell = 39;
            Kind(0, Lang.T("怎么算赢"), FlowStyle.NightDeep, 9 + fish, 8, Lang.T("和庄家比，谁离\n21 点近谁赢"), Lang.T("超过 21 点就爆了，\n马上输"), Lang.T("一样大是平手，\n注码退给你"));
            Kind(1, Lang.T("牌怎么算"), FlowStyle.Wood, 11 + bone, 0 + bell, Lang.T("2 到 10 照数字算"), Lang.T("J、Q、K 都算 10 点"), Lang.T("A 算 1 点或 11 点，\n哪个好就算哪个"));
            Kind(2, Lang.T("黑杰克"), FlowStyle.BrickDeep, 12, 0 + fish, Lang.T("头两张就是 21 点"), Lang.T("赔一倍半：\n押 1000 赢 1500"), Lang.T("庄家也是黑杰克，\n就算平手"));
            Kind(3, Lang.T("庄家"), FlowStyle.Green, 6 + bell, 9, Lang.T("不到 17 点必须要牌"), Lang.T("到了 17 点必须停"), Lang.T("庄家爆了，\n没爆的人都赢"));
            Kind(4, Lang.T("加倍、分牌、保险"), FlowStyle.Green, 7 + fish, 7 + bone, Lang.T("加倍：再押一份，\n只拿一张"), Lang.T("分牌：两张同点，\n拆成两手打"), Lang.T("保险：庄家亮 A 时买，\n他真是黑杰克就赔两倍"));
            Kind(5, Lang.T("筹码"), FlowStyle.Dusk, 10 + bell, 12 + fish, Lang.F("每人先领 {0}，\n哪张桌上都能用", Chips.Say(Chips.Start)), Lang.F("输光了酒店借 {0}，\n一晚只借一次", Chips.Say(Chips.Loan)), Lang.T("还不够就请朋友送：\n按 Tab，点“送筹码”"));
        }
        void Kind(int i, string name, Color color, int one, int two, params string[] points)
        {
            var c = Ui.Card(Root, 60 + i % 3 * (W + Gap), 142 + i / 3 * (H + Gap), W, H, color, "Twenty_" + i); Ui.Label(c, name, 24, 10, 430, 50, 32, FlowStyle.LampLight); PokerArt.Draw(c, one, 24, 84, 102, 7); PokerArt.Draw(c, two, 64, 108, 102, -7);
            const float top = 68, low = H - 24 - 16; float x = 196, w = W - 24 - x - 30, all = 0; var says = points.Select(p => Ui.Para(c, p, x + 22, top, w, 64, 23, FlowStyle.Cream)).ToList(); var tall = says.Select(t => Lang.Latin ? 60 : t.preferredHeight).ToList(); foreach (float t in tall) all += t;
            float gap = Mathf.Clamp((low - top - all) / points.Length, 2, 15), y = top + gap / 2; for (int n = 0; n < says.Count; n++) { var r = says[n].rectTransform; r.sizeDelta = new Vector2(w, tall[n] + 4); r.anchoredPosition = new Vector2(r.anchoredPosition.x, -y - (tall[n] + 4) / 2); Ui.Oval(c, x, y + 9, 11, 11, FlowStyle.Lamp, 0, "Dot"); y += tall[n] + gap; }
        }
    }

    /// <summary>页面上画一张牌。图和桌上用的是同一张，不说是哪副就是扑克牌。</summary>
    public static class PokerArt
    {
        public static RectTransform Draw(Transform on, int card, float x, float y, float w, float tilt, CardSheet sheet = null)
        {
            float h = w * 740 / 510; var o = Ui.Rect(on, x, y, w, h, FlowStyle.Cream, 3, 8, "Poker"); o.Shadow = new Color(.04f, .03f, .06f, .6f); var i = Ui.Box(o.transform, "Face", 3, 3, w - 6, h - 6).gameObject.AddComponent<UnityEngine.UI.RawImage>(); sheet ??= CardSheet.Standard; i.texture = Resources.Load<Texture2D>(sheet.Picture); i.raycastTarget = false;
            var c = sheet.Corner(sheet.Cell(card)); i.uvRect = new Rect(c.U + .012f / sheet.Columns, c.V + .012f / sheet.Rows, .976f / sheet.Columns, .976f / sheet.Rows); o.rectTransform.localRotation = Quaternion.Euler(0, 0, tilt); return o.rectTransform;
        }
    }
}
