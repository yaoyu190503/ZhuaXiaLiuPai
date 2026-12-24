using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>动物组负责。先放赤狐和水獭两条占位，动物组补满 20 条。</summary>
    public static class AnimalCatalog
    {
        static readonly List<AnimalRecord> all = new List<AnimalRecord>
        {
            new AnimalRecord { Number = 1, Id = "otter", DisplayName = "水獭", Trait = "圆耳、短胡须", Head = "round", Ears = "round", Muzzle = "short", Fur = "#7A5238", FurLight = "#E2C6A2", Accent = "#2B2430", Paw = "#5A3A28", Cloth = "#2F4C7A", Scarf = "#D9A441", ModelReady = true },
            new AnimalRecord { Number = 2, Id = "fox", DisplayName = "赤狐", Trait = "尖耳、长口鼻", Head = "wedge", Ears = "pointed", Muzzle = "long", Fur = "#DD6B2F", FurLight = "#FBE9D2", Accent = "#2B2430", Paw = "#2B2430", Cloth = "#38746A", Scarf = "#A73535", ModelReady = true },
        };
        public static IReadOnlyList<AnimalRecord> All => all;
        public static AnimalRecord Find(string id) { foreach (var a in all) if (a.Id == id) return a; return all[0]; }
    }
}
