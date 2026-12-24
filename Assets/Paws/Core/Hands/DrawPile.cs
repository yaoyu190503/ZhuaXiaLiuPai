using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>牌堆：发完手牌剩下的牌。摸走一张就少一张，牌不会凭空多出来。</summary>
    public sealed class DrawPile
    {
        readonly List<CardItem> cards;
        public DrawPile(IEnumerable<CardItem> rest) { cards = new List<CardItem>(rest); }
        /// <summary>第 0 张在最底下。只有逻辑和测试能看，不能显示给玩家。</summary>
        public IReadOnlyList<CardItem> Cards => cards;
        public int Count => cards.Count;
        /// <summary>拿走最上面一张。空了返回 null。</summary>
        public CardItem Take() { if (cards.Count == 0) return null; var c = cards[cards.Count - 1]; cards.RemoveAt(cards.Count - 1); return c; }
        /// <summary>联机时客人那边的牌堆：只知道还有几张，不知道是什么。</summary>
        public static readonly CardItem Blank = new CardItem(0, default);
        public void Resize(int count) { while (cards.Count > count) cards.RemoveAt(cards.Count - 1); while (cards.Count < count) cards.Add(Blank); }
        /// <summary>还回来的牌塞到最底下。</summary>
        public void Return(CardItem c) { c.Stamped = false; cards.Insert(0, c); }
    }
}
