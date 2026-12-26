using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    /// <summary>
    /// 一局爪下留牌打完的账：没出完的人，手里每剩一张牌就付给赢家 100 筹码，不够就有多少付多少。
    /// 电脑和中途走了的人由酒店替他付；赢的是电脑，筹码就归酒店。房主算好，每台电脑看到同一份。
    /// </summary>
    public sealed class RoundBill
    {
        public sealed class Line
        {
            /// <summary>几号座，剩几张，实际付了多少。</summary>
            public int Seat, Cards, Paid;
            /// <summary>这一份是酒店出的。</summary>
            public bool Hotel;
            public int Due => Cards * Chips.PerCard;
            public bool Short => Paid < Due;
        }
        /// <summary>赢的是电脑，或者赢的人已经走了：钱归酒店。</summary>
        public bool ToHotel;
        public readonly List<Line> Lines = new List<Line>();
        /// <summary>赢家一共收到多少。</summary>
        public int Total => Lines.Sum(l => l.Paid);
        public Line Of(int seat) => Lines.FirstOrDefault(l => l.Seat == seat);
        /// <summary>这个座位上的人这一局筹码多了多少，少了就是负的。</summary>
        public int NetOf(int seat) { var l = Of(seat); return l == null ? ToHotel ? 0 : Total : l.Hotel ? 0 : -l.Paid; }

        public void Write(WireWriter w) { w.Bool(ToHotel).Byte(Lines.Count); foreach (var l in Lines) w.Byte(l.Seat).Byte(l.Cards).Int(l.Paid).Bool(l.Hotel); }
        public static RoundBill Read(WireReader r) { var b = new RoundBill { ToHotel = r.Bool() }; for (int i = r.Pick(RoomState.MaxPlayers); i > 0; i--) b.Lines.Add(new Line { Seat = r.Byte(), Cards = r.Byte(), Paid = r.Int(), Hotel = r.Bool() }); return b; }
    }
}
