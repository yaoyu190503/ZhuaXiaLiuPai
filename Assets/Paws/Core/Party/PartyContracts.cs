using System;
using System.Collections.Generic;

namespace Paws.Core
{
    // 小游戏的插口，规则这一半。画面那一半在 Shared/PartyContracts.cs。
    // 一个小游戏放在 Assets/Paws/Games/<英文名>/，里面有一个 PartyRules 和一个 PartyMaker，启动时自己会被找到，不用去哪里登记。
    // 联机、筹码记账、电脑补位、Esc 菜单、语音、积分板、打完的名次和回大堂，全由插口管，小游戏不用做。照着 Games/Sample 写。

    /// <summary>小游戏的桌面：现在是什么局面。画面和电脑补位只看它，不看裁判。</summary>
    public interface IPartyTable
    {
        /// <summary>写给 viewer（SeatPlayer.Peer）看的那一份。他不该知道的不写，只写“有一张扣着的牌”。</summary>
        void Write(WireWriter w, int viewer);
        /// <summary>
        /// 这个人推上桌、还没分输赢的筹码。积分板把它也算作他的，免得一押注就像输了。
        /// 所有人的加起来，正好是桌上的全部筹码；中途走掉的人留下的也照算。用不到筹码就一直是 0。
        /// </summary>
        int OnTable(int peer);
        /// <summary>这一步还剩几秒，不限时就是 0。裁判往下数；插口会替你发给大家、替客人接着往下数，Write 里不用写它，画面照着显示就行。</summary>
        float Left { get; set; }
    }

    /// <summary>
    /// 小游戏的裁判。联机时只在房主的电脑上跑。
    /// 筹码直接改名单里那几位的 Chips，插口会照着更新真的那一份；Debt 只能看。真人之间、真人和电脑之间，加起来一个都不能多、不能少。
    /// </summary>
    public interface IPartyGame
    {
        IPartyTable Table { get; }
        /// <summary>桌面每变一次就加一，插口看它决定要不要重发。</summary>
        int Changes { get; }
        /// <summary>打完了。先让大家看清最后的结果，过几秒再变 true；桌上不能还剩着筹码。</summary>
        bool Over { get; }
        /// <summary>要告诉大家的一句：中文原句（标上 /*zh*/，翻译写在 Words 里）和要填进 {0} 的名字。</summary>
        event Action<string, string> Said;
        /// <summary>有人要做一件事。不合规矩就返回 false，什么都不变。编号和数目是别人的电脑发来的，什么怪数都可能有。</summary>
        bool Do(int peer, int act, int n = 0);
        /// <summary>有人走了或断线。押下去的留在桌上，没押的他带走；别人照样能打完。</summary>
        void Leave(int peer);
        /// <summary>房主提前收桌：没分输赢的都退回去，桌上清空。</summary>
        void Close();
        /// <summary>每帧叫一次，倒计时都在这里。谁都不按，也要能靠它打完。</summary>
        void Tick(float dt);
    }

    /// <summary>一个小游戏的规则和介绍。写一个不带参数的子类就行。</summary>
    public abstract class PartyRules
    {
        /// <summary>编号，小写英文字母和数字，定了就别改。“德州扑克”的编号已经留好了，是 holdem。</summary>
        public abstract string Id { get; }
        /// <summary>名字和一句话介绍，写中文原句（标上 /*zh*/），翻译写在 Words 里。</summary>
        public abstract string Name { get; }
        public abstract string Hint { get; }
        /// <summary>几个人能玩，电脑也算。2 到 6 之间。</summary>
        public abstract int Min { get; }
        public abstract int Max { get; }
        /// <summary>规矩或者 Write 的格式改过就加一。两边不一样的不能一起玩。</summary>
        public virtual int Version => 1;
        /// <summary>用不用筹码。用的话，打完由插口亮出名次：谁多了、谁少了。</summary>
        public virtual bool UsesChips => true;
        /// <summary>是不是和酒店结账（像二十一点那样大家对庄家）。只有这种，真人和电脑手里的总数才会变。</summary>
        public virtual bool WithHouse => false;
        /// <summary>要不要让玩家挑地方（雨夜餐馆、夜行列车……）。自己搭房间的就填 false。</summary>
        public virtual bool UsesPlace => true;
        /// <summary>用自己画的牌就交出来，见 CardSheet。null 是用扑克牌。</summary>
        public virtual CardSheet Cards => null;
        /// <summary>只给检查和学习用的样品，玩家看不到。</summary>
        public virtual bool Sample => false;
        /// <summary>怎么玩，三到五句，每句不超过 34 个字。挑游戏那一页和 Esc 菜单里都会显示。</summary>
        public abstract IReadOnlyList<string> Guide { get; }
        /// <summary>这个游戏自己的句子：中文原句、英语、德语。代码里照样用 Lang.T、Lang.F 取。公共的表里已经有的句子不用再写。</summary>
        public abstract IEnumerable<(string Zh, string En, string De)> Words { get; }

        /// <summary>开一局。people 按座位排好，每人的 Peer 都不一样；below(n) 给 0 到 n-1 的随机数，别用别的随机。</summary>
        public abstract IPartyGame NewGame(IReadOnlyList<SeatPlayer> people, Func<int, int> below);
        /// <summary>把 Write 写的读回来。数目不对就抛 WireException。</summary>
        public abstract IPartyTable Read(WireReader r);
        /// <summary>电脑补位怎么想。只给它看它自己那一份桌面；现在不该它动就返回 null。</summary>
        public abstract (int Act, int N)? Think(IPartyTable table, int me);
    }
}
