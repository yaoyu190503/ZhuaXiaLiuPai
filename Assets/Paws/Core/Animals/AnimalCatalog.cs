using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>
    /// 二十只动物的资料。编号按《分阶段开发指令》附录第 8 页的顺序，Id 永久不变。
    /// 头形、耳朵、口鼻填的是零件名，对应 Characters/HeadParts.cs 里的零件库；名字写错会在生成时报错。
    /// </summary>
    public static class AnimalCatalog
    {
        static readonly List<AnimalRecord> all = new List<AnimalRecord>
        {
            //   编号 Id          名字    特征                 头形      耳朵       口鼻       毛色       浅毛       深色花纹   手掌       衣服       围巾      平常穿的   头形做好了
            Make( 1, "otter",    "水獭", "圆耳、短胡须",      "wide",   "round",   "short",  "#7A5238", "#E2C6A2", "#2E1D18", "#5A3A28", "#2F4C7A", "#D9A441", "overalls", true),
            Make( 2, "fox",      "赤狐", "尖耳、长口鼻",      "wedge",  "pointed", "long",   "#DD6B2F", "#FBE9D2", "#2B2430", "#2B2430", "#38746A", "#A73535", "vest", true),
            Make( 3, "raccoon",  "浣熊", "黑眼圈",            "wedge",  "cat",     "medium", "#9AA0AA", "#E9E6E0", "#35313D", "#3E3A47", "#7A3E6E", "#E0B13C", "stripe", true),
            Make( 4, "cat",      "橘猫", "断眉",              "round",  "cat",     "button", "#F2A23A", "#FFF0D8", "#B2521A", "#F2A23A", "#3D4F8F", "#4FA36B", "tee", true),
            Make( 5, "badger",   "獾",   "额头白纹",          "wedge",  "small",   "medium", "#4A4248", "#F1E6D0", "#1F1B22", "#2E272B", "#8A5A2E", "#5FA3B5", "overalls", true),
            Make( 6, "shiba",    "柴犬", "卷眉",              "broad",  "cat",     "medium", "#D9A05B", "#FFF3DF", "#6B3E1E", "#FFF3DF", "#233F5C", "#E0483A", "tee", true),
            Make( 7, "beaver",   "河狸", "大门牙",            "broad",  "small",   "short",  "#8C4A2E", "#D9B48A", "#3A2017", "#4F3325", "#C98A2B", "#EFE2C0", "overalls", true),
            Make( 8, "rabbit",   "兔子", "折耳",              "round",  "lop",     "button", "#F4EEE2", "#FFFFFF", "#8E7F86", "#F4EEE2", "#C4607A", "#5B7FC4", "overtee", true),
            Make( 9, "capybara", "水豚", "方鼻",              "block",  "small",   "block",  "#A8835A", "#C9A97E", "#4B3626", "#6B4E38", "#5C7A3E", "#E88F3A", "aloha", true),
            Make(10, "hedgehog", "刺猬", "刺冠",              "round",  "small",   "medium", "#E6CBA3", "#F7E8CF", "#5B463C", "#D9B48C", "#6C4A8C", "#8FC7A0", "overalls", true),
            Make(11, "bear",     "棕熊", "小圆耳",            "broad",  "small",   "short",  "#A2632F", "#D9A871", "#4A2B1C", "#7E4A22", "#2E5E3E", "#E9D8B0", "overtee", true),
            Make(12, "wolf",     "狼",   "斜眉",              "wedge",  "pointed", "long",   "#6F7A8C", "#D9DDE3", "#2A2F3A", "#4A5261", "#43333A", "#C8452F", "vest", true),
            Make(13, "goat",     "山羊", "短角",              "slim",   "side",    "medium", "#D3C6AE", "#F8F2E4", "#6B5A48", "#5C4A3C", "#4C6E8F", "#B8862E", "vest", true),
            Make(14, "pig",      "猪",   "圆鼻",              "broad",  "folded",  "snout",  "#F2A9A6", "#FAD0C8", "#A8504F", "#D98482", "#E5BE46", "#3F7F7A", "aloha", true),
            Make(15, "ferret",   "雪貂", "细长脸",            "slim",   "small",   "button", "#EAD9B5", "#FFF8E8", "#4A3428", "#4A3428", "#A23B4E", "#6FB0D0", "stripe", true),
            Make(16, "panda",    "熊猫", "黑耳、黑眼圈",      "broad",  "round",   "short",  "#F5F2EC", "#FFFFFF", "#24212B", "#2C2833", "#3F8F5F", "#E07A3A", "overalls", true),
            Make(17, "lynx",     "猞猁", "耳尖一簇毛",        "wedge",  "tufted",  "button", "#BFA383", "#F3E9DA", "#3A2E2A", "#D8C4A6", "#2B5F78", "#8E4FA0", "tee", true),
            Make(18, "sloth",    "树懒", "垂眼",              "round",  "none",    "button", "#8F8A6A", "#E3D8B8", "#4E4030", "#6F6A50", "#D77A4A", "#3E6E8E", "tee", true),
            Make(19, "sheep",    "绵羊", "一头卷毛",          "slim",   "side",    "medium", "#665660", "#EFE6D6", "#2B232B", "#3B3340", "#6E9AC8", "#C95A86", "overalls", true),
            Make(20, "frog",     "蛙",   "凸眼、大嘴",        "flat",   "none",    "wide",   "#6FAE4A", "#DDE8A0", "#2F5A2A", "#5C9A3E", "#B5793A", "#D94F6A", "overtee", true),
        };

        static AnimalRecord Make(int n, string id, string name, string trait, string head, string ears, string muzzle, string fur, string light, string accent, string paw, string cloth, string scarf, string outfit, bool ready = false) =>
            new AnimalRecord { Number = n, Id = id, ZhName = name, Marks = trait, Head = head, Ears = ears, Muzzle = muzzle, Fur = fur, FurLight = light, Accent = accent, Paw = paw, Cloth = cloth, Scarf = scarf, Outfit = outfit, ModelReady = ready };

        /// <summary>酒店的员工：不在选动物的名单里，玩家当不了。21 号是二十一点的庄家。</summary>
        static readonly List<AnimalRecord> staff = new List<AnimalRecord>
        {
            Make(21, Dealer, "大象", "长鼻子、大耳朵", "broad", "side", "short", "#8D93A3", "#B4B6C2", "#5F6474", "#838A9B", "#6E2433", "#C9A045", "dealer", true),
        };
        public const string Dealer = "elephant";
        public static IReadOnlyList<AnimalRecord> Staff => staff;

        public static IReadOnlyList<AnimalRecord> All => all;
        public static AnimalRecord Find(string id) { foreach (var a in all) if (a.Id == id) return a; foreach (var a in staff) if (a.Id == id) return a; return all[0]; }
        /// <summary>玩家能选的。别人发来不认识的、或者员工的编号，都当成第一只。</summary>
        public static string Playable(string id) { foreach (var a in all) if (a.Id == id) return id; return all[0].Id; }
    }
}
