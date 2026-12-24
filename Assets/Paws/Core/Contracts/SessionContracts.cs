using System;
using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>坐在桌边的一位。</summary>
    [Serializable]
    public sealed class SeatPlayer
    {
        public int Seat; public string Name = ""; public string AnimalId = ""; public bool IsLocal; public bool IsHost; public bool Ready;
        /// <summary>自定义的打扮，不打扮就是空的。</summary>
        public AnimalLook Look = new AnimalLook();
        public SeatPlayer Clone() { var p = (SeatPlayer)MemberwiseClone(); p.Look = AnimalLook.Clean(Look); return p; }
    }

    /// <summary>流程组写好、牌桌读取的开局信息。没有经过菜单直接打开牌桌时，用 Default()。</summary>
    [Serializable]
    public sealed class TableSession
    {
        public int SeatCount = 4; public int LocalSeat = 0; public int Seed = 20261224;
        public List<SeatPlayer> Players = new List<SeatPlayer>();
        /// <summary>谁先当警长，-1 是本人。</summary>
        public int SheriffSeat = -1;
        /// <summary>抓对以后警徽交给被抓的人。</summary>
        public bool PassBadge = true;
        /// <summary>警长指错罚摸几张，0 是不罚。</summary>
        public int FineCards = 1;

        public static TableSession Current;   // 流程组在进入牌桌前赋值
        /// <summary>牌桌结束一局时触发，流程组接住后切到结算页。</summary>
        public static Action<TableResult> Finished;

        public static TableSession Default(int seats = 4, int localSeat = 0)
        {
            var s = new TableSession { SeatCount = seats, LocalSeat = localSeat };
            string[] animals = { "fox", "otter", "cat", "panda", "frog", "goat" };
            for (int i = 0; i < seats; i++)
                s.Players.Add(new SeatPlayer { Seat = i, Name = i == localSeat ? "我" : "座位" + (i + 1), AnimalId = animals[i], IsLocal = i == localSeat, IsHost = i == 0, Ready = true });
            return s;
        }
    }

    /// <summary>这一版没有胜负规则，结算页只展示练习数据。</summary>
    [Serializable]
    public sealed class TableResult { public int Played, Hidden, Remaining, Smokes, EmptyActs, CaughtRight, CaughtWrong; public float Seconds; }

    /// <summary>场景名。</summary>
    public static class PawsScenes { public const string Boot = "Boot", Table = "Table", HandsLab = "HandsLab"; }
}
