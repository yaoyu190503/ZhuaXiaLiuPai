using System;
using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>坐在桌边的一位。</summary>
    [Serializable]
    public sealed class SeatPlayer
    {
        public int Seat; public string Name = ""; public string AnimalId = ""; public bool IsLocal; public bool IsHost;
        /// <summary>自定义的打扮，不打扮就是空的。</summary>
        public AnimalLook Look = new AnimalLook();
        /// <summary>开局时补空位的电脑；联机时是哪一条连接进来的，房主自己是 0。</summary>
        public bool Bot; public int Peer;
        /// <summary>手边有多少筹码，欠酒店多少。进大堂时每人一样多，在这个房间里一整晚都算数。</summary>
        public int Chips = Core.Chips.Start, Debt;
        /// <summary>真正值多少：筹码减去欠账。比输赢看它。</summary>
        public int Worth => Chips - Debt;
        public SeatPlayer Clone() { var p = (SeatPlayer)MemberwiseClone(); p.Look = AnimalLook.Clean(Look); return p; }
    }

    /// <summary>流程组写好、牌桌读取的开局信息。没有经过菜单直接打开牌桌时，用 Default()。</summary>
    [Serializable]
    public sealed class TableSession
    {
        public int SeatCount = 4; public int LocalSeat = 0; public int Seed = 20261224;
        public List<SeatPlayer> Players = new List<SeatPlayer>();
        /// <summary>接进来的小游戏的编号；空的是爪下留牌。</summary>
        public string Game = "";
        /// <summary>在哪里打，见 PlaceCatalog。开局时已经定好，不会是“随机”。</summary>
        public string Place = "";
        /// <summary>谁先当警长，-1 是本人。</summary>
        public int SheriffSeat = -1;
        /// <summary>抓对以后警徽交给被抓的人。</summary>
        public bool PassBadge = true;
        /// <summary>警长指错罚摸几张，0 是不罚。</summary>
        public int FineCards = 1;
        /// <summary>
        /// 正式的一局：先抽身份，警长先出，顺时针轮流，数字要挨着，先出完的赢。从菜单和房间开的都是。
        /// 关着时是动作练习：谁都能随时出牌，没有胜负。检查脚本和截图用它。
        /// </summary>
        public bool FullRound;

        /// <summary>打完算筹码：谁赢了、别人各剩几张。只有房主那边有；客人等着看结果，没开房间的练习不算。</summary>
        [NonSerialized] public Func<int, List<(int Seat, int Cards)>, RoundBill> Settle;

        // ---- 联机时才有，由 NetRoomService 填 ----
        /// <summary>和其他人通消息的路。null 是没联机。</summary>
        [NonSerialized] public ITableWire Wire;
        /// <summary>已经发好的牌。没有就按 Seed 洗。</summary>
        [NonSerialized] public TableDeal Deal;
        public bool Online => Wire != null;
        /// <summary>这台电脑是客人：规则不自己算，照房主说的演。</summary>
        public bool Follows => Wire != null && !Wire.IsHost;

        public static TableSession Current;   // 流程组在进入牌桌前赋值
        /// <summary>牌桌结束一局时触发，流程组接住后切到结算页。</summary>
        public static Action<TableResult> Finished;

        public static TableSession Default(int seats = 4, int localSeat = 0)
        {
            var s = new TableSession { SeatCount = seats, LocalSeat = localSeat };
            string[] animals = { "fox", "otter", "cat", "panda", "frog", "goat" };
            for (int i = 0; i < seats; i++)
                s.Players.Add(new SeatPlayer { Seat = i, Name = i == localSeat ? Lang.T("我") : Lang.F("座位{0}", i + 1), AnimalId = animals[i], IsLocal = i == localSeat, IsHost = i == 0 });
            return s;
        }
    }

    /// <summary>一局的结果，给结算页看。</summary>
    [Serializable]
    public sealed class TableResult
    {
        public int Played, Hidden, Remaining, Smokes, EmptyActs, CaughtRight, CaughtWrong; public float Seconds;
        /// <summary>谁先出完。空的是没打完就收了。</summary>
        public string Winner = ""; public bool Won;
        /// <summary>这一局算不算筹码；算的话，自己多了多少，少了就是负的。</summary>
        public bool Counted; public int Net;
    }

    /// <summary>场景名。</summary>
    public static class PawsScenes { public const string Boot = "Boot", Table = "Table", HandsLab = "HandsLab", Hall = "Hall", Party = "Party"; }
}
