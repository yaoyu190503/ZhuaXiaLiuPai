using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    /// <summary>大堂里能选的一种桌上游戏。</summary>
    public sealed class GameItem
    {
        public readonly string Id, Name, Hint; public readonly int Min, Max;
        /// <summary>能玩了吗。还在筹备的只摆桌子、写说明，不能开局。</summary>
        public readonly bool Ready;
        public GameItem(string id, string name, string hint, int min, int max, bool ready) { Id = id; Name = name; Hint = hint; Min = min; Max = max; Ready = ready; }
    }

    /// <summary>这栋楼里都有什么游戏。编号会在联机时传，定了就别改；加新游戏往后加。</summary>
    public static class GameCatalog
    {
        public const string Paws = "paws", Holdem = "holdem", Blackjack = "blackjack";
        public static readonly IReadOnlyList<GameItem> All = new[]
        {
            new GameItem(Paws, /*zh*/"爪下留牌", /*zh*/"偷偷丢牌，小心警长", 4, 6, true),
            new GameItem(Holdem, /*zh*/"德州扑克", /*zh*/"看牌、下注、比大小", 2, 6, false),
            new GameItem(Blackjack, /*zh*/"二十一点", /*zh*/"大家一起对庄家", 1, 6, false),
        };
        public static GameItem Find(string id) => All.FirstOrDefault(g => g.Id == id) ?? All[0];
    }
}
