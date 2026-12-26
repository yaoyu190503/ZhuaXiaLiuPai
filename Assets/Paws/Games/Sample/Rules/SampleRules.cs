using System;
using System.Collections.Generic;
using Paws.Core;

namespace Paws.Games.Sample
{
    /// <summary>
    /// 样品小游戏“一张定胜负”：给写新游戏的人照着抄，也用来检查插口好不好用。Sample 是 true，玩家看不到它。
    /// 平时想看它，打开游戏时加上 -partySample。
    /// </summary>
    public sealed class SampleRules : PartyRules
    {
        public override string Id => "sample";
        public override string Name => /*zh*/"一张定胜负";
        public override string Hint => /*zh*/"一人一张，比谁大";
        public override int Min => 2; public override int Max => 6;
        public override bool Sample => true;
        public override IReadOnlyList<string> Guide => new[] { Lang.T("每手先各放 100，再发一张只有自己看得到的牌。"), Lang.T("轮流决定：再放 100 接着比，或者放弃。"), Lang.T("没放弃的一起翻开，A 最大，2 最小。"), Lang.T("最大的拿走桌上的筹码，一样大就平分。"), Lang.T("一共打三手，15 秒不决定就算放弃。") };
        public override IEnumerable<(string Zh, string En, string De)> Words => new[]
        {
            ("一张定胜负", "One Card Showdown", "Eine Karte entscheidet"), ("一人一张，比谁大", "One card each, high wins", "Jeder eine Karte, hoch gewinnt"),
            ("每手先各放 100，再发一张只有自己看得到的牌。", "Everyone puts in 100, then gets one hidden card.", "Alle setzen 100, dann gibt es eine verdeckte Karte."), ("轮流决定：再放 100 接着比，或者放弃。", "In turn: put in 100 more to stay, or fold.", "Reihum: nochmal 100 setzen oder passen."),
            ("没放弃的一起翻开，A 最大，2 最小。", "Those still in show their cards. Ace high, 2 low.", "Wer noch dabei ist, deckt auf. Ass hoch, 2 niedrig."), ("最大的拿走桌上的筹码，一样大就平分。", "The highest card takes the pot; ties split it.", "Die höchste Karte gewinnt, bei Gleichstand wird geteilt."), ("一共打三手，15 秒不决定就算放弃。", "Three hands. Take over 15 seconds and you fold.", "Drei Runden. Nach 15 Sekunden gilt es als gepasst."),
            ("{0} 赢了这一手", "{0} wins this hand", "{0} gewinnt diese Runde"), ("第 {0} / {1} 手，发牌", "Hand {0} of {1}: dealing", "Runde {0} von {1}: Karten kommen"), ("再放 100，还是放弃？", "Put in 100 more, or fold?", "Nochmal 100 setzen oder passen?"), ("你放弃了，看他们比", "You folded. Watch the rest", "Du hast gepasst. Schau zu"),
            ("你赢了 {0}", "You win {0}", "Du gewinnst {0}"), ("你输了 {0}", "You lose {0}", "Du verlierst {0}"), ("这一手和你没关系", "You sat this one out", "Diese Runde ohne dich"), ("打完了", "All done", "Fertig"), ("跟 100", "Stay (100)", "Mitgehen (100)"), ("放弃", "Fold", "Passen"), ("赢 {0}", "Wins {0}", "Gewinnt {0}"),
        };

        public override IPartyGame NewGame(IReadOnlyList<SeatPlayer> people, Func<int, int> below) => new SampleGame(people, below);
        public override IPartyTable Read(WireReader r) => SampleTable.Read(r);
        /// <summary>牌面 8 以上就跟，不然放弃。只看得到自己那张。</summary>
        public override (int Act, int N)? Think(IPartyTable table, int me)
        {
            var t = (SampleTable)table; if (t.Phase != SamplePhase.Turns || t.TurnPeer != me) return null; return (SampleGame.Worth(t.Of(me).Card) >= 7 ? SampleGame.Stay : SampleGame.Fold, 0);
        }
    }
}
