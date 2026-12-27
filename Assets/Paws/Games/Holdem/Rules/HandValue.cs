using System.Collections.Generic;
using Paws.Core;

namespace Paws.Games.Holdem
{
    // 高四位是牌型，随后五个四位数依次比关键点数和踢脚。花色不参与破平。
    public static class HandValue
    {
        public static int High(int c) => Poker.Rank(c) == 0 ? 14 : Poker.Rank(c) + 1;
        public static int Kind(int score) => score >> 20;

        static int Straight(int mask)
        {
            if ((mask & (1 << 14)) != 0) mask |= 2;
            for (int h = 14; h >= 5; h--)
                if (((mask >> (h - 4)) & 31) == 31) return h;
            return 0;
        }

        static int Top(int mask, int count)
        {
            int v = 0;
            for (int i = 14; i >= 2 && count > 0; i--)
                if ((mask & (1 << i)) != 0) { v = (v << 4) + i; count--; }
            return v;
        }

        public static int Score(int a, int b, IReadOnlyList<int> board)
        {
            int ranks = 0, pairs = 0, trips = 0, quads = 0;
            var suits = new int[4];
            for (int i = -2; i < board.Count; i++)
            {
                int card = i == -2 ? a : i == -1 ? b : board[i];
                int bit = 1 << High(card);
                quads |= trips & bit;
                trips |= pairs & bit;
                pairs |= ranks & bit;
                ranks |= bit;
                suits[Poker.Suit(card)] |= bit;
            }

            int flush = 0;
            foreach (int suit in suits)
            {
                int five = Top(suit, 5);
                if (five < 65536) continue;
                int sf = Straight(suit);
                if (sf > 0) return (8 << 20) + sf;
                flush = five;
            }
            if (quads != 0) return (7 << 20) + Top(quads, 1) * 16 + Top(ranks ^ quads, 1);
            int three = Top(trips, 1), rest = pairs & ~(1 << three);
            if (three > 0 && rest != 0) return (6 << 20) + three * 16 + Top(rest, 1);
            if (flush > 0) return (5 << 20) + flush;
            int straight = Straight(ranks);
            if (straight > 0) return (4 << 20) + straight;
            if (three > 0) return (3 << 20) + three * 256 + Top(ranks ^ trips, 2);
            int p = Top(pairs, 2);
            if (p > 15)
            {
                int kick = ranks & ~(1 << (p >> 4)) & ~(1 << (p & 15));
                return (2 << 20) + p * 16 + Top(kick, 1);
            }
            if (p > 0) return (1 << 20) + p * 4096 + Top(ranks ^ pairs, 3);
            return Top(ranks, 5);
        }
    }
}
