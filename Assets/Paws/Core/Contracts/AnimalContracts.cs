namespace Paws.Core
{
    /// <summary>一只动物的资料。Id 永久不变，存档和联机都用它。颜色写成 #RRGGBB。</summary>
    public sealed class AnimalRecord
    {
        public int Number; public string Id = "", DisplayName = "", Trait = "";
        public string Head = "", Ears = "", Muzzle = "";
        public string Fur = "#C8743A", FurLight = "#F4E3C8", Accent = "#2B2430", Paw = "#2B2430", Cloth = "#38746A", Scarf = "#A73535";
        /// <summary>true 表示头形已经做好，可以在选角色页里选。</summary>
        public bool ModelReady;
        public AnimalRecord Clone() => (AnimalRecord)MemberwiseClone();
    }
}
