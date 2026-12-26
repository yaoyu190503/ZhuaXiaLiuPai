using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Tests.Core
{
    /// <summary>整晚同一份筹码：打完爪下留牌按剩牌付给赢家，朋友之间能送，酒店只借一次。</summary>
    public class ChipsTests
    {
        static RoomState Room(params int[] chips) { var r = new RoomState { SeatCount = 6, Phase = RoomPhase.InGame }; for (int i = 0; i < chips.Length; i++) r.Players.Add(new SeatPlayer { Seat = i, Peer = i, Name = "P" + i, Chips = chips[i], IsHost = i == 0, IsLocal = i == 0 }); return r; }
        static int Sum(RoomState r) => r.Players.Sum(p => p.Chips);
        static (int, int)[] Left(params int[] cards) => cards.Select((c, i) => (i, c)).ToArray();

        /// <summary>制作人举的例子：剩 7 张付 700，剩 2 张付 200。</summary>
        [Test] public void Loser_PaysHundredPerCard()
        {
            var r = Room(10000, 10000, 10000, 10000); var b = r.PayUp(1, Left(7, 0, 2, 5)); CollectionAssert.AreEqual(new[] { 9300, 11400, 9800, 9500 }, r.Players.Select(p => p.Chips)); Assert.AreEqual(1400, b.Total); Assert.IsFalse(b.ToHotel); Assert.AreEqual(40000, Sum(r), "一个子儿不多，一个子儿不少");
            CollectionAssert.AreEqual(new[] { -700, 1400, -200, -500 }, Enumerable.Range(0, 4).Select(b.NetOf)); Assert.AreEqual(7, b.Of(0).Cards); Assert.IsNull(b.Of(1)); Assert.IsTrue(b.Lines.All(l => !l.Hotel && !l.Short));
        }
        [Test] public void NotEnough_PaysWhatIsLeft_NoLoan()
        {
            var r = Room(300, 1000, 0); var b = r.PayUp(1, Left(7, 0, 4)); CollectionAssert.AreEqual(new[] { 0, 1300, 0 }, r.Players.Select(p => p.Chips)); Assert.IsTrue(r.Players.All(p => p.Debt == 0), "打爪下留牌不会替他借钱"); Assert.IsTrue(b.Of(0).Short && b.Of(2).Short); Assert.AreEqual((300, 700), (b.Of(0).Paid, b.Of(0).Due)); Assert.AreEqual(0, b.Of(2).Paid);
        }
        /// <summary>电脑输了酒店替它付，电脑赢了钱归酒店。电脑的 Peer 也是 0，不能算到房主头上。</summary>
        [Test] public void Bots_AreOnTheHotel()
        {
            var r = Room(10000, 10000); var b = r.PayUp(1, Left(3, 0, 6, 8)); CollectionAssert.AreEqual(new[] { 9700, 11700 }, r.Players.Select(p => p.Chips)); Assert.IsTrue(b.Of(2).Hotel && b.Of(3).Hotel && !b.Of(0).Hotel); Assert.AreEqual(0, b.NetOf(2));
            r = Room(10000, 10000); b = r.PayUp(2, Left(3, 4, 0, 8)); Assert.IsTrue(b.ToHotel); CollectionAssert.AreEqual(new[] { 9700, 9600 }, r.Players.Select(p => p.Chips)); Assert.AreEqual(0, b.NetOf(2));
        }
        /// <summary>赢家自己也在名单里时，不能自己付给自己。</summary>
        [Test] public void Winner_NeverPaysHimself() { var r = Room(500, 500); var b = r.PayUp(0, Left(9, 2)); Assert.AreEqual(700, r.Players[0].Chips); Assert.AreEqual(1, b.Lines.Count); }
        [Test] public void Bill_SurvivesTheWire()
        {
            var b = Room(300, 1000, 0).PayUp(1, Left(7, 0, 4, 9)); var w = new WireWriter(); b.Write(w); var r = new WireReader(w.ToArray()); var c = RoundBill.Read(r); Assert.AreEqual(0, r.Left); Assert.AreEqual(b.ToHotel, c.ToHotel); CollectionAssert.AreEqual(b.Lines.Select(l => (l.Seat, l.Cards, l.Paid, l.Hotel)), c.Lines.Select(l => (l.Seat, l.Cards, l.Paid, l.Hotel)));
        }

        // ---- 送筹码 ----
        [Test] public void Give_MovesChips_AndRefusesNonsense()
        {
            var r = Room(1000, 50); r.Phase = RoomPhase.Lobby; var me = r.Players[0]; Assert.IsTrue(r.Give(me, 1, 400, 0).Ok); Assert.AreEqual((600, 450), (me.Chips, r.Players[1].Chips)); int all = Sum(r);
            foreach (var (to, n, held, why) in new[] { (1, 0, 0, RoomError.ChipsShort), (1, -500, 0, RoomError.ChipsShort), (1, int.MinValue, 0, RoomError.ChipsShort), (1, 601, 0, RoomError.ChipsShort), (1, int.MaxValue, 0, RoomError.ChipsShort), (1, 200, 500, RoomError.ChipsShort), (0, 100, 0, RoomError.PlayerGone), (7, 100, 0, RoomError.PlayerGone) }) { Assert.AreEqual(why, r.Give(me, to, n, held).Error, to + " " + n); Assert.AreEqual((600, 450), (me.Chips, r.Players[1].Chips)); }
            Assert.IsTrue(r.Give(me, 1, 600, 0).Ok, "全送出去也行"); Assert.AreEqual(all, Sum(r)); Assert.AreEqual(RoomError.NotInRoom, r.Give(null, 1, 100, 0).Error); r.Phase = RoomPhase.InGame; Assert.AreEqual(RoomError.WrongPhase, r.Give(r.Players[1], 0, 100, 0).Error, "打着牌不能送"); foreach (var e in new[] { RoomError.ChipsShort, RoomError.PlayerGone }) Assert.IsNotEmpty(new RoomReply(e).Reason);
        }

        /// <summary>整局打下来：账单和各人剩的牌对得上，每种人数都试，筹码只在大家手里转。</summary>
        [Test] public void FullRounds_AddUp([Values(4, 5, 6)] int seats)
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                var deck = CardCatalog.BuildDeck(); var rng = new System.Random(seed); deck = deck.OrderBy(_ => rng.Next()).ToList(); var hands = Enumerable.Range(0, seats).ToDictionary(i => i, i => new HandsModel(deck.GetRange(i * 7, 7))); var room = Room(Enumerable.Repeat(10000, seats - 1).ToArray()); int asked = 0;
                var g = new RoundGame(hands, new DrawPile(deck.Skip(seats * 7)), seed); int sheriff = -1; g.SheriffNow = () => sheriff; g.Changed += p => { if (p == RoundPhase.Reveal) sheriff = g.Sheriff; }; g.Settle = (w, l) => { asked++; Assert.AreEqual(seats - 1, l.Count); return room.PayUp(w, l); };
                for (int i = 0; i < 400000 && g.Phase != RoundPhase.Over; i++) { g.Step(1 / 10f); foreach (var h in hands.Values) h.Step(i / 10.0); } Assert.AreEqual(RoundPhase.Over, g.Phase, "打得完"); Assert.AreEqual(1, asked, "只算一次账"); Assert.IsNotNull(g.Bill);
                foreach (var l in g.Bill.Lines) { Assert.AreEqual(hands[l.Seat].Hand.Count, l.Cards); Assert.AreEqual(l.Cards * 100, l.Paid); } foreach (var p in room.Players) Assert.AreEqual(10000 + g.Bill.NetOf(p.Seat), p.Chips); int bot = g.Bill.Of(seats - 1)?.Paid ?? 0; Assert.AreEqual((seats - 1) * 10000 + (g.Bill.ToHotel ? -g.Bill.Total : bot), Sum(room));
            }
        }
    }
}
