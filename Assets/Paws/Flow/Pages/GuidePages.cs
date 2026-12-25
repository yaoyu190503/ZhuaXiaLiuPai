using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Flow
{
    /// <summary>
    /// 玩法介绍，三页：每种牌有什么用、怎么操作、出牌规则。顶上的页签随时切换。
    /// 初始界面、“开一局”和牌桌菜单都能打开，返回时回到来的地方。
    /// </summary>
    public abstract class GuidePage : Page
    {
        protected readonly Action back; protected GuidePage(Action onBack) { back = onBack; }
        const float TabW = 196, TabGap = 10, TabRight = 1478;
        /// <summary>标题和页签。which：现在是第几页。</summary>
        protected void Tabs(int which, string seal)
        {
            Header(Lang.T("玩法介绍"), seal); float x = TabRight - TabW * 3 - TabGap * 2; void Tab(int i, string name, string text, Func<Page> to) { var b = Ui.Button(Root, text, x + i * (TabW + TabGap), 40, TabW, 60, i == which ? Look.Lamp : Look.Night, () => { if (i != which) App.Show(to()); }, 26, name); if (i == which) First = b; }
            Tab(0, "GuideCards", Lang.T("每种牌"), () => new CardsPage(back)); Tab(1, "GuideKeys", Lang.T("怎么操作"), () => new HelpPage(back)); Tab(2, "GuideRules", Lang.T("出牌规则"), () => new RulesPage(back));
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
}
