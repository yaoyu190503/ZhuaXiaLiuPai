using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>创建房间：几个座位、怎么加入。</summary>
    public sealed class CreatePage : Page
    {
        int seats = RoomState.MaxPlayers; RoomAccess access = RoomAccess.Code; readonly List<PawsButton> seatBtns = new List<PawsButton>(); PawsButton byCode, byInvite, go; Text note;
        public override void Build()
        {
            Scene(FlowStyle.Green, 1180, 132, -14, 1.15f, 770); Header(Lang.T("开一桌"), Lang.T("开桌"));
            Ui.Title(Root, Lang.T("几个座位"), 130, 140, 400, 60, 34, FlowStyle.Cream, TextAnchor.MiddleLeft, 4); seatBtns.Clear();
            for (int i = 0; i < 3; i++)
            {
                int n = 4 + i; var b = Ui.Button(Root, null, 130 + i * 300, 206, 276, 318, Look.Card, () => { seats = n; Refresh(); }, 30, "Seats" + n); seatBtns.Add(b); if (n == seats) First = b;
                Ui.Rect(b.Body, 12, 12, 252, 230, FlowStyle.NightDeep, 4, 8); Ui.Oval(b.Body, 83, 72, 110, 110, FlowStyle.WoodLight, 5); Ui.Oval(b.Body, 108, 97, 60, 60, FlowStyle.Lamp, 0);
                for (int k = 0; k < n; k++) { float a = Mathf.PI * 2 * k / n - Mathf.PI / 2; Ui.Paw(b.Body, 138 + Mathf.Cos(a) * 88 - 20, 127 - Mathf.Sin(a) * 88 - 20, 40, k == 0 ? FlowStyle.Lamp : FlowStyle.Cream, 2.5f); }
                Ui.Label(b.Body, Lang.F("{0} 人桌", n), 12, 248, 252, 60, 34, FlowStyle.Ink, TextAnchor.MiddleCenter);
            }
            go = Ui.Button(Root, Lang.T("开桌"), 1130, 650, 340, 104, Look.Lamp, Create, 42, "Go"); if (App.Rooms.IsOnline)
            {
                var tip = Ui.Card(Root, 130, 548, 876, 206, FlowStyle.NightDeep, "Tip"); Ui.Label(tip, Lang.T("朋友怎么进来"), 30, 10, 600, 46, 29, FlowStyle.LampLight); Ui.Para(tip, Lang.T("开桌以后把 6 位房间码发给朋友。空座位由电脑补上，2 个人就能开局。\n第一次开桌，Windows 会问让不让这个游戏联网，请点“允许”，不然朋友连不上。"), 30, 60, 800, 116, 24, FlowStyle.Cream); Refresh(); return;
            }
            Ui.Title(Root, Lang.T("怎么进来"), 130, 540, 400, 60, 34, FlowStyle.Cream, TextAnchor.MiddleLeft, 4);
            byCode = Ui.Button(Root, Lang.T("凭房间码"), 130, 606, 426, 76, Look.Cream, () => { access = RoomAccess.Code; Refresh(); }, 29); byInvite = Ui.Button(Root, Lang.T("仅限邀请"), 580, 606, 426, 76, Look.Cream, () => { access = RoomAccess.InviteOnly; Refresh(); }, 29);
            Ui.Rect(Root, 130, 692, 876, 42, new Color(.08f, .07f, .11f, .8f), 0, 7, "Note"); note = Ui.Label(Root, "", 146, 691, 846, 44, 23, FlowStyle.Cream, TextAnchor.MiddleLeft, false); Refresh();
        }
        void Refresh()
        {
            for (int i = 0; i < 3; i++) seatBtns[i].Chosen = seats == 4 + i; if (App.Rooms.IsOnline) return; byCode.Chosen = access == RoomAccess.Code; byInvite.Chosen = access == RoomAccess.InviteOnly;
            note.text = access == RoomAccess.Code ? Lang.T("把房间码发给朋友，填对就能坐下。") : Lang.T("仅限邀请时，别人有房间码也进不来。邀请好友要等联机版。");
        }
        void Create()
        {
            go.interactable = false; go.Label.text = Lang.T("摆桌子…"); go.Repaint(); App.Notes.Clear();
            App.Rooms.Create(App.Me.Name, App.Me.AnimalId, seats, access, r => { if (App.Page != this) return; if (r.Ok) App.Show(new LobbyPage()); else { go.interactable = true; go.Label.text = Lang.T("开桌"); go.Repaint(); App.Toast(Lang.F("{0}。{1}", r.Reason, r.NextStep)); } }, App.Me.Look);
        }
        public override void GoBack() { App.Show(new MenuPage()); App.Rooms.Leave(); }
    }

    /// <summary>输入房间码。失败时说明原因和下一步，打过的字留着。</summary>
    public sealed class JoinPage : Page
    {
        InputField field; PawsButton join, paste; RectTransform status, waiting; Text waitText; RoomReply last; float dots;
        public override void Build()
        {
            Scene(FlowStyle.Plum, 900, 118, -13, 1.1f, 760); Header(Lang.T("输入房间码"), Lang.T("找座"));
            var card = Ui.Card(Root, 110, 170, 860, 292, FlowStyle.NightDeep, "CodeCard"); bool online = App.Rooms.IsOnline; Ui.Label(card, online ? Lang.T("朋友发来的 6 位房间码，填房主的地址也行") : Lang.T("朋友发来的 6 位房间码"), 40, 18, 700, 42, 26, FlowStyle.Cream);
            field = Ui.Input(card, App.JoinText, online ? Lang.T("例如 K7M2QX") : Lang.T("例如 PAWS22"), 40, 70, 756, 92, 52, v => { App.JoinText = v; if (last != null) { last = null; Status(); } }, Join, TextAnchor.MiddleCenter); First = field;
            paste = Ui.Button(card, Lang.T("粘贴"), 40, 182, 220, 70, Look.Cream, Paste, 27); join = Ui.Button(card, Lang.T("加入"), 280, 182, 516, 70, Look.Lamp, Join, 31, "Join");
            waiting = Ui.Box(card, "Waiting", 40, 182, 756, 70); Ui.Rect(waiting, 0, 0, 540, 70, FlowStyle.Dusk, 4, 8); waitText = Ui.Label(waiting, "", 26, 2, 490, 66, 27, FlowStyle.LampLight); Ui.Button(waiting, Lang.T("取消"), 560, 0, 196, 70, Look.Cream, App.Rooms.CancelPending, 27, "Cancel");
            status = Ui.Box(Root, "Status", 110, 484, 860, 226);

            if (online) { Guide(); Busy(App.Rooms.Busy); Status(); return; }
            var side = Ui.Card(Root, 1040, 170, 430, 540, FlowStyle.Dusk, "Demo"); Ui.Label(side, Lang.T("演示用的房间码"), 26, 16, 340, 42, 24, FlowStyle.LampLight); Ui.Para(side, Lang.T("还没联机，这几个码的结果是固定的。\n点一下就填进去。"), 26, 58, 366, 58, 19, FlowStyle.CreamDim);
            for (int i = 0; i < LocalRoomService.DemoCodes.Length; i++)
            {
                var d = LocalRoomService.DemoCodes[i]; float y = 122 + i * 55; var b = Ui.Button(side, d.Code, 26, y, 160, 46, Look.Night, () => { field.text = d.Code; }, 21, "Demo_" + d.Code); b.Face.LineWidth = 3; Ui.Label(side, d.What, 204, y, 190, 46, 20, FlowStyle.Cream, TextAnchor.MiddleLeft, false);
            }
            Busy(App.Rooms.Busy); Status();
        }
        void Guide()
        {
            var side = Ui.Card(Root, 1040, 170, 430, 584, FlowStyle.Dusk, "Guide"); float y = 18;
            void Part(string title, string text, float h) { Ui.Label(side, title, 28, y, 360, 42, 27, FlowStyle.LampLight); Ui.Para(side, text, 28, y + 44, 366, h, 22, FlowStyle.Cream); y += h + 58; }
            Part(Lang.T("在同一个 Wi-Fi"), Lang.T("房主那边写着“同一个 Wi-Fi”的那个码，填进来就行。"), 66); Part(Lang.T("不在一起"), Lang.T("大家先装同一个虚拟局域网软件，进同一个网络。房主再开桌，填写着“不在一起”的那个码。"), 100); Part(Lang.T("还是连不上"), Lang.T("请房主看看 Windows 防火墙有没有点“允许”。也可以不填码，直接填房主的地址，例如 26.12.34.56。"), 132);
        }
        void Busy(bool on) { join.gameObject.SetActive(!on); paste.gameObject.SetActive(!on); waiting.gameObject.SetActive(on); field.interactable = !on; if (!on && PawsButton.KeyboardMode) join.Select(); }
        void Paste() { string s = GUIUtility.systemCopyBuffer; if (string.IsNullOrWhiteSpace(s)) { App.Toast(Lang.T("剪贴板里没有文字")); return; } s = RoomCode.Normalize(s); field.text = s.Length > 24 ? s.Substring(0, 24) : s; }
        void Join()
        {
            if (App.Rooms.Busy) return; last = null; Status(); App.Notes.Clear();
            App.Rooms.Join(App.JoinText, App.Me.Name, App.Me.AnimalId, r => { if (App.Page != this) return; if (r.Ok) { App.Show(new LobbyPage()); return; } last = r; Busy(false); Status(); }, App.Me.Look);
            if (App.Page == this && App.Rooms.Busy) Busy(true);
        }
        void Status()
        {
            Ui.Clear(status); if (last == null) return; bool calm = last.Error == RoomError.Cancelled;
            bool wordy = last.NextStep.Length > 34; float at = wordy ? 190 : 118;
            var c = Ui.Card(status, 0, 0, 860, wordy ? 280 : 226, calm ? FlowStyle.Night : FlowStyle.BrickDeep, "Reason"); Ui.Badge(c, "!", 24, 24, 70, true, 42);
            Ui.Label(c, last.Reason, 116, 16, 690, 50, 32, FlowStyle.Cream); if (wordy) Ui.Para(c, last.NextStep, 116, 72, 690, 108, 23, FlowStyle.Cream); else Ui.Label(c, last.NextStep, 116, 64, 690, 44, 23, FlowStyle.Cream, TextAnchor.MiddleLeft, false);
            Ui.Button(c, Lang.T("改一下房间码"), 116, at, 240, 62, Look.Cream, () => { field.Select(); field.ActivateInputField(); }, 24); if (last.SuggestCreate || last.Error == RoomError.Unreachable) { Ui.Button(c, Lang.T("再试一次"), 374, at, 190, 62, Look.Night, Join, 24); Ui.Button(c, Lang.T("自己开一桌"), 582, at, 220, 62, Look.Lamp, () => App.Show(new CreatePage()), 24); }
        }
        public override void Tick(float dt) { if (!App.Rooms.Busy) return; dots += dt; waitText.text = Lang.T("正在找这张桌子") + new string('.', 1 + (int)(dots * 3) % 3); }
        public override void GoBack() { if (App.Rooms.Busy) { App.Rooms.CancelPending(); return; } App.Show(new MenuPage()); }
    }

    /// <summary>候场。</summary>
    public sealed class LobbyPage : Page
    {
        sealed class SeatView { public RectTransform Box; public string Key; }
        readonly List<SeatView> seats = new List<SeatView>(); PawsButton ready, start; Text code, notes, status, countNum; RectTransform count, doors; bool hidden; int shownNotes = -1;
        RoomState Room => App.Rooms.Room;

        public override void Build()
        {
            var r = Room; Scene(FlowStyle.Night, 800, 100, -8, 1.0f, 772); Header(Lang.F("{0} 人桌，候场", r.SeatCount), Lang.T("候场"), Lang.T("← 离开")); seats.Clear();
            int cols = r.SeatCount == 4 ? 2 : 3, rows = 2; float w = 326, h = 282, gap = 20, left = 60 + (3 * w + 2 * gap - cols * w - (cols - 1) * gap) / 2;
            for (int i = 0; i < r.SeatCount; i++)
            {
                int row = i / cols, inRow = Mathf.Min(cols, r.SeatCount - row * cols); float pad = (cols - inRow) * (w + gap) / 2;
                seats.Add(new SeatView { Box = Ui.Box(Root, "Seat" + (i + 1), left + pad + i % cols * (w + gap), 134 + row * (h + gap), w, h) });
            }
            // 右边：房间码、动静、操作
            bool mine = App.Rooms.IsOnline && r.IAmHost; float cut = mine ? 74 : 0; doors = null; if (mine) { doors = Ui.Box(Root, "Doors", 1110, 134, 440, 250); DrawDoors(); } else Entry(r);
            var log = Ui.Card(Root, 1110, 326 + cut, 440, 176 - cut, FlowStyle.NightDeep, "Log"); notes = Ui.Label(log, "", 22, 8, 376, 136 - cut, 20, FlowStyle.Cream, TextAnchor.LowerLeft, false);
            status = Ui.Label(Root, "", 1110, 512, 440, 42, 23, FlowStyle.LampLight, TextAnchor.MiddleCenter); var sb = Ui.Rect(Root, 1110, 512, 440, 42, new Color(.08f, .07f, .11f, .82f), 0, 6); sb.transform.SetSiblingIndex(status.transform.GetSiblingIndex());
            ready = Ui.Button(Root, Lang.T("准备"), 1110, 566, 440, 82, Look.Lamp, () => Try(App.Rooms.SetReady(!Room.Me.Ready)), 34, "Ready"); First = ready; start = Ui.Button(Root, Lang.T("开局"), 1110, 664, 440, 72, Look.Brick, Start, 31, "Start");
            Ui.Button(Root, Lang.T("换动物、改名字"), 1110, 752, 440, 56, Look.Night, Edit, 25, "Btn_改资料");

            count = Ui.Box(Root, "Countdown", 419, 278, 300, 300); Ui.Badge(count, "", 0, 0, 300).transform.parent.name = "Lamp"; countNum = count.GetComponentInChildren<Text>(); countNum.fontSize = 190; Ui.Rect(count, -70, 312, 440, 48, FlowStyle.Ink, 0, 6); Ui.Label(count, Lang.T("有人离开或取消准备就会停"), -70, 312, 440, 48, 23, FlowStyle.Cream, TextAnchor.MiddleCenter);
            App.Rooms.Changed += Refresh; Refresh();
        }

        /// <summary>联机的房主看到的：从哪个网络进来，用哪个码。同一个 Wi-Fi 一个，虚拟局域网一个。</summary>
        void DrawDoors()
        {
            Ui.Clear(doors); var c = Ui.Card(doors, 0, 0, 440, 250, FlowStyle.Dusk, "Code"); var all = Room.Doors; var near = all.Where(d => !d.Far).ToList(); var far = all.Where(d => d.Far).ToList(); var show = near.Take(far.Count > 0 ? 1 : 2).Concat(far.Take(near.Count > 0 ? 1 : 2)).ToList(); float y = 6;
            foreach (var d in show) { Ui.Label(c, d.Label + "　" + d.Address, 22, y, 380, 30, 19, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false); string code = d.Code != "" ? d.Code : Lang.T("填地址"); Ui.Label(c, hidden ? "••• •••" : code, 22, y + 28, 250, 54, 43, FlowStyle.LampLight); string give = d.Code != "" ? d.Code : d.Address; Ui.Button(c, Lang.T("复制"), 288, y + 32, 112, 46, Look.Cream, () => { GUIUtility.systemCopyBuffer = give; App.Toast(Lang.F(d.Far ? /*zh*/"已复制 {0}，发给不在一起的朋友" : /*zh*/"已复制 {0}，发给同一个 Wi-Fi 的朋友", hidden ? Lang.T("房间码") : give)); }, 22, "Copy" + (d.Far ? "Far" : "Near")); y += 88; }
            if (show.Count < 2) Ui.Para(c, show.Count == 0 ? Lang.T("没找到网络。先连上 Wi-Fi，再点“刷新网络”。") : far.Count == 0 ? Lang.T("朋友不在一起？大家先开同一个虚拟局域网软件，再点“刷新网络”，会多出一个码。") : Lang.T("同一个 Wi-Fi 的朋友，也可以用上面这个码。"), 22, y + 4, 380, 80, 20, FlowStyle.Cream);
            Ui.Button(c, Lang.T("刷新网络"), 22, 186, 184, 40, Look.Night, () => { App.Rooms.FindDoors(); DrawDoors(); App.Toast(Lang.F("看过了，现在有 {0} 个网络能进来", Room.Doors.Count)); }, 20, "FindDoors"); Ui.Button(c, hidden ? Lang.T("显示房间码") : Lang.T("隐藏房间码"), 216, 186, 184, 40, Look.Night, () => { hidden = !hidden; DrawDoors(); }, 20, "Hide");
        }
        /// <summary>这桌的房间码：演示房间的，或者联机时自己填着进来的那个。</summary>
        void Entry(RoomState r)
        {
            var info = Ui.Card(Root, 1110, 134, 440, 176, FlowStyle.Dusk, "Code"); bool open = r.Access == RoomAccess.Code; Ui.Label(info, open ? Lang.T("房间码") : Lang.T("怎么进来"), 22, 8, 220, 34, 21, FlowStyle.CreamDim); code = Ui.Label(info, "", 22, 38, 370, 58, 46, FlowStyle.LampLight);
            if (!open) Ui.Label(info, Lang.T("这桌不收房间码，邀请要等联机版"), 22, 98, 380, 46, 21, FlowStyle.Cream, TextAnchor.MiddleLeft, false);
            else Ui.Button(info, Lang.T("复制"), 22, 98, 180, 46, Look.Cream, () => { GUIUtility.systemCopyBuffer = Room.Code; App.Toast(Lang.F("已复制房间码 {0}", Room.Code)); }, 22); PawsButton hide = null; if (open) hide = Ui.Button(info, Lang.T("隐藏"), 214, 98, 180, 46, Look.Night, () => { hidden = !hidden; hide.Label.text = hidden ? Lang.T("显示") : Lang.T("隐藏"); Refresh(); }, 22, "Hide");
        }
        public override void Closed() => App.Rooms.Changed -= Refresh;

        void Try(RoomReply r) { if (!r.Ok) App.Toast(r.Reason); }
        void Start() { if (Room.Phase == RoomPhase.Countdown) Try(App.Rooms.CancelCountdown()); else Try(App.Rooms.StartCountdown()); }
        void Edit() { if (Room.Me.Ready) App.Rooms.SetReady(false); App.Show(new ProfilePage(true)); }

        void Refresh()
        {
            var r = Room; if (r == null || r.Me == null) return; for (int i = 0; i < seats.Count; i++) DrawSeat(i);
            if (code != null) code.text = r.Access == RoomAccess.InviteOnly ? Lang.T("仅限邀请") : hidden ? "••• •••" : r.Code != "" ? r.Code : Lang.T("填地址进来的"); bool counting = r.Phase == RoomPhase.Countdown, busy = r.Phase == RoomPhase.InGame; int ok = r.Players.Count(p => p.Ready), need = r.Needed - r.Players.Count; var can = r.CanStart();
            ready.Label.text = r.Me.Ready ? Lang.T("取消准备") : Lang.T("准备"); ready.Style = r.Me.Ready ? Look.Cream : Look.Lamp; ready.interactable = !busy; ready.Repaint();
            start.interactable = r.IAmHost && (counting || can.Ok); start.Label.text = !r.IAmHost ? Lang.T("由房主开局") : counting ? Lang.T("停下倒计时") : Lang.T("开局"); start.Repaint();
            status.text = busy ? Lang.T("上一局还没收，等房主回来") : counting ? Lang.T("马上入座") : r.Bots && need > 0 ? Lang.T("再来 1 个人就能开，空位电脑坐") : need > 0 ? Lang.F("至少 4 人开局，还差 {0} 人", need) : !r.AllReady ? Lang.F("{0} / {1} 人准备好了", ok, r.Players.Count) : r.IAmHost ? Lang.T("都准备好了，可以开局") : Lang.T("都准备好了，等房主开局");
            count.gameObject.SetActive(counting); count.SetAsLastSibling(); Notes();
        }
        void Notes() { if (shownNotes == App.Notes.Count && shownNotes < 30) return; shownNotes = App.Notes.Count; notes.text = App.Notes.Count == 0 ? Lang.T("桌子摆好了，等人来。") : string.Join("\n", App.Notes.Skip(Mathf.Max(0, App.Notes.Count - 5))); }

        void DrawSeat(int i)
        {
            var r = Room; var v = seats[i]; var p = r.At(i); bool swap = p == null && r.Phase == RoomPhase.Lobby, kick = p != null && !p.IsLocal && r.IAmHost;
            string key = p == null ? "-" + swap : r.DisplayName(p) + "|" + p.AnimalId + p.Ready + p.IsHost + p.IsLocal + kick + p.Look.Key; if (key == v.Key) return; v.Key = key; Ui.Clear(v.Box); float w = v.Box.sizeDelta.x, h = v.Box.sizeDelta.y;
            if (p == null)
            {
                var e = Ui.Rect(v.Box, 0, 0, w, h, new Color(.09f, .12f, .22f, .92f), 5, 14); e.Line = FlowStyle.BackBlue; Ui.Badge(v.Box, (i + 1).ToString(), 20, 18, 52, i % 2 == 0, 27); Ui.Paw(v.Box, w / 2 - 42, 62, 84, FlowStyle.BackBlue, 0); Ui.Label(v.Box, r.Bots ? Lang.T("空座　开局由电脑坐") : Lang.T("空座"), 0, 150, w, 40, 25, FlowStyle.SkyBlue, TextAnchor.MiddleCenter);
                Ui.Button(v.Box, Lang.T("坐这里"), w / 2 - 90, 202, 180, 52, Look.Night, () => Try(App.Rooms.MoveTo(i)), 23, "Sit" + i).interactable = swap; return;
            }
            var a = AnimalCatalog.Find(p.AnimalId); var c = Ui.Card(v.Box, 0, 0, w, h, p.IsLocal ? FlowStyle.LampDeep : FlowStyle.Green); float iw = w - 24;
            AnimalPortrait.Draw(c, a, iw / 2 - 84, 6, 168, false, p.Look); Ui.Badge(c, (i + 1).ToString(), 10, 10, 52, i % 2 == 0, 27); if (p.IsHost) Ui.Seal(c, Lang.T("房主"), iw - 48, 12, 33, 3);
            Ui.Rect(c, 0, 176, iw, h - 24 - 176, FlowStyle.Wood, 5, 6); Ui.Label(c, p.IsLocal ? Lang.F("{0}（你）", r.DisplayName(p)) : r.DisplayName(p), 14, 180, iw - 28, 38, 26, FlowStyle.Cream);
            Ui.Label(c, a.DisplayName, 14, 218, kick ? iw - 226 : 110, 32, 20, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false); var tag = Ui.Rect(c, iw - 124, 218, 112, 32, p.Ready ? FlowStyle.Lamp : FlowStyle.Ink, 3, 5); Ui.Label(tag.transform, p.Ready ? Lang.T("备好了") : Lang.T("还没好"), 0, 0, 112, 32, 19, p.Ready ? FlowStyle.Ink : FlowStyle.CreamDim, TextAnchor.MiddleCenter);
            if (kick) Ui.Button(c, Lang.T("请走"), iw - 206, 216, 74, 36, Look.Brick, () => App.Ask(Lang.F("请走{0}？", r.DisplayName(p)), Lang.T("这个座位会空出来，倒计时也会停。"), (Lang.T("请走"), Look.Brick, () => { if (Room != null && Room.At(i) == p) Try(App.Rooms.Kick(i)); }), (Lang.T("算了"), Look.Night, null)), 18, "Kick" + i);
        }
        public override void Tick(float dt) { var r = Room; if (r == null) return; if (r.Phase == RoomPhase.Countdown) countNum.text = Mathf.Clamp(Mathf.CeilToInt(r.CountdownLeft), 1, 3).ToString(); Notes(); }
        public override void GoBack() => App.Ask(Lang.T("离开这张桌子？"), Room != null && Room.IAmHost ? Lang.T("你是房主，你走了这桌就散了。") : Lang.T("想回来的话，再输入一次房间码。"), (Lang.T("离开"), Look.Brick, App.BackToMenu), (Lang.T("留下"), Look.Night, null));
    }
}
