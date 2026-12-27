using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Tests.Flow
{
    public class NicknameTests
    {
        [TestCase("阿珍", 2)] [TestCase("🦊🐾", 2)] [TestCase("👨‍👩‍👧‍👦a", 2)] [TestCase("👍🏽👍", 2)] [TestCase("🇨🇳🇯🇵", 2)] [TestCase("e\u0301a\u0308", 2)] [TestCase("❤️x", 2)] [TestCase("한국", 2)]
        public void Counts_WhatPlayersSee(string s, int n) { Assert.AreEqual(n, Nickname.Count(s)); Assert.IsTrue(Nickname.Check(s).Ok); Assert.AreEqual(s, Nickname.Check(s).Name); }

        [TestCase("阿\u0000\n\t珍\u200B\u202E", "阿珍")] [TestCase("  小   满  ", "小 满")] [TestCase("a\u200Db", "ab")]
        public void Clean_RemovesInvisible(string raw, string want) => Assert.AreEqual(want, Nickname.Clean(raw));

        // 半个 emoji 不能写进特性参数，单独测
        [Test] public void Clean_DropsHalfEmoji() => Assert.AreEqual("阿珍", Nickname.Clean("\uD83E阿珍\uDD8A"));

        [TestCase(null)] [TestCase("")] [TestCase("   ")] [TestCase("\u200B\u0007\u3164")]
        public void Empty_GetsDefault(string raw) { var c = Nickname.Check(raw); Assert.IsTrue(c.Ok && c.UsedDefault); Assert.AreEqual(Nickname.Default, c.Name); }

        [Test] public void Length_Limits()
        {
            Assert.AreEqual(NicknameError.TooShort, Nickname.Check("猫").Error); Assert.IsTrue(Nickname.Check(new string('猫', 12)).Ok);
            Assert.AreEqual(NicknameError.TooLong, Nickname.Check(new string('猫', 13)).Error); Assert.IsTrue(Nickname.Check(string.Concat(Enumerable.Repeat("👩‍🍳", 12))).Ok);
        }
    }

    public class RoomTests
    {
        LocalRoomService s; TableSession started; readonly List<string> notes = new List<string>();
        [SetUp] public void Up() { started = null; notes.Clear(); s = new LocalRoomService(5); s.Started += t => started = t; s.Notice += notes.Add; }
        void Run(float sec) { for (float t = 0; t < sec; t += .05f) s.Tick(.05f); }
        RoomError Join(string code) { RoomReply r = null; s.Join(code, "我", "fox", x => r = x); Run(1.5f); Assert.IsNotNull(r, "没有回音"); if (!r.Ok) { Assert.IsNotEmpty(r.Reason); Assert.IsNotEmpty(r.NextStep); Assert.IsNull(s.Room); } return r.Error; }
        void Host(int seats = 6) { s.Create("我", "fox", seats, RoomAccess.Code, null); Run(.5f); Assert.IsNotNull(s.Room); }
        void Full(int seats = 6) { Host(seats); Run(40); Assert.AreEqual(seats, s.Room.Players.Count); }
        RoomError Call(int seats = 6, bool bots = true, string place = "diner", string game = GameCatalog.Paws) => s.Call(game, place, seats, bots).Error;

        [TestCase("", RoomError.CodeEmpty)] [TestCase("PAW", RoomError.CodeTooShort)] [TestCase("PAWS2222", RoomError.CodeTooLong)] [TestCase("PAWS2!", RoomError.CodeBadFormat)] [TestCase("PAWS10", RoomError.CodeBadFormat)] [TestCase("房间码二二", RoomError.CodeBadFormat)]
        [TestCase("NULL99", RoomError.NotFound)] [TestCase("FULL66", RoomError.Full)] [TestCase("BUSY44", RoomError.AlreadyStarted)] [TestCase("MATE55", RoomError.InviteOnly)] [TestCase(" paws-22 ", RoomError.None)] [TestCase("ｐａｗｓ２２", RoomError.None)]
        public void Join_EveryOutcome(string code, RoomError want) => Assert.AreEqual(want, Join(code));

        [Test] public void DemoCodes_CoverWhatTheySay() { foreach (var d in LocalRoomService.DemoCodes) { bool ok = Join(d.Code) == RoomError.None; Assert.AreEqual(d.What == "可以加入", ok, d.Code); s.Leave(); } }
        [Test] public void Join_CanBeCancelled() { RoomReply r = null; s.Join("PAWS22", "我", "fox", x => r = x); Assert.IsTrue(s.Busy); s.CancelPending(); Assert.AreEqual(RoomError.Cancelled, r.Error); Run(2); Assert.IsNull(s.Room); }

        [TestCase(4)] [TestCase(5)] [TestCase(6)] public void FriendsArrive_CallThem_SitTogether(int seats)
        {
            Full(seats); Assert.AreEqual(RoomError.None, Call(seats)); Run(RoomState.CallSeconds - .3f); Assert.IsNull(started); Run(.5f);
            Assert.IsNotNull(started); Assert.AreEqual(seats, started.SeatCount); Assert.AreEqual(seats, started.Players.Count); CollectionAssert.AreEqual(Enumerable.Range(0, seats), started.Players.Select(p => p.Seat));
            Assert.IsTrue(started.Players[started.LocalSeat].IsLocal); Assert.IsTrue(started.Players.All(p => AnimalCatalog.Find(p.AnimalId).ModelReady));
        }
        /// <summary>叫不起来的几种情况，每种都说得出原因。</summary>
        [Test] public void Call_SaysWhyNot()
        {
            Host(); Assert.AreEqual(RoomError.NotEnoughPlayers, Call(6, false)); if (GameCatalog.All.FirstOrDefault(g => !g.Ready) is GameItem soon) Assert.AreEqual(RoomError.GameNotReady, Call(6, true, "diner", soon.Id)); Assert.AreEqual(RoomError.SeatInvalid, Call(3)); Assert.AreEqual(RoomError.SeatInvalid, Call(7)); Run(40); Assert.AreEqual(RoomError.TooManyPlayers, Call(5)); Assert.AreEqual(RoomPhase.Lobby, s.Room.Phase);
            foreach (var e in new[] { RoomError.NotEnoughPlayers, RoomError.GameNotReady, RoomError.SeatInvalid, RoomError.TooManyPlayers }) Assert.IsNotEmpty(new RoomReply(e).Reason);
            Assert.AreEqual(RoomError.None, Call(6, false, "月球")); Assert.AreEqual("diner", s.Room.Place, "不认识的地方当成餐馆"); Assert.AreEqual(RoomError.WrongPhase, Call()); Run(6); Assert.IsNotNull(started); Assert.AreEqual(RoomError.WrongPhase, Call()); Assert.AreEqual(RoomError.WrongPhase, s.Hold().Error);
        }
        /// <summary>电脑补位开着：一个人也能开，空位由电脑坐，座位不动，不用数五下。</summary>
        [TestCase(4)] [TestCase(5)] [TestCase(6)] public void Bots_OnePersonIsEnough(int seats)
        {
            Host(6); s.MoveTo(2); Assert.AreEqual(RoomError.None, Call(seats, true, "hotel")); Run(1); Assert.IsNotNull(started); Assert.AreEqual(seats, started.Players.Count); Assert.AreEqual(2, started.LocalSeat); Assert.AreEqual(seats - 1, started.Players.Count(p => p.Bot)); Assert.AreEqual(seats, started.Players.Select(p => p.AnimalId).Distinct().Count()); Assert.AreEqual("hotel", started.Place);
        }
        /// <summary>电脑补位关着：空椅子撤走，坐紧了再开；打完椅子摆回来。</summary>
        [Test] public void NoBots_EmptyChairsGoAway()
        {
            Full(); s.Kick(1); s.Kick(3); Assert.AreEqual(RoomError.None, Call(6, false)); Run(5.2f); Assert.AreEqual(4, started.SeatCount); CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, started.Players.Select(p => p.Seat)); Assert.IsFalse(started.Players.Any(p => p.Bot)); CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, s.Room.Players.Select(p => p.Seat).OrderBy(x => x), "房间里的座位和牌桌上一样"); Assert.IsTrue(s.ReturnToLobby().Ok); Assert.AreEqual(6, s.Room.SeatCount);
        }
        /// <summary>坐在 6 号位，叫的是 4 人桌：大家往前坐紧，剩下的给电脑。</summary>
        [Test] public void SmallTable_SeatsMoveUp()
        {
            Host(); for (int i = 0; i < 100 && s.Room.Players.Count < 2; i++) Run(.1f); Assert.AreEqual(2, s.Room.Players.Count); s.MoveTo(5); Assert.AreEqual(RoomError.None, Call(4)); Run(5.2f); Assert.AreEqual(4, started.SeatCount); Assert.AreEqual(1, started.LocalSeat); Assert.AreEqual(2, started.Players.Count(p => p.Bot)); CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, started.Players.Select(p => p.Seat)); s.ReturnToLobby(); Assert.AreEqual(6, s.Room.SeatCount);
        }

        [Test] public void Countdown_StopsOnHold_Kick_Leave_NotOnSmallThings()
        {
            Full(); void Go() { Assert.AreEqual(RoomError.None, Call()); Run(1); Assert.AreEqual(RoomPhase.Countdown, s.Room.Phase); }
            Go(); s.Hold(); Assert.AreEqual(RoomPhase.Lobby, s.Room.Phase); Assert.IsTrue(notes.Contains("倒计时停了")); Assert.AreEqual(RoomError.WrongPhase, s.Hold().Error);
            Go(); Assert.IsTrue(s.Kick(5).Ok); Assert.AreEqual(RoomPhase.Lobby, s.Room.Phase);
            Go(); Assert.IsTrue(s.MoveTo(5).Ok); s.ChangeProfile("新名字", "otter"); Assert.AreEqual(RoomPhase.Countdown, s.Room.Phase, "换座、换打扮不用重新数"); s.Hold(); Run(6); Assert.IsNull(started); Go(); s.Leave(); Run(6); Assert.IsNull(started);
        }

        [Test] public void Move_OnlyToEmptySeat()
        {
            Full(); s.Kick(3); Assert.AreEqual(RoomError.SeatTaken, s.MoveTo(1).Error); Assert.AreEqual(RoomError.SeatInvalid, s.MoveTo(6).Error); Assert.IsTrue(s.MoveTo(3).Ok); Assert.AreEqual(3, s.Room.Me.Seat);
        }

        [Test] public void Kick_HostOnly_NotSelf()
        {
            Join("PAWS22"); Assert.IsFalse(s.Room.IAmHost); int n = s.Room.Players.Count; Assert.AreEqual(RoomError.NotHost, s.Kick(1).Error); Assert.AreEqual(n, s.Room.Players.Count);
            Host(); Run(4); Assert.AreEqual(RoomError.CannotKickSelf, s.Kick(0).Error); string who = s.Room.At(1).Name; Assert.IsTrue(s.Kick(1).Ok); Assert.IsNull(s.Room.At(1)); Run(40); Assert.IsFalse(s.Room.Players.Any(p => p.Name == who));
        }

        [Test] public void Guest_AnyoneMayCall_AndTheHostCallsToo() { Join("PAWS22"); Assert.IsFalse(s.Room.IAmHost); Assert.AreEqual(RoomError.None, Call()); Assert.IsTrue(s.Room.CalledBy.IsLocal); s.Hold(); Run(20); Assert.IsNotNull(started, "等久了，房主自己会叫"); }

        [Test] public void PlayAgain_KeepsRoom()
        {
            Full(); Call(); Run(5.2f); var names = s.Room.Players.Select(p => p.Name + p.Seat + p.AnimalId).ToList(); string code = s.Room.Code;
            Assert.AreEqual(RoomError.WrongPhase, s.MoveTo(1).Error); Assert.IsTrue(s.ReturnToLobby().Ok); Assert.AreEqual(RoomPhase.Lobby, s.Room.Phase);
            Assert.AreEqual(code, s.Room.Code); CollectionAssert.AreEqual(names, s.Room.Players.Select(p => p.Name + p.Seat + p.AnimalId)); started = null; Run(10); Assert.AreEqual(RoomError.None, Call()); Run(5.2f); Assert.IsNotNull(started);
        }

        [Test] public void SameNames_GetSeatNumbers()
        {
            Host(); Run(3); string n = s.Room.At(1).Name; s.ChangeProfile(n, "fox"); Assert.AreEqual(n + "·1", s.Room.DisplayName(s.Room.Me)); Assert.AreEqual(n + "·2", s.Room.DisplayName(s.Room.At(1)));
        }

        [Test] public void Look_IsCleaned() { Host(); s.ChangeProfile("我", "fox", new AnimalLook { Hat = "crown", Neck = "??" }); Assert.AreEqual("crown", s.Room.Me.Look.Hat); Assert.AreEqual("", s.Room.Me.Look.Neck); s.ChangeProfile("新名字", "fox"); Assert.AreEqual("crown", s.Room.Me.Look.Hat); }

        [Test] public void 陪练不和桌上的人撞动物()
        {
            var rng = new System.Random(7);
            for (int round = 0; round < 50; round++)
            {
                var taken = new System.Collections.Generic.List<string> { "fox" };
                for (int i = 0; i < 5; i++) taken.Add(LocalRoomService.PickAnimal(taken, rng));
                CollectionAssert.AllItemsAreUnique(taken);
            }
        }
    }
}
