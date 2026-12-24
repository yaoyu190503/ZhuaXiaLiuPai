using System.Collections.Generic;

namespace Paws.Core
{
    public enum CardSeal { Round = 0, Square = 1 }

    /// <summary>常规、私账、响铃、加单、抽牌。</summary>
    public enum CardKind { Normal = 0, Ledger = 1, Bell = 2, Extra = 3, Draw = 4 }

    /// <summary>一种牌面，共 40 种。</summary>
    public readonly struct CardFace
    {
        public readonly CardKind Kind; public readonly CardSeal Seal; public readonly int Number;
        public CardFace(CardKind kind, CardSeal seal, int number) { Kind = kind; Seal = seal; Number = number; }
        /// <summary>牌面图片的资源名，例如 Normal_Round_3。美术组导出的 PNG 就叫这个名字。</summary>
        public string ArtName => Kind + "_" + Seal + "_" + Number;
        public string DisplayName => CardCatalog.KindName(Kind) + "·" + (Seal == CardSeal.Round ? "圆" : "方") + Number;
        public override string ToString() => ArtName;
    }

    /// <summary>一张实体牌。Id 在一局里唯一，牌不能复制，也不能凭空消失。</summary>
    public sealed class CardItem
    {
        public readonly int Id; public readonly CardFace Face;
        public CardItem(int id, CardFace face) { Id = id; Face = face; }
    }

    public static class CardCatalog
    {
        public const string BackArtName = "Back";
        public const int DeckSize = 80;

        public static string KindName(CardKind k)
        {
            switch (k)
            {
                case CardKind.Normal: return "常规"; case CardKind.Ledger: return "私账"; case CardKind.Bell: return "响铃";
                case CardKind.Extra: return "加单"; default: return "抽牌";
            }
        }

        public static IEnumerable<int> Numbers(CardKind k)
        {
            if (k == CardKind.Extra) return new[] { 1, 3, 5 };
            if (k == CardKind.Draw) return new[] { 2, 4 };
            return new[] { 1, 2, 3, 4, 5 };
        }

        /// <summary>40 种牌面，每种一次。</summary>
        public static List<CardFace> AllFaces()
        {
            var list = new List<CardFace>();
            foreach (CardKind k in new[] { CardKind.Normal, CardKind.Ledger, CardKind.Bell, CardKind.Extra, CardKind.Draw })
                foreach (CardSeal s in new[] { CardSeal.Round, CardSeal.Square })
                    foreach (int n in Numbers(k)) list.Add(new CardFace(k, s, n));
            return list;
        }

        /// <summary>整副 80 张：常规每种 5 张，其余每种 1 张。</summary>
        public static List<CardItem> BuildDeck()
        {
            var deck = new List<CardItem>(); int id = 1;
            foreach (var f in AllFaces())
                for (int i = 0; i < (f.Kind == CardKind.Normal ? 5 : 1); i++) deck.Add(new CardItem(id++, f));
            return deck;
        }
    }
}
