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
        /// <summary>从插口接进来的小游戏才有。</summary>
        public readonly PartyRules Rules;
        public GameItem(string id, string name, string hint, int min, int max, bool ready) { Id = id; Name = name; Hint = hint; Min = min; Max = max; Ready = ready; }
        public GameItem(PartyRules r) : this(r.Id, r.Name, r.Hint, r.Min, r.Max, true) => Rules = r;
    }

    /// <summary>这栋楼里都有什么游戏：自带的，加上从插口接进来的（见 PartyGames）。编号会在联机时传，定了就别改。</summary>
    public static class GameCatalog
    {
        public const string Paws = "paws", Holdem = "holdem", Blackjack = "blackjack";
        static readonly GameItem[] own =
        {
            new GameItem(Paws, /*zh*/"爪下留牌", /*zh*/"偷偷丢牌，小心警长", 4, 6, true),
            new GameItem(Holdem, /*zh*/"德州扑克", /*zh*/"看牌、下注、比大小", 2, 6, false),
            new GameItem(Blackjack, /*zh*/"二十一点", /*zh*/"大家一起对庄家", 1, 6, true),
        };
        static IReadOnlyList<GameItem> all; static IReadOnlyList<PartyRules> from;
        /// <summary>接进来的和“还在筹备”的那张桌子编号一样，就坐到那张桌子上；别的往后排。</summary>
        public static IReadOnlyList<GameItem> All
        {
            get { var plugged = PartyGames.All; if (all != null && from == plugged) return all; from = plugged; return all = own.Select(o => plugged.FirstOrDefault(p => p.Id == o.Id) is PartyRules r ? new GameItem(r) : o).Concat(plugged.Where(p => own.All(o => o.Id != p.Id)).Select(p => new GameItem(p))).ToArray(); }
        }
        public static GameItem Find(string id) => All.FirstOrDefault(g => g.Id == id) ?? All[0];
    }
}
