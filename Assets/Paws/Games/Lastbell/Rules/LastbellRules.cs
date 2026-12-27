using System;
using System.Collections.Generic;
using Paws.Core;

namespace Paws.Games.Lastbell
{
    public sealed class LastbellRules : PartyRules
    {
        // 原来叫“最后一铃”，后来改名“乌龙”。编号定了就不改
        public override string Id => "lastbell";
        public override string Name => /*zh*/"乌龙";
        public override string Hint => /*zh*/"反转换色，剩一张敲铃";
        public override int Min => 2;
        public override int Max => 6;
        public override int Version => 5;
        /// <summary>自己的一副牌，编号就是格子号，39 号是牌背。画稿和出图程序在美术组的“最后一铃”里。</summary>
        public static readonly CardSheet Sheet=new CardSheet("Paws/Cards/Lastbell",10,4,39,c=>c,2,13,25,36);
        public override CardSheet Cards => Sheet;
        public override IReadOnlyList<string> Guide => new[] {
            Lang.T("七张先出完赢。接同色、同数字或同功能，没牌按 E 摸一张。"),
            Lang.T("反转、跳过、下家摸二停一手、其他人各摸一。"),
            Lang.T("彩盘换色。加急单换色再罚下两家各摸二，双人摸四。"),
            Lang.T("剩一张按 F 敲铃。漏铃按 R 抓，罚两张。按住 Q 抽烟。"),
            Lang.T("每轮输家各付最多 200 筹码，三轮比净赢。")
        };
        public override IEnumerable<(string Zh,string En,string De)> Words => new[] {
            ("乌龙","Oolong","Oolong"),
            ("反转换色，剩一张敲铃","Reverse, switch colours and ring","Wenden, Farbe wählen und klingeln"),
            ("七张先出完赢。接同色、同数字或同功能，没牌按 E 摸一张。","Shed all 7. Match colour, number or action. No match? E draws one.","7 ablegen. Farbe, Zahl oder Aktion muss passen. Sonst mit E ziehen."),
            ("反转、跳过、下家摸二停一手、其他人各摸一。","Reverse, skip, draw two and miss a turn, or all others draw one.","Richtungswechsel, Aussetzen, +2 mit Pause oder +1 für alle anderen."),
            ("彩盘换色。加急单换色再罚下两家各摸二，双人摸四。","Wheel picks colour. Rush also gives the next two +2 each (duel +4).","Rad wählt Farbe. Eilauftrag gibt den nächsten zwei je +2 (Duell +4)."),
            ("剩一张按 F 敲铃。漏铃按 R 抓，罚两张。按住 Q 抽烟。","One left? F rings. R catches a missed bell for +2. Hold Q to smoke.","Eine übrig? F klingelt. Mit R erwischen (+2). Q halten: rauchen."),
            ("顺时针","Clockwise","Im Uhrzeigersinn"),
            ("逆时针","Anticlockwise","Gegen Uhrzeigersinn"),
            ("蓝 · 爪印","Blue · Paw","Blau · Pfote"),
            ("红 · 铜铃","Red · Bell","Rot · Glocke"),
            ("绿 · 茶杯","Green · Teacup","Grün · Tasse"),
            ("紫 · 钥匙","Violet · Key","Violett · Schlüssel"),
            ("反转方向","Reverse","Richtungswechsel"),
            ("双人反转，再出一张","Reverse · play again","Wende · erneut spielen"),
            ("跳过下家","Skip next","Nächster setzt aus"),
            ("下家 +2 并停一手","Next +2 and skip","Nächster +2 und Pause"),
            ("其他人各 +1","All others +1","Alle anderen +1"),
            ("彩盘换色","Pick a colour","Farbwahl"),
            ("加急单 · 下两家各 +2","Rush · next two +2 each","Eilauftrag · je +2"),
            ("加急单 · 对手 +4","Rush · opponent +4","Eilauftrag · Gegner +4"),
            ("选下一张的颜色","Choose the next colour","Nächste Farbe wählen"),
            ("点数 {0}","Number {0}","Zahl {0}"),
            ("每轮输家各付最多 200 筹码，三轮比净赢。","Others pay up to 200 each. Highest net gain wins after 3 rounds.","Alle anderen zahlen je bis zu 200. Nach 3 Runden zählt der Gewinn."),
            ("{0} 赢下本轮","{0} wins the round","{0} gewinnt die Runde"),
            ("{0} 漏敲铃，补两张","{0} missed the bell and draws two","{0} hat nicht geklingelt und zieht zwei"),
            ("{0} 敲响了铃","{0} rang the bell","{0} hat geklingelt"),
            ("第 {0} / 3 轮","Round {0} / 3","Runde {0} / 3"),
            ("桌上 {0}","Pot {0}","Topf {0}"),
            ("余额 {0}","Balance {0}","Chips {0}"),
            ("剩 {0} 张","{0} left","Übrig {0}"),
            ("本轮 {0}","This round {0}","Runde {0}"),
            ("等待 {0} 接牌","Waiting for {0}","{0} ist am Zug"),
            ("只剩一张，快敲铃！","Last card! Ring now!","Letzte Karte! Jetzt klingeln!"),
            ("{0} 只剩一张","{0} has one left","{0} hat noch eine Karte"),
            ("敲铃","Ring","Klingeln"),
            ("抓漏铃","Catch","Erwischen"),
            ("{0} 没敲铃！","{0} missed the bell!","{0} hat nicht geklingelt!"),
            ("你漏敲了，小心被抓！","Missed it! Watch out!","Verpasst! Pass auf!"),
            ("亮起的牌可以接","Play a lit card","Helle Karte spielen"),
            ("没牌能接，摸一张","No match. Draw one.","Nichts passt. Eine ziehen."),
            ("本轮观战","Watching this round","Du schaust zu"),
            ("牌局结束","Table closed","Spiel beendet"),
            ("A 上一页","A Back","A Zurück"),
            ("D 下一页","D Next","D Weiter")
        };

        public override IPartyGame NewGame(IReadOnlyList<SeatPlayer> list, Func<int,int> below)
            => new LastbellGame(list,below);
        public override IPartyTable Read(WireReader r) => LastbellTable.Read(r);

        public override (int Act,int N)? Think(IPartyTable table, int me)
        {
            var t=(LastbellTable)table;
            var s=t.Of(me);
            if (s==null || !s.Live) return null;
            if (t.Phase==Phase.Catch && t.Actor!=me) return (LastbellGame.Catch,0);
            if (t.Actor!=me) return null;
            // 偶尔忘记按铃，真人也有机会抓。判定不随其他玩家按 Q 改变。
            if (t.Phase==Phase.Ring && (t.Round+t.Turn+t.Moves)%5!=0) return (LastbellGame.Ring,0);
            if (t.Phase!=Phase.Play) return null;
            int c=t.Choice(s);
            return c<0 ? (LastbellGame.Draw,0) : (LastbellGame.Play,c);
        }
    }
}
