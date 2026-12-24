using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Paws.Core
{
    /// <summary>牌桌上的消息走哪条路。房主那头连着每位客人，客人那头只连着房主。没联机时没有它。</summary>
    public interface ITableWire
    {
        bool IsHost { get; }
        /// <summary>到房主来回多少毫秒，房主自己是 0。</summary>
        int Ping { get; }
        /// <summary>房主：发给哪个座位。客人：seat 随便填，都是发给房主。</summary>
        void Send(int seat, TableMsg kind, WireWriter body);
        /// <summary>收到一条：哪个座位发的（客人那头是 -1）、什么、内容。</summary>
        event Action<int, TableMsg, WireReader> Got;
        /// <summary>房主：已经摆好牌桌、可以收消息的座位。</summary>
        IReadOnlyCollection<int> Here { get; }
        event Action<int> Arrived;
        /// <summary>房主：这个座位的人断开了或走了。</summary>
        event Action<int> Left;
        /// <summary>客人：我的牌桌摆好了，开始发给我吧。</summary>
        void Ready();
        /// <summary>客人：房主已经收了这一局。</summary>
        bool Ended { get; }

        /// <summary>语音的小包，尽量走不怕丢的快路。房主会转给其他人。</summary>
        void SendVoice(byte[] packet, int length);
        event Action<byte[], int> Voice;
        /// <summary>把这一帧攒的发出去。</summary>
        void Flush();
    }

    public enum TableMsg { Hands = 100, Ask = 101, Pose = 102, Seat = 110, Round = 111, Sheriff = 112, Poses = 113, Forget = 114 }

    /// <summary>
    /// 发好的牌。房主那份什么都知道；发给客人的那份只有自己的牌面，别人的牌和牌堆都只有编号或张数。
    /// </summary>
    public sealed class TableDeal
    {
        public readonly SortedDictionary<int, List<CardItem>> Hands = new SortedDictionary<int, List<CardItem>>();
        public List<CardItem> Pile = new List<CardItem>();
        /// <summary>客人那份才有。</summary>
        public CardBook Book;

        /// <summary>
        /// 洗牌、重新编号、发牌。用系统的随机数，不用种子：种子要是能猜出来，整副牌就都露了。
        /// </summary>
        public static TableDeal Shuffle(int seats)
        {
            var faces = new List<CardFace>(); foreach (var c in CardCatalog.BuildDeck()) faces.Add(c.Face); Mess(faces); var ids = new List<int>(); for (int i = 0; i < faces.Count; i++) ids.Add(i + 1); Mess(ids);
            var d = new TableDeal(); int at = 0; CardItem Next() { var c = new CardItem(ids[at], faces[at]); at++; return c; }
            for (int s = 0; s < seats; s++) { var hand = d.Hands[s] = new List<CardItem>(); for (int i = 0; i < HandTiming.StartingCards; i++) hand.Add(Next()); }
            while (at < faces.Count) d.Pile.Add(Next()); return d;
        }
        static void Mess<T>(List<T> list) { for (int i = list.Count - 1; i > 0; i--) { int j = Below(i + 1); (list[i], list[j]) = (list[j], list[i]); } }
        public static int Below(int n) { using (var r = RandomNumberGenerator.Create()) { var b = new byte[4]; r.GetBytes(b); return (int)(BitConverter.ToUInt32(b, 0) % (uint)n); } }

        /// <summary>写给 seat 那位看的。</summary>
        public void Write(WireWriter w, int seat) { w.Byte(Hands.Count); foreach (var h in Hands) w.Byte(h.Key).Ids(h.Value, h.Key == seat); w.Byte(Pile.Count); }
        public static TableDeal Read(WireReader r, int seat)
        {
            var d = new TableDeal { Book = new CardBook() }; int n = r.Byte(); if (n < 2 || n > RoomState.MaxPlayers) throw new WireException("人数不对");
            for (int i = 0; i < n; i++) { int s = r.Byte(); var list = d.Hands[s] = new List<CardItem>(); d.Book.Read(r, s == seat, list); }
            int left = r.Byte(); for (int i = 0; i < left; i++) d.Pile.Add(DrawPile.Blank); return d;
        }
    }
}
