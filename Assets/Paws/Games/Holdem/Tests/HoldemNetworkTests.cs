using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Games.Holdem.Tests
{
    public sealed class HoldemNetworkTests
    {
        [Test] public void TwoLocalClientsFinishFiveHandsAndKeepTheirBalances()
        {
            bool before = NetRoomService.OnlyThisPc;
            NetRoomService.OnlyThisPc = true;
            var host = new NetRoomService();
            var guest = new NetRoomService();
            var rooms = new[] {host,guest};
            try
            {
                void Wait(System.Func<bool> predicate)
                {
                    for (int i=0;i<2000;i++)
                    {
                        foreach (var room in rooms) room.Tick(.04f);
                        if (predicate()) return;
                        System.Threading.Thread.Sleep(2);
                    }
                    Assert.Fail("Timed out waiting for both players");
                }
                RoomReply reply = null;
                host.Create("Alex","fox",6,RoomAccess.Code,r=>reply=r);
                Assert.True(reply.Ok);
                reply = null;
                guest.Join(host.Room.Code,"Kim","otter",r=>reply=r);
                Wait(()=>reply!=null);
                Assert.True(reply.Ok);
                Assert.True(host.Call("holdem","hotel",2,false).Ok);
                Wait(()=>rooms.All(r=>r.Party!=null));
                foreach(var room in rooms) room.PartyReady();
                Wait(()=>rooms.All(r=>r.Party.Stage==PartyStage.Play));
                foreach (bool on in new[] { true, false })
                {
                    guest.PlayParty(PartyHost.Smoke,on?1:0);
                    Wait(()=>rooms.All(r=>r.Party.Purses.Single(p=>p.Peer==guest.Room.Me.Peer).Smoking==on));
                }
                int showdown=0, actions=0;
                for (int step=0;step<6000;step++)
                {
                    foreach (var room in rooms)
                    {
                        room.Tick(.05f);
                        Assert.NotNull(room.Party);
                        Assert.False(room.Party.Broken);
                        var t=(HoldemTable)room.Party.Table;
                        var own=t.Of(room.Room.Me.Peer);
                        var other=t.Seats.Single(p=>p!=own);
                        Assert.AreNotEqual(Poker.Hidden,own.A);
                        if (!t.Open)
                        {
                            Assert.AreEqual(Poker.Hidden,other.A);
                            Assert.AreEqual(Poker.Hidden,other.B);
                        }
                        else
                        {
                            Assert.AreEqual(5,t.Board.Count);
                            Assert.AreNotEqual(Poker.Hidden,other.A);
                            showdown=System.Math.Max(showdown,t.Hand);
                        }
                        if(t.Actor==own.Peer)
                        {
                            room.PlayParty(HoldemGame.Match);
                            actions++;
                        }
                    }
                    if(rooms.All(r=>r.Party.Stage==PartyStage.Done)) break;
                    System.Threading.Thread.Sleep(2);
                }
                Assert.GreaterOrEqual(actions,40);
                Assert.AreEqual(5,showdown);
                Assert.True(rooms.All(r=>r.Party.Stage==PartyStage.Done));
                var balances=host.Party.Purses.Select(p=>p.Chips).ToArray();
                Assert.AreEqual(20000,balances.Sum());
                CollectionAssert.AreEqual(balances,guest.Party.Purses.Select(p=>p.Chips));
                Wait(()=>rooms.All(r=>r.Party==null && r.Room.Phase==RoomPhase.Lobby));
                foreach (var room in rooms)
                    CollectionAssert.AreEqual(balances,room.Room.Players.OrderBy(p=>p.Seat).Select(p=>p.Chips));
            }
            finally
            {
                guest.Leave(); host.Leave();
                NetRoomService.OnlyThisPc=before;
            }
        }
    }
}
