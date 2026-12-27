using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Games.Lastbell.Tests
{
    public sealed class LastbellNetworkTests
    {
        [Test] public void TwoLocalClientsFinishThreeRoundsAndKeepTheirBalances()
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
                Assert.True(host.Call("lastbell","hotel",2,false).Ok);
                Wait(()=>rooms.All(r=>r.Party!=null));
                foreach(var room in rooms) room.PartyReady();
                Wait(()=>rooms.All(r=>r.Party.Stage==PartyStage.Play));
                foreach (bool on in new[] { true, false })
                {
                    guest.PlayParty(PartyHost.Smoke,on?1:0);
                    Wait(()=>rooms.All(r=>r.Party.Purses.Single(p=>p.Peer==guest.Room.Me.Peer).Smoking==on));
                }
                int round=0;
                bool ring=false, caught=false;
                var rules=new LastbellRules();
                for(int step=0;step<12000;step++)
                {
                    foreach(var room in rooms)
                    {
                        room.Tick(.05f);
                        Assert.NotNull(room.Party);
                        Assert.False(room.Party.Broken);
                        if(room.Party.Stage!=PartyStage.Play) continue;
                        var t=(LastbellTable)room.Party.Table;
                        var own=t.Of(room.Room.Me.Peer);
                        Assert.True(t.Seats.Single(p=>p!=own).Cards.All(c=>c==Poker.Hidden));
                        Assert.True(own.Cards.All(c=>c>=0 && c<LastbellTable.Faces));
                        round=System.Math.Max(round,t.Round);
                        if (t.Phase==Phase.Ring && own.Peer==t.Actor)
                        {
                            if (caught || t.Round>1) { room.PlayParty(LastbellGame.Ring); ring=true; }
                            continue;
                        }
                        var move=rules.Think(t,own.Peer);
                        if (!move.HasValue) continue;
                        if (move.Value.Act==LastbellGame.Catch) caught=true;
                        room.PlayParty(move.Value.Act,move.Value.N);
                    }
                    if(rooms.All(r=>r.Party.Stage==PartyStage.Done)) break;
                    System.Threading.Thread.Sleep(2);
                }
                Assert.True(ring && caught);
                Assert.AreEqual(3,round);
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
