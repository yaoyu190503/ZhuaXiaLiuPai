using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>
    /// 选玩什么：左边挑游戏，右边挑在哪里打、几把椅子、要不要电脑补位，然后叫大家一起坐下。
    /// 谁都可以叫，不用等房主。选过的下次还在。
    /// </summary>
    public sealed class GamePage : Page
    {
        string game; readonly List<(PawsButton Button, System.Func<bool> On)> picks = new List<(PawsButton, System.Func<bool>)>(); RectTransform side; PawsButton go, bots; Text note; readonly Dictionary<int, PawsButton> seats = new Dictionary<int, PawsButton>(); string shown; RectTransform list;
        /// <summary>左边一页放几个；从第几页看起。</summary>
        const int PerPage = 5; int leaf;
        /// <summary>二十一点的图标：一张 A、一张 J，正好二十一点。</summary>
        static readonly CardSheet TwentyArt = new CardSheet(CardSheet.Standard.Picture, 13, 4, -1, x => x, 13, 10);
        static GameSettings Last => GameSettings.Current; RoomState Room => App.Rooms.Room;
        /// <summary>从哪张桌子、哪扇门过来的，就先替你选好。</summary>
        public GamePage(string gameId = "", string place = "") { game = GameCatalog.Find(gameId).Id; if (place != "") Last.Place = place; }

        public override void Build()
        {
            Veil(); picks.Clear(); var c = Ui.Card(Root, 100, 64, 1400, 772, FlowStyle.NightDeep, "Games"); Ui.Title(c, Lang.T("今晚玩什么？"), 36, 14, 700, 80, 50, FlowStyle.Cream); Ui.Seal(c, Lang.T("挑桌"), 1300, 20, 42); Ui.Button(c, Lang.T("← 回大堂"), 1040, 26, 230, 56, Look.Night, GoBack, 24, "Back");
            leaf = Mathf.Max(0, GameCatalog.All.ToList().FindIndex(g => g.Id == game)) / PerPage; list = Ui.Box(c, "List", 36, 112, 420, 640); List();
            side = Ui.Box(c, "Side", 492, 104, 850, 636); Side(); App.Rooms.Changed += Refresh; Refresh();
        }
        public override void Closed() => App.Rooms.Changed -= Refresh;

        /// <summary>左边那一排游戏。三个以内一张张大的；多了就矮一点，再多就翻页。</summary>
        void List()
        {
            Ui.Clear(list); picks.RemoveAll(p => p.Button == null || p.Button.name.StartsWith("Game_")); int all = GameCatalog.All.Count, pages = (all + PerPage - 1) / PerPage, n = pages > 1 ? PerPage : all; float step = Mathf.Min(206, (pages > 1 ? 572f : 618f) / n), h = step - (step > 200 ? 18 : 12); bool big = h > 160;
            for (int i = 0; i < PerPage && leaf * PerPage + i < all; i++)
            {
                var g = GameCatalog.All[leaf * PerPage + i]; var b = Ui.Button(list, null, 0, i * step, 420, h, Look.Card, () => { game = g.Id; Side(); Refresh(); }, 30, "Game_" + g.Id); picks.Add((b, () => game == g.Id)); if (g.Id == game || First == null) First = b; float k = Mathf.Min(1, (h - 20) / 168), mid = h / 2;
                Ui.Rect(b.Body, 10, 10, 122, h - 20, g.Ready ? FlowStyle.BrickDeep : FlowStyle.Dusk, 4, 7); if (g.Id == GameCatalog.Paws) Ui.Paw(b.Body, 71 - 43 * k, mid - 44 * k, 86 * k, FlowStyle.Cream, 3); else if ((g.Rules?.Cards ?? (g.Id == GameCatalog.Blackjack ? TwentyArt : null)) is CardSheet own && own.Samples.Length > 1) { PokerArt.Draw(b.Body, own.Samples[0], 71 - 46 * k, mid - 48 * k, 60 * k, 10, own); PokerArt.Draw(b.Body, own.Samples[1], 71 - 12 * k, mid - 42 * k, 60 * k, -10, own); } else { Ui.CardBack(b.Body, 71 - 41 * k, mid - 48 * k, 62 * k, 12); Ui.CardBack(b.Body, 71 - 17 * k, mid - 44 * k, 62 * k, -10); }
                Ui.Label(b.Body, Lang.T(g.Name), 148, big ? 18 : h * .08f, 258, big ? 50 : 40, big ? 33 : 28, FlowStyle.Ink); string many = g.Ready ? Lang.F("{0}–{1} 人", g.Min, g.Max) : Lang.T("还在筹备"); var ink = g.Ready ? FlowStyle.Ink : FlowStyle.Brick; if (big) { Ui.Para(b.Body, Lang.T(g.Hint), 148, 70, 258, 62, 21, FlowStyle.BrickDeep); Ui.Label(b.Body, many, 148, 136, 258, 36, 21, ink); } else { Ui.Label(b.Body, Lang.T(g.Hint), 148, h * .08f + 40, 262, 30, 19, FlowStyle.BrickDeep); Ui.Label(b.Body, many, 148, h - 38, 258, 30, 18, ink); }
            }
            if (pages < 2) return; Ui.Button(list, "◀", 0, 578, 120, 50, Look.Night, () => Turn(-1), 24, "PagePrev").interactable = leaf > 0; Ui.Label(list, (leaf + 1) + " / " + pages, 130, 578, 160, 50, 23, FlowStyle.CreamDim, TextAnchor.MiddleCenter); Ui.Button(list, "▶", 300, 578, 120, 50, Look.Night, () => Turn(1), 24, "PageNext").interactable = leaf < pages - 1;
        }
        void Turn(int by) { leaf += by; List(); Refresh(); }

        void Side()
        {
            Ui.Clear(side); picks.RemoveAll(p => p.Button == null || !p.Button.name.StartsWith("Game_")); seats.Clear(); go = bots = null; note = null; var g = GameCatalog.Find(game);
            if (!g.Ready)
            {
                Ui.Title(side, Lang.T(g.Name), 0, 60, 840, 110, 74, FlowStyle.Cream, TextAnchor.MiddleCenter, 7); Ui.Label(side, Lang.T(g.Hint), 0, 176, 840, 50, 28, FlowStyle.LampLight, TextAnchor.MiddleCenter);
                Ui.CardBack(side, 290, 270, 116, 16); Ui.CardBack(side, 362, 258, 116, 0); Ui.CardBack(side, 434, 270, 116, -16); Ui.Para(side, Lang.T("规则还没做好。\n做好以后，就在桌游大桌上开。"), 90, 480, 660, 100, 27, FlowStyle.Cream, TextAnchor.MiddleCenter); return;
            }
            if (g.Id == GameCatalog.Blackjack) { Twenty(); return; } if (g.Rules != null) { Plugged(g.Rules); return; }
            Ui.Title(side, Lang.T("在哪里打"), 0, 0, 500, 48, 31, FlowStyle.Cream, TextAnchor.MiddleLeft, 4); const float w = 160, gap = 11;
            for (int i = 0; i < PlaceCatalog.Choices.Count; i++)
            {
                var p = PlaceCatalog.Choices[i]; var b = Ui.Button(side, null, i * (w + gap), 54, w, 152, Look.Card, () => { Last.Place = p.Id; Refresh(); }, 24, "Place_" + p.Id); picks.Add((b, () => Last.Place == p.Id)); Ui.Rect(b.Body, 8, 8, w - 16, 92, FlowStyle.NightDeep, 4, 6); var pic = Resources.Load<Texture2D>("Paws/Places/" + p.Id);
                if (pic != null) { var o = Ui.Box(b.Body, "Photo", 12, 12, w - 24, 84).gameObject.AddComponent<RawImage>(); o.texture = pic; o.uvRect = new Rect(.08f, 0, .84f, 1); o.raycastTarget = false; } else Ui.Badge(b.Body, "?", w / 2 - 32, 22, 64, true, 38);
                Ui.Label(b.Body, p.Name, 6, 102, w - 12, 44, 21, FlowStyle.Ink, TextAnchor.MiddleCenter);
            }
            Ui.Title(side, Lang.T("几个座位"), 0, 226, 400, 48, 31, FlowStyle.Cream, TextAnchor.MiddleLeft, 4); for (int n = g.Min; n <= g.Max; n++) { int k = n; var b = seats[n] = Ui.Button(side, Lang.F("{0} 人桌", n), (n - g.Min) * 146, 282, 134, 66, Look.Cream, () => { Last.Seats = k; Refresh(); }, 25, "Seats" + n); picks.Add((b, () => Seats == k)); }
            bots = Ui.Button(side, " ", 500, 282, 344, 66, Look.Cream, () => { Last.Bots = !Last.Bots; Refresh(); }, 25, "Bots"); picks.Add((bots, () => Last.Bots));
            Ui.Rect(side, 0, 374, 844, 96, new Color(.08f, .07f, .11f, .75f), 0, 8, "Note"); note = Ui.Para(side, "", 24, 380, 796, 84, 23, FlowStyle.Cream, TextAnchor.MiddleLeft);
            go = Ui.Button(side, " ", 0, 490, 844, 124, Look.Lamp, Go, 44, "Go");
        }
        /// <summary>二十一点就在大堂那张桌上打：不挑地方，也不用凑人，先把规矩说清楚。</summary>
        void Twenty()
        {
            Ui.Title(side, Lang.T("就在大堂那张桌上打"), 0, 0, 840, 48, 31, FlowStyle.Cream, TextAnchor.MiddleLeft, 4); var c = Ui.Rect(side, 0, 58, 844, 296, new Color(.08f, .07f, .11f, .75f), 0, 8, "Rules21"); float y = 14;
            foreach (string s in new[] { Lang.T("和大象庄家比，谁离 21 点近谁赢，超过 21 点就输。"), Lang.T("J、Q、K 都算 10 点，A 算 1 点或者 11 点。"), Lang.T("头两张就是 21 点，叫黑杰克，赔一倍半。"), Lang.T("庄家不到 17 点必须要牌，到了 17 点就停。"), Lang.F("每人进大堂领 {0} 筹码，打五手看一次名次，随时能坐下，随时能走。", Chips.Say(Chips.Start)) }) { Ui.Oval(c.transform, 22, y + 14, 12, 12, FlowStyle.Lamp, 0, "Dot"); Ui.Para(c.transform, s, 50, y, 540, 56, 22, FlowStyle.Cream); y += 55; }
            PokerArt.Draw(c.transform, 12 + 13, 700, 60, 116, -12); PokerArt.Draw(c.transform, 0, 610, 78, 116, 8); Ui.Rect(side, 0, 374, 844, 96, new Color(.08f, .07f, .11f, .75f), 0, 8, "Note"); note = Ui.Para(side, "", 24, 380, 796, 84, 23, FlowStyle.Cream, TextAnchor.MiddleLeft); go = Ui.Button(side, " ", 0, 490, 844, 124, Look.Lamp, Go, 44, "Go");
        }
        /// <summary>接进来的小游戏：怎么玩、在哪里打、几个座位、要不要电脑补位。</summary>
        void Plugged(PartyRules g)
        {
            Ui.Title(side, Lang.T("怎么玩"), 0, 0, 500, 44, 30, FlowStyle.Cream, TextAnchor.MiddleLeft, 4); var c = Ui.Rect(side, 0, 48, 844, 22 + g.Guide.Count * 35, new Color(.08f, .07f, .11f, .75f), 0, 8, "Guide"); for (int i = 0; i < g.Guide.Count; i++) { Ui.Oval(c.transform, 22, 23 + i * 35, 11, 11, FlowStyle.Lamp, 0, "Dot"); Ui.Label(c.transform, g.Guide[i], 48, 11 + i * 35, 780, 35, 22, FlowStyle.Cream, TextAnchor.MiddleLeft, false); }
            float y = 262; if (g.UsesPlace) { const float w = 160, gap = 11; for (int i = 0; i < PlaceCatalog.Choices.Count; i++) { var p = PlaceCatalog.Choices[i]; var b = Ui.Button(side, p.Name, i * (w + gap), y, w, 62, Look.Cream, () => { Last.Place = p.Id; Refresh(); }, 23, "Place_" + p.Id); picks.Add((b, () => Last.Place == p.Id)); } y += 76; }
            int n = g.Max - g.Min + 1; float sw = Mathf.Min(134, (490f - 10 * (n - 1)) / n); for (int k = g.Min; k <= g.Max; k++) { int s = k; var b = seats[k] = Ui.Button(side, Lang.F("{0} 人桌", k), (k - g.Min) * (sw + 10), y, sw, 62, Look.Cream, () => { Last.Seats = s; Refresh(); }, 23, "Seats" + k); picks.Add((b, () => Seats == s)); }
            bots = Ui.Button(side, " ", 500, y, 344, 62, Look.Cream, () => { Last.Bots = !Last.Bots; Refresh(); }, 25, "Bots"); picks.Add((bots, () => Last.Bots)); y += 78; Ui.Rect(side, 0, y, 844, 74, new Color(.08f, .07f, .11f, .75f), 0, 8, "Note"); note = Ui.Para(side, "", 24, y + 4, 796, 66, 22, FlowStyle.Cream, TextAnchor.MiddleLeft); y += 88; go = Ui.Button(side, " ", 0, y, 844, Mathf.Min(124, 622 - y), Look.Lamp, Go, 42, "Go");
        }
        /// <summary>人多了，小桌子坐不下，就换大一点的。</summary>
        int Seats => game == GameCatalog.Blackjack ? TwentyTable.Chairs : Mathf.Clamp(Last.Seats, Mathf.Max(GameCatalog.Find(game).Min, Room != null ? Room.Players.Count : 1), GameCatalog.Find(game).Max);

        void Refresh()
        {
            if (Room == null) return; int people = Room.Players.Count; foreach (var s in seats) { s.Value.interactable = s.Key >= people; } foreach (var p in picks) { p.Button.Chosen = p.On(); p.Button.Repaint(); } if (go == null) return; if (game == GameCatalog.Blackjack) { Say21(people); return; }
            bots.Label.text = Last.Bots ? Lang.T("电脑补位：开") : Lang.T("电脑补位：关"); var can = Room.CanCall(game, Seats, Last.Bots); go.interactable = can.Ok; go.Label.text = people > 1 ? Lang.T("叫大家坐下") : Lang.T("坐下开一局"); go.Repaint();
            note.text = Ui.Glue(Room.Phase == RoomPhase.InGame ? Lang.T("上一局还没收，等房主回来") : Room.Phase == RoomPhase.Countdown ? Lang.T("已经有人叫大家坐下了，马上入座。") : can.Error == RoomError.NotEnoughPlayers ? Lang.F("不要电脑补位的话，至少要 {0} 个人，现在有 {1} 个。", GameCatalog.Find(game).Min, people)
                : people == 1 && GameCatalog.Find(game).Rules != null ? Lang.T("大堂里只有你。现在就能开，别的座位都由电脑坐。") : people == 1 ? Lang.F("大堂里只有你。现在就能开，别的座位都由电脑坐。最先出完牌的赢，别人每剩一张付 {0} 筹码。", Chips.PerCard) : !Last.Bots ? Lang.F("就你们 {0} 个人打，空椅子撤走。数 5 秒一起入座，没好的人可以喊等一下。", people) : Seats > people ? Lang.F("你们 {0} 个人，再加 {1} 个电脑。数 5 秒一起入座，没好的人可以喊等一下。", people, Seats - people) : Lang.F("你们 {0} 个人正好坐满。数 5 秒一起入座，没好的人可以喊等一下。", people));
        }
        void Say21(int people)
        {
            var can = Room.CanCall(game, Seats, true); go.interactable = can.Ok; go.Label.text = people > 1 ? Lang.T("叫大家坐下") : Lang.T("去坐下"); go.Repaint(); note.text = Ui.Glue(Room.Phase == RoomPhase.InGame ? Lang.T("上一局还没收，等房主回来") : Room.Phase == RoomPhase.Countdown ? Lang.T("已经有人叫大家坐下了，马上入座。") : people > 1 ? Lang.T("数 5 秒，大家都坐到桌边。不想玩的人按空格就能起来。") : Lang.T("一个人也能和庄家打。也可以自己走到桌边按空格坐下。"));
        }
        void Go() { bool cards = game == GameCatalog.Blackjack; int seats = Seats; if (!cards) Last.Seats = seats; App.SaveSettings(); /* 存的时候会改成 4 到 6，两三人桌要用存之前的数 */ var r = App.Rooms.Call(game, Last.Place, seats, cards || Last.Bots); if (r.Ok) App.Home(); else { App.Toast(r.Reason); Refresh(); } }
        public override void GoBack() { App.SaveSettings(); App.Home(); }
    }

    /// <summary>前台：房间码、都有谁、坐几号座、请人出去。</summary>
    public sealed class DeskPage : Page
    {
        sealed class SeatView { public RectTransform Box; public string Key; }
        readonly List<SeatView> seats = new List<SeatView>(); Text code, notes; RectTransform doors; PawsButton games; bool hidden; int shownNotes = -1;
        RoomState Room => App.Rooms.Room;

        public override void Build()
        {
            var r = Room; Scene(FlowStyle.Night, 800, 100, -8, 1.0f, 772); Header(Lang.T("前台"), Lang.T("入住"), Lang.T("← 回大堂")); seats.Clear(); shownNotes = -1;
            int cols = r.SeatCount == 4 ? 2 : 3; float w = 326, h = 316, gap = 20, low = 14, left = 60 + (3 * w + 2 * gap - cols * w - (cols - 1) * gap) / 2;
            for (int i = 0; i < r.SeatCount; i++)
            {
                int row = i / cols, inRow = Mathf.Min(cols, r.SeatCount - row * cols); float pad = (cols - inRow) * (w + gap) / 2;
                seats.Add(new SeatView { Box = Ui.Box(Root, "Seat" + (i + 1), left + pad + i % cols * (w + gap), 134 + row * (h + low), w, h) });
            }
            bool mine = App.Rooms.IsOnline && r.IAmHost; float cut = mine ? 74 : 0; doors = null; code = null; if (mine) { doors = Ui.Box(Root, "Doors", 1110, 134, 440, 250); DrawDoors(); } else Entry(r);
            var log = Ui.Card(Root, 1110, 326 + cut, 440, 236 - cut, FlowStyle.NightDeep, "Log"); notes = Ui.Label(log, "", 22, 8, 376, 196 - cut, 20, FlowStyle.Cream, TextAnchor.LowerLeft, false);
            First = games = Ui.Button(Root, Lang.T("挑个游戏"), 1110, 578, 440, 88, Look.Lamp, () => App.Show(new GamePage()), 34, "Games"); Ui.Button(Root, Lang.T("换动物、改名字"), 1110, 682, 440, 64, Look.Cream, () => App.Show(new ProfilePage(true)), 26, "Btn_改资料");
            Ui.Button(Root, Lang.T("离开大酒店"), 1110, 762, 440, 58, Look.Night, App.AskLeaveHall, 24, "Leave"); App.Rooms.Changed += Refresh; Refresh();
        }

        /// <summary>联机的房主看到的：从哪个网络进来，用哪个码。同一个 Wi-Fi 一个，虚拟局域网一个。</summary>
        void DrawDoors()
        {
            Ui.Clear(doors); var c = Ui.Card(doors, 0, 0, 440, 250, FlowStyle.Dusk, "Code"); var all = Room.Doors; var near = all.Where(d => !d.Far).ToList(); var far = all.Where(d => d.Far).ToList(); var show = near.Take(far.Count > 0 ? 1 : 2).Concat(far.Take(near.Count > 0 ? 1 : 2)).ToList(); float y = 6;
            foreach (var d in show) { Ui.Label(c, d.Label + "　" + d.Address, 22, y, 380, 30, 19, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false); string code = d.Code != "" ? d.Code : Lang.T("填地址"); Ui.Label(c, hidden ? "••• •••" : code, 22, y + 28, 250, 54, 43, FlowStyle.LampLight); string give = d.Code != "" ? d.Code : d.Address; Ui.Button(c, Lang.T("复制"), 288, y + 32, 112, 46, Look.Cream, () => { GUIUtility.systemCopyBuffer = give; App.Toast(Lang.F(d.Far ? /*zh*/"已复制 {0}，发给不在一起的朋友" : /*zh*/"已复制 {0}，发给同一个 Wi-Fi 的朋友", hidden ? Lang.T("房间码") : give)); }, 22, "Copy" + (d.Far ? "Far" : "Near")); y += 88; }
            if (show.Count < 2) Ui.Para(c, show.Count == 0 ? Lang.T("没找到网络。先连上 Wi-Fi，再点“刷新网络”。") : far.Count == 0 ? Lang.T("朋友不在一起？大家先开同一个虚拟局域网软件，再点“刷新网络”，会多出一个码。") : Lang.T("同一个 Wi-Fi 的朋友，也可以用上面这个码。"), 22, y + 4, 380, 80, 20, FlowStyle.Cream);
            Ui.Button(c, Lang.T("刷新网络"), 22, 186, 184, 40, Look.Night, () => { App.Rooms.FindDoors(); DrawDoors(); App.Toast(Lang.F("看过了，现在有 {0} 个网络能进来", Room.Doors.Count)); }, 20, "FindDoors"); Ui.Button(c, hidden ? Lang.T("显示房间码") : Lang.T("隐藏房间码"), 216, 186, 184, 40, Look.Night, () => { hidden = !hidden; DrawDoors(); }, 20, "Hide");
        }
        /// <summary>这个房间的码：演示房间的，或者联机时自己填着进来的那个。</summary>
        void Entry(RoomState r)
        {
            var info = Ui.Card(Root, 1110, 134, 440, 176, FlowStyle.Dusk, "Code"); bool open = r.Access == RoomAccess.Code; Ui.Label(info, open ? Lang.T("房间码") : Lang.T("怎么进来"), 22, 8, 220, 34, 21, FlowStyle.CreamDim); code = Ui.Label(info, "", 22, 38, 370, 58, 46, FlowStyle.LampLight);
            if (!open) Ui.Label(info, Lang.T("这桌不收房间码，邀请要等联机版"), 22, 98, 380, 46, 21, FlowStyle.Cream, TextAnchor.MiddleLeft, false);
            else Ui.Button(info, Lang.T("复制"), 22, 98, 180, 46, Look.Cream, () => { GUIUtility.systemCopyBuffer = Room.Code; App.Toast(Lang.F("已复制房间码 {0}", Room.Code)); }, 22); PawsButton hide = null; if (open) hide = Ui.Button(info, Lang.T("隐藏"), 214, 98, 180, 46, Look.Night, () => { hidden = !hidden; hide.Label.text = hidden ? Lang.T("显示") : Lang.T("隐藏"); Refresh(); }, 22, "Hide");
        }
        public override void Closed() => App.Rooms.Changed -= Refresh;
        void Try(RoomReply r) { if (!r.Ok) App.Toast(r.Reason); }

        void Refresh()
        {
            var r = Room; if (r == null || r.Me == null) return; for (int i = 0; i < seats.Count; i++) DrawSeat(i);
            if (code != null) code.text = r.Access == RoomAccess.InviteOnly ? Lang.T("仅限邀请") : hidden ? "••• •••" : r.Code != "" ? r.Code : Lang.T("填地址进来的"); games.interactable = r.Phase == RoomPhase.Lobby; games.Repaint(); Notes();
        }
        void Notes() { if (shownNotes == App.Notes.Count && shownNotes < 30) return; shownNotes = App.Notes.Count; notes.text = App.Notes.Count == 0 ? Lang.T("灯都亮着，等人来。") : string.Join("\n", App.Notes.Skip(Mathf.Max(0, App.Notes.Count - (doors != null ? 5 : 7)))); }

        void DrawSeat(int i)
        {
            var r = Room; if (i >= r.SeatCount) return; var v = seats[i]; var p = r.At(i); bool swap = p == null && r.Phase != RoomPhase.InGame, other = p != null && !p.IsLocal, kick = other && r.IAmHost && r.Phase != RoomPhase.InGame, can = other && r.Phase != RoomPhase.InGame && r.Me.Chips - App.Rooms.Twenty.Held(r.Me.Peer) >= Chips.Kinds[0];
            string key = p == null ? "-" + swap : r.DisplayName(p) + "|" + p.AnimalId + p.IsHost + p.IsLocal + kick + can + p.Look.Key + p.Chips + "," + p.Debt; if (key == v.Key) return; v.Key = key; Ui.Clear(v.Box); float w = v.Box.sizeDelta.x, h = v.Box.sizeDelta.y;
            if (p == null)
            {
                var e = Ui.Rect(v.Box, 0, 0, w, h, new Color(.09f, .12f, .22f, .92f), 5, 14); e.Line = FlowStyle.BackBlue; Ui.Badge(v.Box, (i + 1).ToString(), 20, 18, 52, i % 2 == 0, 27); Ui.Paw(v.Box, w / 2 - 42, 72, 84, FlowStyle.BackBlue, 0); Ui.Label(v.Box, Lang.T("空着"), 0, 164, w, 40, 25, FlowStyle.SkyBlue, TextAnchor.MiddleCenter);
                Ui.Button(v.Box, Lang.T("坐这里"), w / 2 - 90, 222, 180, 52, Look.Night, () => Try(App.Rooms.MoveTo(i)), 23, "Sit" + i).interactable = swap; return;
            }
            var a = AnimalCatalog.Find(p.AnimalId); var c = Ui.Card(v.Box, 0, 0, w, h, p.IsLocal ? FlowStyle.LampDeep : FlowStyle.Green); float iw = w - 24;
            AnimalPortrait.Draw(c, a, iw / 2 - 84, 6, 168, false, p.Look); Ui.Badge(c, (i + 1).ToString(), 10, 10, 52, i % 2 == 0, 27); if (p.IsHost) Ui.Seal(c, Lang.T("房主"), iw - 48, 12, 33, 3);
            Ui.Rect(c, 0, 176, iw, h - 24 - 176, FlowStyle.Wood, 5, 6); Ui.Label(c, p.IsLocal ? Lang.F("{0}（你）", r.DisplayName(p)) : r.DisplayName(p), 14, 179, iw - 28, 38, 26, FlowStyle.Cream);
            Ui.Label(c, Lang.F("筹码 {0}", Chips.Say(p.Chips)) + (p.Debt > 0 && !p.IsLocal ? Lang.F("（欠 {0}）", Chips.Say(p.Debt)) : ""), 14, 215, iw - 28, 32, 21, FlowStyle.LampLight, TextAnchor.MiddleLeft, false); if (p.IsLocal) Ui.Label(c, p.Debt > 0 ? Lang.F("已经借过了，欠酒店 {0}", Chips.Say(p.Debt)) : Lang.F("输光了还能借一次 {0}", Chips.Say(Chips.Loan)), 14, 248, iw - 28, 32, 19, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false);
            if (other) Ui.Button(c, Lang.T("送筹码"), 12, 248, kick ? iw - 124 : iw - 24, 38, Look.Lamp, () => AskGive(p.Peer), 20, "Give" + i).interactable = can;
            if (kick) Ui.Button(c, Lang.T("请走"), iw - 104, 248, 92, 38, Look.Brick, () => App.Ask(Lang.F("请走{0}？", r.DisplayName(p)), Lang.T("这个座位会空出来，倒计时也会停。"), (Lang.T("请走"), Look.Brick, () => { if (Room != null && Room.At(i) == p) Try(App.Rooms.Kick(i)); }), (Lang.T("算了"), Look.Night, null)), 18, "Kick" + i);
        }
        /// <summary>送多少。只列送得起的；送出去就是对方的，不用还。</summary>
        void AskGive(int peer)
        {
            var r = Room; var p = r?.Players.FirstOrDefault(x => x.Peer == peer); if (p == null) return; int have = r.Me.Chips - App.Rooms.Twenty.Held(r.Me.Peer); var picks = Chips.Kinds.Where(n => n <= have).Select(n => (Chips.Say(n), Look.Lamp, (System.Action)(() => Try(App.Rooms.Give(peer, n))))).ToList(); picks.Add((Lang.T("算了"), Look.Night, null));
            App.Ask(Lang.F("送筹码给 {0}", r.DisplayName(p)), Lang.F("你手里有 {0}，对方有 {1}。", Chips.Say(r.Me.Chips), Chips.Say(p.Chips)) + "\n" + Lang.T("送出去就是对方的了，不用还。"), picks.ToArray());
        }
        public override void Tick(float dt) { if (Room != null) Notes(); }
        public override void GoBack() => App.Home();
    }

    /// <summary>在大堂里按 Esc：左边是去哪，右边是怎么走。</summary>
    public sealed class HallMenuPage : Page
    {
        public override void Build()
        {
            Veil(); var c = Ui.Card(Root, 270, 96, 520, 700, FlowStyle.NightDeep, "Menu"); Ui.Title(c, Lang.T("爪下大酒店"), 36, 16, 360, 76, 42, FlowStyle.Cream); Ui.Seal(c, Lang.T("打烊"), 420, 20, 42); float y = 112;
            void B(string text, Look look, System.Action click, string name, float h = 72) { var b = Ui.Button(c, text, 38, y, 420, h, look, click, 28, name); if (First == null) First = b; y += h + 13; }
            First = null; B(Lang.T("接着走"), Look.Lamp, App.Home, "Stay", 84); B(Lang.T("挑个游戏"), Look.Cream, () => App.Show(new GamePage()), "Games"); B(Lang.T("前台：房间码和客人"), Look.Cream, () => App.Show(new DeskPage()), "Desk"); B(Lang.T("玩法介绍"), Look.Cream, () => App.Show(new CardsPage(() => App.Show(new HallMenuPage()))), "Guide");
            B(Lang.T("设置"), Look.Night, () => App.Show(new SettingsPage(() => App.Show(new HallMenuPage()))), "Btn_设置"); B(Lang.T("离开大酒店"), Look.Brick, App.AskLeaveHall, "Leave");

            var k = Ui.Card(Root, 830, 96, 500, 700, FlowStyle.Dusk, "Keys"); Ui.Label(k, Lang.T("在大堂里"), 34, 18, 400, 50, 31, FlowStyle.LampLight); y = 84;
            void Key(string cap, string what, float w = 92) { var r = Ui.Rect(k, 34, y, w, 46, FlowStyle.Cream, 4, 7); Ui.Label(r.transform, cap, 4, 0, w - 8, 46, 23, FlowStyle.Ink, TextAnchor.MiddleCenter); Ui.Label(k, what, 34 + w + 18, y, 418 - w, 46, 24, FlowStyle.Cream); y += 53; }
            Key("W A S D", Lang.T("走路"), 142); Key("Shift", Lang.T("按住跑起来"), 142); Key(Lang.T("鼠标"), Lang.T("看四周"), 142); Key("E", Lang.T("用面前的东西"), 142); Key(Lang.T("空格"), Lang.T("跳；跟前有位子就坐下"), 142); Key("Q", Lang.T("抽烟，再按一次掐掉"), 142); Key("G", Lang.T("随时挑个游戏"), 142); Key("Tab", Lang.T("看房间码和客人"), 142); Key("X", Lang.T("数着时喊等一下"), 142); Key("M", Lang.T("开语音、静音"), 142); Key("Esc", Lang.T("这个菜单"), 142);
        }
        public override void GoBack() => App.Home();
    }

    /// <summary>有人叫大家坐下时，画面最上面的那条：谁叫的、玩什么、在哪里、还有几秒。哪一页都看得到。</summary>
    public sealed class CallBanner
    {
        readonly FlowApp app; readonly RectTransform box; readonly Text who, what, num; readonly PawsButton hold; string shown;
        public bool Showing => box.gameObject.activeSelf;
        public CallBanner(FlowApp a)
        {
            app = a; var r = Ui.Rect(a.TopLayer, 0, 0, 860, 104, FlowStyle.BrickDeep, 5, 12, "CallBanner"); r.Line = FlowStyle.Lamp; r.Shadow = new Color(.04f, .03f, .06f, .7f); box = r.rectTransform; box.anchorMin = box.anchorMax = box.pivot = new Vector2(.5f, 1); box.anchoredPosition = new Vector2(0, -18);
            num = Ui.Badge(box, "5", 18, 14, 76, true, 46); who = Ui.Label(box, "", 116, 10, 500, 46, 28, FlowStyle.LampLight); what = Ui.Label(box, "", 116, 54, 500, 38, 22, FlowStyle.Cream, TextAnchor.MiddleLeft, false); hold = Ui.Button(box, " ", 632, 22, 210, 60, Look.Cream, a.Hold, 24, "Hold"); box.gameObject.SetActive(false);
        }
        public void Tick(float dt)
        {
            var r = app.Rooms.Room; bool on = r != null && r.Phase == RoomPhase.Countdown && r.Players.Count > 1; if (box.gameObject.activeSelf != on) box.gameObject.SetActive(on); if (!on) { shown = null; return; }
            num.text = Mathf.Max(1, Mathf.CeilToInt(r.CountdownLeft)).ToString(); string key = r.Caller + r.Game + r.Place + r.Chairs + Lang.Now; if (key == shown) return; shown = key; var by = r.CalledBy;
            who.text = by == null || by.IsLocal ? Lang.T("你叫大家坐下") : Lang.F(/*zh*/"{0} 叫大家坐下", r.DisplayName(by)); var g = GameCatalog.Find(r.Game); what.text = Lang.T(g.Name) + (g.Rules != null && !g.Rules.UsesPlace ? "" : "　·　" + PlaceCatalog.NameOf(r.Place)); hold.Label.text = Lang.T("X　等一下");
        }
    }
}
