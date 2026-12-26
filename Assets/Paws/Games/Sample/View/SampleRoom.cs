using System.Linq;
using Paws.Core;
using Paws.Flow;
using Paws.Party;
using Paws.Shared;

namespace Paws.Games.Sample
{
    public sealed class SampleMaker : IPartyMaker { public string Id => "sample"; public IPartyRoom Build(PartySetup s) => new SampleRoom(s); }

    /// <summary>“一张定胜负”的画面：照着桌面报一遍该有什么，别的都由牌室去演。</summary>
    public sealed class SampleRoom : PartyRoom
    {
        public SampleRoom(PartySetup s) : base(s) { }

        protected override void Draw(PartyState was)
        {
            var t = (SampleTable)Now.Table; var old = was?.Table as SampleTable; bool show = t.Phase == SamplePhase.Show; Turn(t.TurnPeer); foreach (var s in t.Seats)
            {
                bool open = show && s.In && s.Card != Poker.Hidden, lies = s.Card != SampleSeat.None && (open || s.Folded);   // 没放弃的拿在手里；放弃的扣到桌上；比大小时翻在桌上
                if (s.Card != SampleSeat.None && !lies) Hold(s.Peer, s.Card); else Hold(s.Peer); if (lies) On.Card("card" + t.Hand + "_" + s.Peer, open ? s.Card : Poker.Hidden, Front(s.Peer, 0, .10f), Yaw(s.Peer), .9f);
                On.Chips("bet" + s.Peer, s.Bet, Front(s.Peer, .13f, .12f), Front(s.Peer, .13f, -.10f)); if (s.Bet > 0) Tag("bet" + s.Peer, Chips.Say(s.Bet), Front(s.Peer, .13f, .12f, .07f), TagLook.Money, .8f);
                if (show && s.Won > 0) { On.ChipsTo = Front(s.Peer, 0, -.12f); Tag("won" + s.Peer, Lang.F("赢 {0}", Chips.Say(s.Won)), Front(s.Peer, .13f, .12f, .09f), TagLook.Win); }
                var b = old?.Of(s.Peer); if (b != null && s.Folded && !b.Folded) Gesture(s.Peer, PartyGesture.Tap); else if (b != null && s.Bet > b.Bet) Gesture(s.Peer, PartyGesture.Push);
            }
            var me = t.Of(Me.Peer); if (show && old != null && old.Phase != SamplePhase.Show && me.Won > 0) Play(PartySound.Win); Buttons(t, me);
        }
        void Buttons(SampleTable t, SampleSeat me)
        {
            bool mine = t.TurnPeer == Me.Peer; string say = t.Phase == SamplePhase.Deal ? Lang.F("第 {0} / {1} 手，发牌", t.Hand, SampleGame.Hands) : t.Phase == SamplePhase.Turns ? mine ? Lang.T("再放 100，还是放弃？") : me.Folded ? Lang.T("你放弃了，看他们比") : Lang.F("等 {0} 决定", Name(t.TurnPeer)) : t.Phase == SamplePhase.Done ? Lang.T("打完了") : me.Card == SampleSeat.None ? Lang.T("这一手和你没关系") : me.Won >= 0 ? Lang.F("你赢了 {0}", Chips.Say(me.Won)) : Lang.F("你输了 {0}", Chips.Say(-me.Won));
            if (mine) Bar.Set(say, true, new PartyButton('1', Lang.T("跟 100"), SampleGame.Stay, 0, Look.Lamp), new PartyButton('2', Lang.T("放弃"), SampleGame.Fold)); else Bar.Set(say, false);
        }
    }
}
