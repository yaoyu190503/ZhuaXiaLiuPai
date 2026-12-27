using System;
using System.Collections.Generic;
using System.Linq;
using Paws.Core;

namespace Paws.Games.Holdem
{
    public sealed class HoldemRules : PartyRules
    {
        public override string Id => "holdem";
        public override int Version => 5;
        public override string Name => /*zh*/"德州扑克";
        public override string Hint => /*zh*/"不限注，五手见分晓";
        public override int Min => 2;
        public override int Max => 6;
        // 还是那副扑克牌，只是摆样子时摊开一手皇家同花顺
        static readonly CardSheet Sheet = new CardSheet(CardSheet.Standard.Picture, 13, 4, -1, c => c, 26, 38, 37, 36, 35);
        public override CardSheet Cards => Sheet;
        public override IReadOnlyList<string> Guide => new[] {
            Lang.T("五手无限注，大小盲每手轮换，小盲 50、大盲 100。"),
            Lang.T("两张底牌加五张公共牌，任选五张比大小。"),
            Lang.T("每轮可过牌、跟注、加注或弃牌，也能全押。"),
            Lang.T("只剩一人就直接赢。摊牌时同牌力平分，各池分开算。"),
            Lang.T("限时 15 秒，超时能过就过，否则弃牌。"),
        };

        public override IEnumerable<(string Zh, string En, string De)> Words => new[] {
            ("不限注，五手见分晓", "No limit, five hands", "No Limit, fünf Hände"),
            ("五手无限注，大小盲每手轮换，小盲 50、大盲 100。", "Five hands, no limit. Blinds rotate: 50 small, 100 big.", "Fünf Hände ohne Limit. Blinds wechseln: 50 klein, 100 groß."),
            ("两张底牌加五张公共牌，任选五张比大小。", "Make the best five from two hole cards and five community cards.", "Bilde aus zwei eigenen und fünf offenen Karten die besten fünf."),
            ("每轮可过牌、跟注、加注或弃牌，也能全押。", "Check, call, raise or fold. You can go all in.", "Checken, mitgehen, erhöhen oder passen. Auch All-in ist möglich."),
            ("只剩一人就直接赢。摊牌时同牌力平分，各池分开算。", "Last one in wins. At showdown, ties split each pot separately.", "Wer allein bleibt, gewinnt. Bei Gleichstand wird jeder Pot geteilt."),
            ("限时 15 秒，超时能过就过，否则弃牌。", "After 15 seconds you check if possible, otherwise you fold.", "Nach 15 Sekunden: automatisch checken, falls möglich, sonst passen."),
            ("{0} 赢下底池", "{0} wins the pot", "{0} gewinnt den Pot"),
            ("高牌", "High card", "Höchste Karte"),
            ("一对", "One pair", "Ein Paar"),
            ("两对", "Two pair", "Zwei Paare"),
            ("三条", "Three of a kind", "Drilling"),
            ("顺子", "Straight", "Straße"),
            ("同花", "Flush", "Flush"),
            ("葫芦", "Full house", "Full House"),
            ("四条", "Four of a kind", "Vierling"),
            ("同花顺", "Straight flush", "Straight Flush"),
            ("皇家同花顺", "Royal flush", "Royal Flush"),
            ("翻牌前", "Pre-flop", "Preflop"),
            ("翻牌", "Flop", "Flop"),
            ("转牌", "Turn", "Turn"),
            ("河牌", "River", "River"),
            ("摊牌", "Showdown", "Showdown"),
            ("无需亮牌", "No showdown", "Ohne Showdown"),
            ("第 {0} / 5 手", "Hand {0} / 5", "Hand {0} / 5"),
            ("底池 {0}", "Pot {0}", "Pot {0}"),
            ("手边 {0}", "Stack {0}", "Stack {0}"),
            ("筹码不足，观战中", "Sitting out", "Du schaust zu"),
            ("已弃牌", "Folded", "Gepasst"),
            ("过牌", "Check", "Checken"),
            ("跟注 {0}", "Call {0}", "Mitgehen {0}"),
            ("弃牌", "Fold", "Passen"),
            ("加注", "Raise", "Erhöhen"),
            ("下注", "Bet", "Setzen"),
            ("最小", "Min", "Min."),
            ("半池", "Half pot", "Halber Pot"),
            ("满池", "Pot", "Pot"),
            ("确认下注", "Confirm", "Bestätigen"),
            ("本轮押到 {0}，再放 {1}", "Total bet {0}   Add {1}", "Einsatz {0}   Noch {1}"),
            ("全押跟注 {0}", "Call all in: {0}", "All-in mitgehen: {0}"),
            ("跟注需补 {0}", "To call: {0}", "Zum Mitgehen: {0}"),
            ("正在发底牌", "Dealing hole cards", "Karten werden verteilt"),
            ("正在翻公共牌", "Dealing the board", "Gemeinschaftskarten"),
            ("有筹码的玩家不足两位，提前结算", "Fewer than two stacks left. Game over.", "Weniger als zwei mit Chips. Spiel vorbei."),
            ("本手 {0}", "This hand: {0}", "Diese Hand: {0}"),
            ("平分底池", "Split pot", "Geteilter Pot"),
            ("庄", "D", "D"),
            ("小盲", "SB", "SB"),
            ("大盲", "BB", "BB"),
            ("全押|德州", "All in", "All-in"),
            ("全押中", "All-in", "All-in"),
            ("本轮已押 {0}", "Bet this round: {0}", "Einsatz: {0}"),
            ("已过牌", "Checked", "Gecheckt"),
            ("加注到 {0}", "Raise to {0}", "Auf {0} erhöhen"),
            ("全押到 {0}", "All in: {0}", "All-in: {0}"),
        };

        public override IPartyGame NewGame(IReadOnlyList<SeatPlayer> list, Func<int, int> below)
            => new HoldemGame(list, below);
        public override IPartyTable Read(WireReader r) => HoldemTable.Read(r);

        public override (int Act, int N)? Think(IPartyTable table, int me)
        {
            var t = (HoldemTable)table;
            if (t.Stage != Phase.Act || t.Actor != me) return null;
            var p = t.Of(me);
            int a = HandValue.High(p.A), b = HandValue.High(p.B);
            bool suited = Poker.Suit(p.A) == Poker.Suit(p.B);
            int call = t.Call(p);
            int power = a == b ? 5 + a / 3 : (a + b) / 4 + (suited ? 1 : 0) + (Math.Abs(a - b) == 1 ? 1 : 0);
            if (t.Board.Count > 0)
            {
                int kind = HandValue.Kind(HandValue.Score(p.A, p.B, t.Board));
                bool hit = a == b || t.Board.Any(c => HandValue.High(c) == a || HandValue.High(c) == b);
                bool draw = t.Board.Count < 5 && t.Board.Concat(new[] { p.A, p.B }).GroupBy(Poker.Suit).Any(x => x.Count() == 4);
                power = kind >= 3 ? 6 + kind : kind == 2 && hit ? 7 : hit ? 5 : draw ? 4 : Math.Max(a,b) >= 13 ? 3 : 1;
            }
            // 用自己手牌的花色混合不同打法，重复询问同一局面不会改主意。
            int style = (p.A * 17 + p.B * 7 + me + 5 * t.Hand + t.Board.Count) % 23;
            bool bluff = style < 2 && t.Seats.Count(s => s.Live) <= 3 && call == 0;
            if (!p.Acted && t.CanRaise(p) && (bluff || power >= 7 && style < 14 || power >= 5 && style < 5))
            {
                int target = Math.Max(t.Minimum, t.Price + (t.Pot + call) / 2);
                if (power >= 8 || target - p.Bet <= p.Stack / 3)
                    return (HoldemGame.RaiseTo, Math.Min(p.Max, target));
            }
            bool stay = call == 0 || power >= 8 || call <= 100 && power >= 3 ||
                power >= 4 && (long)call * (10 - power) <= (long)t.Pot * 2;
            return (stay ? HoldemGame.Match : HoldemGame.Fold, 0);
        }
    }
}
