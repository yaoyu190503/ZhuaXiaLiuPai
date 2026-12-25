using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    /// <summary>牌桌摆在哪里。编号存在设置里、也在联机时传，定了就别改；加新地方往后加，样子在 World 的 PlaceStyle。</summary>
    public static class PlaceCatalog
    {
        public const string Diner = "diner", Train = "train", Terrace = "terrace", Hotel = "hotel", Random = "random";
        /// <summary>真正的地方，不含“随机”。</summary>
        public static readonly IReadOnlyList<LookItem> All = new[] { new LookItem(Diner, /*zh*/"雨夜餐馆"), new LookItem(Train, /*zh*/"夜行列车"), new LookItem(Terrace, /*zh*/"海边露台"), new LookItem(Hotel, /*zh*/"老酒店大厅") };
        /// <summary>开桌时能选的，最后一个是随机。</summary>
        public static readonly IReadOnlyList<LookItem> Choices = All.Concat(new[] { new LookItem(Random, /*zh*/"随机一处") }).ToArray();

        /// <summary>不认识的都当成雨夜餐馆。</summary>
        public static string Clean(string id) => Choices.Any(p => p.Id == id) ? id : Diner;
        public static string NameOf(string id) => Choices.First(p => p.Id == Clean(id)).Name;
        /// <summary>开局那一刻定下来：随机的在这里抽，别的原样。</summary>
        public static string Settle(string id, int seed) { id = Clean(id); return id != Random ? id : All[(int)((uint)(seed * 2654435761L >> 7) % All.Count)].Id; }
    }
}
