using System.Collections.Generic;
using System.Linq;
using UnityEngine.InputSystem;
using Paws.Core;
using Paws.Flow;
using Paws.Party;
using Paws.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace Paws.Games.Holdem
{
    public sealed class HoldemMaker : IPartyMaker
    {
        public string Id => "holdem";
        public IPartyRoom Build(PartySetup s) => new HoldemRoom(s);
    }

    public sealed class HoldemRoom : PartyRoom
    {
        readonly Text hand, street, pot, stack, value, stake;
        readonly RectTransform editor, hint, header, info, results;
        readonly HoldemStand stand;
        readonly Dictionary<int,PartySmoke> smoke = new Dictionary<int,PartySmoke>();
        bool editing, alignPurses;
        readonly Slider slider;
        HoldemTable t;
        Player mine;
        static readonly Color Ink = new Color(.065f, .075f, .125f, .94f);

        RectTransform Panel(float x, float y, float w, float h, float anchor, string name)
        {
            var r = Ui.Rect(Screen, 0, 0, w, h, Ink, 0, 12, name).rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, anchor);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }

        public HoldemRoom(PartySetup s) : base(s)
        {
            header = Panel(0, -16, 580, 58, 1, "HoldemHeader");
            Ui.Rect(header, 188, 6, 174, 46, new Color(.44f,.13f,.1f), 0, 8);
            hand = Ui.Label(header, "", 8, 3, 172, 52, 23, FlowStyle.Cream, TextAnchor.MiddleCenter);
            street = Ui.Label(header, "", 192, 3, 166, 52, 25, FlowStyle.Cream, TextAnchor.MiddleCenter);
            pot = Ui.Label(header, "", 368, 3, 204, 52, 25, FlowStyle.LampLight, TextAnchor.MiddleCenter);
            stand = new HoldemStand(Table.Root,Middle(0,.035f,SeatMetrics.TableTop+.164f),Yaw(Me.Peer));
            foreach (var p in s.People)
            {
                var body = Body(p.Peer);
                var puff = body.Rig.Root.gameObject.AddComponent<PartySmoke>();
                puff.Init(body);
                smoke.Add(p.Peer,puff);
            }
            hint = Panel(698, 20, 168, 50, 0, "SmokeHint");
            Ui.Rect(hint,9,8,34,34,FlowStyle.LampLight,0,6);
            Ui.Label(hint,"Q",9,8,34,34,22,FlowStyle.Ink,TextAnchor.MiddleCenter);
            Ui.Label(hint,Lang.T("抽烟"),46,0,116,50,21,FlowStyle.Cream,TextAnchor.MiddleCenter);
            info = Panel(-672, 16, 224, 116, 0, "MyStack");
            stack = Ui.Label(info, "", 14, 4, 196, 38, 24, FlowStyle.LampLight);
            stake = Ui.Label(info, "", 14, 41, 196, 30, 19, FlowStyle.Cream);
            value = Ui.Label(info, "", 14, 72, 196, 38, 24, FlowStyle.Cream);

            results = Panel(0, 76, 1100, 144, 0, "Hands");
            results.gameObject.SetActive(false);
            editor = Panel(0, 158, 690, 66, 0, "RaiseSlider");
            slider = Ui.Slide(editor, 144, 10, 402, 46, 0, 1, 0, _ => { if (editing && !InputBlocked) PriceButtons(); });
            slider.wholeNumbers = true;
            void Adjust(string caption, int add, float x)
            {
                Ui.Button(editor, caption, x, 9, 58, 48, Look.Cream,
                    () => { if (!InputBlocked) slider.value += add; }, 19);
            }
            Adjust("-50", -50, 6); Adjust("-1", -1, 68);
            Adjust("+1", 1, 564); Adjust("+50", 50, 626);
            editor.gameObject.SetActive(false);
        }

        static string Rank(Player p, HoldemTable table)
        {
            if (table.Board.Count == 0) return HandValue.High(p.A) == HandValue.High(p.B) ? Lang.T("一对") : Lang.T("高牌");
            int score = HandValue.Score(p.A, p.B, table.Board);
            switch (HandValue.Kind(score))
            {
                case 8: return (score & 15) == 14 ? Lang.T("皇家同花顺") : Lang.T("同花顺");
                case 7: return Lang.T("四条");
                case 6: return Lang.T("葫芦");
                case 5: return Lang.T("同花");
                case 4: return Lang.T("顺子");
                case 3: return Lang.T("三条");
                case 2: return Lang.T("两对");
                case 1: return Lang.T("一对");
                default: return Lang.T("高牌");
            }
        }

        public override void Step(float dt)
        {
            // 框架在 Draw 后补上余额。把远端玩家的余额挪到胸前，避开立着的公共牌。
            if (alignPurses)
            {
                alignPurses=false;
                foreach (var p in t.Seats)
                {
                    if (p.Peer==Me.Peer) continue;
                    string key="purse"+p.Peer;
                    var text=Tags.Say(key);
                    if (text!=null) Tag(key,text,Far(p.Peer) ? Front(p.Peer,0,-.215f,.27f) :
                        Front(p.Peer,0,.105f,.088f),TagLook.Plain,.79f);
                }
            }
            base.Step(dt);
            stand.Step(dt);
            foreach (var puff in smoke.Values) puff.Step(dt);
            if (!InputBlocked && Now?.Stage == PartyStage.Play && t.Stage != Phase.End &&
                !smoke[Me.Peer].Busy && Keyboard.current?.qKey.wasPressedThisFrame == true)
                Setup.Do(HoldemGame.Smoke,0);
        }

        protected override void Draw(PartyState was)
        {
            var old = was?.Table as HoldemTable;
            t = (HoldemTable)Now.Table;
            alignPurses=true;
            mine = t.Of(Me.Peer);
            bool show = t.Stage == Phase.Show;
            bool ended = t.Stage == Phase.End;
            header.gameObject.SetActive(!ended);
            info.gameObject.SetActive(!ended && !t.Open);
            results.gameObject.SetActive(t.Open);
            if (t.Open) ShowHands();
            Turn(t.Actor);
            hint.gameObject.SetActive(!ended);
            stand.Show(t.Hand,t.Board,old!=null);
            if (old!=null && t.Board.Count>old.Board.Count) Play(PartySound.CardSlide);
            foreach (var p in t.Seats)
                if (p.Smokes != (old?.Of(p.Peer)?.Smokes ?? 0)) smoke[p.Peer].StartPuff();
            hand.text = Lang.F("第 {0} / 5 手", t.Hand);
            street.text = show ? (t.Open ? Lang.T("摊牌") : Lang.T("无需亮牌")) :
                t.Board.Count == 0 ? Lang.T("翻牌前") : t.Board.Count == 3 ? Lang.T("翻牌") :
                t.Board.Count == 4 ? Lang.T("转牌") : Lang.T("河牌");
            pot.text = Lang.F("底池 {0}", Chips.Say(show ? t.Paid : t.Pot));
            stack.text = Lang.F("手边 {0}", Chips.Say(mine.Stack));
            stake.text = show ? Lang.F("本手 {0}", Chips.Net(mine.Net)) : Lang.F("本轮已押 {0}", Chips.Say(mine.Bet));
            value.text = !mine.Dealt ? Lang.T("筹码不足，观战中") : mine.Fold ? Lang.T("已弃牌") : Rank(mine,t);
            On.Deck = Middle(-.28f, .12f);
            int center = t.Pot - t.Seats.Sum(s => s.Bet);
            On.Chips("pot", center, Middle(.182f, -.166f));
            for (int i = 0; i < t.Seats.Count; i++) Seat(t.Seats[i], i, old);
            if (show)
            {
                var winners = t.Seats.Where(s => s.Net > 0).ToList();
                if (winners.Count == 1) On.ChipsTo = Front(winners[0].Peer, 0, -.10f);
                if (old?.Stage != Phase.Show && mine.Net > 0) Play(PartySound.Win);
            }
            // 烟的同步也会重画桌面，只有轮次或可下注的条件变了才收起确认栏。
            if (old == null || t.Stage != Phase.Act || t.Actor != Me.Peer || old.Actor != t.Actor ||
                old.Hand != t.Hand || old.Board.Count != t.Board.Count || old.Price != t.Price ||
                old.Pot != t.Pot || old.CanRaise(old.Of(Me.Peer)) != t.CanRaise(mine))
                Controls();
        }

        // 斜着看的远端牌不易辨认，摊牌时把有资格比牌的底牌和净输赢列在同一行。
        void ShowHands()
        {
            Ui.Clear(results);
            var active = t.Seats.Where(s => s.Live).OrderByDescending(s => s.Net).ToList();
            const int width = 186;
            results.sizeDelta = new Vector2(active.Count * width + 10, 144);
            for (int i = 0; i < active.Count; i++)
            {
                var s = active[i];
                float x = 10 + i * width;
                var c = Ui.Rect(results, x, 6, 176, 132, s.Net > 0 ? FlowStyle.Green : FlowStyle.Night, 0, 8).transform;
                Ui.Label(c, Name(s.Peer), 5, 2, 166, 25, 20, FlowStyle.Cream, TextAnchor.MiddleCenter);
                PokerArt.Draw(c, s.A, 10, 32, 46, 0);
                PokerArt.Draw(c, s.B, 59, 32, 46, 0);
                Ui.Label(c, Chips.Net(s.Net), 106, 34, 69, 58, 20, FlowStyle.LampLight, TextAnchor.MiddleCenter);
                Ui.Label(c, Rank(s,t), 3, 101, 170, 28, 20, FlowStyle.Cream, TextAnchor.MiddleCenter);
            }
        }

        bool Far(int id) => Mathf.Abs(Mathf.DeltaAngle(Yaw(id),Yaw(Me.Peer))) >= 110;

        void Seat(Player p, int index, HoldemTable old)
        {
            int id = p.Peer;
            if (t.Stage == Phase.End) { Hold(id); return; }
            bool faceUp = t.Open && p.Live;
            if (p.Live && !faceUp) Hold(id, p.A, p.B);
            else Hold(id);
            if (faceUp)
            {
                On.Card("left" + id, p.A, Front(id,-.058f,.054f), Yaw(id), .91f);
                On.Card("right" + id, p.B, Front(id,.058f,.054f), Yaw(id), .91f);
            }
            if (!p.Dealt || p.Gone) return;
            if (t.Stage == Phase.Show)
            {
                if (p.Live && !faceUp && id != Me.Peer)
                    Tag("result"+id, Chips.Net(p.Net),
                        Far(id) ? Front(id,0,-.215f,.20f) : Front(id,0,.105f,.034f),p.Net >= 0 ? TagLook.Win : TagLook.Plain,.91f);
                return;
            }
            if (p.Fold) return;
            string marker = index == t.Button ? Lang.T("庄") : "";
            if (index == t.Small) marker += (marker == "" ? "" : " / ") + Lang.T("小盲");
            if (index == t.Big) marker = Lang.T("大盲");
            if (id == Me.Peer)
            {
                On.Chips("bet"+id,p.Bet,Front(id,.16f,.16f),Front(id,.16f,-.085f));
                if (marker != "") value.text += "   " + marker;
                return;
            }
            On.Chips("bet"+id,p.Bet,Front(id,.125f,.115f),Front(id,.125f,-.085f));
            string bet = p.Bet > 0 ? Chips.Say(p.Bet) : p.Acted ? Lang.T("已过牌") : "";
            if (p.Stack == 0) bet = Lang.T("全押中")+" "+bet;
            if (marker!="") bet=marker+(bet!="" ? "   "+bet : "");
            if (bet != "") Tag("wager"+id,bet,Far(id) ? Front(id,0,-.215f,.20f) : Front(id,0,.105f,.034f),
                id==t.Actor ? TagLook.Active : TagLook.Money,.83f);
            var before = old?.Of(id);
            if (before != null && old.Actor == id && t.Actor != id) Gesture(id,p.Total > before.Total ? PartyGesture.Push : PartyGesture.Tap);
        }

        void Controls()
        {
            editing = false;
            editor.gameObject.SetActive(false);
            if (t.Stage == Phase.End)
            {
                Bar.Set(t.Hand == HoldemGame.Hands ? Lang.T("五手打完了") : Lang.T("有筹码的玩家不足两位，提前结算"),false);
                return;
            }
            if (t.Stage == Phase.Show)
            {
                var wins = t.Seats.Where(s => s.Net > 0).ToList();
                Bar.Set(wins.Count == 1 ? Lang.F("{0} 赢下底池", Name(wins[0].Peer)) : Lang.T("平分底池"), mine.Net > 0);
                return;
            }
            if (t.Actor != Me.Peer)
            {
                Bar.Set(t.Stage == Phase.Deal ? Lang.T("正在发底牌") : t.Stage == Phase.Reveal ? Lang.T("正在翻公共牌") :
                    Lang.F("等 {0} 决定", Name(t.Actor)), false);
                return;
            }
            int call = t.Call(mine);
            bool all = call == mine.Stack;
            string say = call == 0 ? Lang.T("轮到你了") : all ? Lang.F("全押跟注 {0}",Chips.Say(call)) : Lang.F("跟注需补 {0}",Chips.Say(call));
            bool raise = t.CanRaise(mine);
            var match = new PartyButton('1',call == 0 ? Lang.T("过牌") : Lang.F("跟注 {0}",Chips.Say(call)),HoldemGame.Match,0,Look.Lamp);
            if (all) match.Do = () => Bar.Set(say, true,
                new PartyButton('C',Lang.T("取消"),0){ Do = Controls },
                new PartyButton('E',Lang.T("全押|德州"),HoldemGame.Match,0,Look.Brick));
            Bar.Set(say,true, match,
                new PartyButton('2',Lang.T("弃牌"),HoldemGame.Fold),
                new PartyButton('3',t.Price == 0 ? Lang.T("下注") : Lang.T("加注"),0){On = raise && mine.Max >= t.Minimum, Do = () => Edit(false)},
                new PartyButton('4',Lang.T("全押|德州"),0,0,Look.Brick){On = raise, Do = () => Edit(true)});
        }

        void Edit(bool all)
        {
            if (InputBlocked || t.Actor != Me.Peer || !t.CanRaise(mine)) return;
            editing = false;
            slider.minValue = 0;
            slider.maxValue = mine.Max;
            slider.minValue = Mathf.Min(mine.Max,t.Minimum);
            slider.SetValueWithoutNotify(all ? mine.Max : slider.minValue);
            editing = true;
            editor.gameObject.SetActive(slider.maxValue > slider.minValue);
            PriceButtons();
        }

        void PriceButtons()
        {
            int n = (int)slider.value;
            int full = t.Pot + t.Call(mine);
            PartyButton Preset(char key, string label, int target) =>
                new PartyButton(key,label,0){Do = () => slider.value = Mathf.Clamp(target,slider.minValue,slider.maxValue)};
            string action = n == mine.Max ? Lang.F("全押到 {0}",Chips.Say(n)) :
                t.Price == 0 ? Lang.T("确认下注") : Lang.F("加注到 {0}", Chips.Say(n));
            Bar.Set(Lang.F("本轮押到 {0}，再放 {1}",Chips.Say(n),Chips.Say(n-mine.Bet)), true,
                new PartyButton('C',Lang.T("取消"),0){Do = Controls},
                Preset('A',Lang.T("最小"),t.Minimum),
                Preset('S',Lang.T("半池"),t.Price + full/2),
                Preset('D',Lang.T("满池"),t.Price + full),
                new PartyButton('E',action,HoldemGame.RaiseTo,n,n == mine.Max ? Look.Brick : Look.Lamp));
        }
    }
}
