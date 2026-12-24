using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>常规、私账、响铃、加单、抽牌、贴牌。</summary>
    public enum CardKind { Normal = 0, Ledger = 1, Bell = 2, Extra = 3, Draw = 4, Stick = 5 }

    /// <summary>
    /// 一种牌面。规则只看种类和数字。制作人 2026-12-24 定的：没有花色（原来的圆、方去掉了）。
    /// 同一种牌有 A、B 两幅画，只是画不一样，玩起来没有区别。
    /// </summary>
    public readonly struct CardFace
    {
        public readonly CardKind Kind; public readonly int Number; public readonly char Art;
        public CardFace(CardKind kind, int number, char art = 'A') { Kind = kind; Number = number; Art = art; }
        /// <summary>牌面图片的资源名，例如 Normal_3_A。美术组导出的 PNG 就叫这个名字。</summary>
        public string ArtName => Kind + "_" + Number + "_" + Art;
        public string DisplayName => Lang.F("{0}{1}|牌名和数字", CardCatalog.KindName(Kind), Number);
        public override string ToString() => ArtName;
    }

    /// <summary>一张实体牌。Id 在一局里唯一，牌不能复制，也不能凭空消失。</summary>
    public sealed class CardItem
    {
        public readonly int Id; public CardFace Face { get; private set; }
        public CardItem(int id, CardFace face) { Id = id; Face = face; }
        /// <summary>联机时，别人手里的牌只有编号，不知道是哪一张。</summary>
        public bool Known => Face.Number > 0;
        /// <summary>私账盖过章：平民也能当普通牌打。离开这双手就不算了。</summary>
        public bool Stamped { get; internal set; }
        /// <summary>房主告诉我这是哪一张了。只能说一次，之后不会变。</summary>
        public void Learn(CardFace face) { if (!Known) Face = face; }
    }

    public static class CardCatalog
    {
        public const string BackArtName = "Back", SheriffArtName = "Role_Sheriff", CitizenArtName = "Role_Citizen";
        public static readonly char[] Arts = { 'A', 'B' };
        public const int DeckSize = 90;

        public static string KindName(CardKind k)
        {
            switch (k)
            {
                case CardKind.Normal: return Lang.T("常规"); case CardKind.Ledger: return Lang.T("私账"); case CardKind.Bell: return Lang.T("响铃");
                case CardKind.Extra: return Lang.T("加单"); case CardKind.Stick: return Lang.T("贴牌"); default: return Lang.T("抽牌");
            }
        }

        /// <summary>这种牌有什么特别，一句话说给玩家听。普通牌是空的。</summary>
        public static string Effect(CardKind k)
        {
            switch (k)
            {
                case CardKind.Ledger: return Lang.T("只有警长能打，别人只能藏掉"); case CardKind.Bell: return Lang.T("大家抢按空格，最慢的多摸 1 张");
                case CardKind.Extra: return Lang.T("其他人每人摸 1 张"); case CardKind.Draw: return Lang.T("选一个人，让他从你手里抽走 1 张"); case CardKind.Stick: return Lang.T("谁有同数字的，马上可以再贴 1 张"); default: return "";
            }
        }

        public static IEnumerable<int> Numbers(CardKind k)
        {
            if (k == CardKind.Extra) return new[] { 1, 3, 5 };
            if (k == CardKind.Draw) return new[] { 2, 4 };
            return new[] { 1, 2, 3, 4, 5 };
        }

        /// <summary>50 幅牌面（25 种牌，每种两幅画），每幅一次。</summary>
        public static List<CardFace> AllFaces()
        {
            var list = new List<CardFace>();
            foreach (CardKind k in new[] { CardKind.Normal, CardKind.Ledger, CardKind.Bell, CardKind.Extra, CardKind.Draw, CardKind.Stick })
                foreach (char a in Arts)
                    foreach (int n in Numbers(k)) list.Add(new CardFace(k, n, a));
            return list;
        }

        /// <summary>整副 90 张：常规牌每幅画 5 张，其余每幅 1 张。</summary>
        public static List<CardItem> BuildDeck()
        {
            var deck = new List<CardItem>(); int id = 1;
            foreach (var f in AllFaces())
                for (int i = 0; i < (f.Kind == CardKind.Normal ? 5 : 1); i++) deck.Add(new CardItem(id++, f));
            return deck;
        }
    }
}
