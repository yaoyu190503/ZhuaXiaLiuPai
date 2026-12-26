using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>开一局：几个座位、在哪里打，然后和电脑玩（马上坐下）或者和朋友玩（先进大堂等人）。选过的下次还在。</summary>
    public sealed class CreatePage : Page
    {
        RoomAccess access = RoomAccess.Code; readonly List<PawsButton> seatBtns = new List<PawsButton>(), placeBtns = new List<PawsButton>(); PawsButton byCode, byInvite, go; Text note;
        static GameSettings Last => GameSettings.Current;
        public override void Build()
        {
            Scene(FlowStyle.Green, 1180, 132, -14, 1.15f, 820); Header(Lang.T("开一局"), Lang.T("开桌")); seatBtns.Clear(); placeBtns.Clear();
            Ui.Button(Root, Lang.T("怎么操作"), 1230, 44, 220, 56, Look.Night, () => App.Show(new HelpPage(() => App.Show(new CreatePage()))), 24);
            Ui.Title(Root, Lang.T("几个座位"), 110, 122, 460, 50, 32, FlowStyle.Cream, TextAnchor.MiddleLeft, 4);
            for (int i = 0; i < 3; i++)
            {
                int n = RoomState.MinPlayers + i; var b = Ui.Button(Root, null, 110 + i * 226, 178, 210, 206, Look.Card, () => { Last.Seats = n; Picked(); }, 30, "Seats" + n); seatBtns.Add(b); if (n == Last.Seats) First = b;
                Ui.Rect(b.Body, 10, 10, 190, 136, FlowStyle.NightDeep, 4, 8); Ui.Oval(b.Body, 71, 44, 68, 68, FlowStyle.WoodLight, 4); Ui.Oval(b.Body, 87, 60, 36, 36, FlowStyle.Lamp, 0);
                for (int k = 0; k < n; k++) { float a = Mathf.PI * 2 * k / n - Mathf.PI / 2; Ui.Paw(b.Body, 105 + Mathf.Cos(a) * 54 - 13, 78 - Mathf.Sin(a) * 54 - 13, 26, k == 0 ? FlowStyle.Lamp : FlowStyle.Cream, 2); }
                Ui.Label(b.Body, Lang.F("{0} 人桌", n), 8, 148, 194, 48, 28, FlowStyle.Ink, TextAnchor.MiddleCenter);
            }
            Ui.Title(Root, Lang.T("在哪里打"), 110, 400, 460, 50, 32, FlowStyle.Cream, TextAnchor.MiddleLeft, 4);
            for (int i = 0; i < PlaceCatalog.Choices.Count; i++)
            {
                var p = PlaceCatalog.Choices[i]; var b = Ui.Button(Root, null, 110 + i * 282, 456, 262, 182, Look.Card, () => { Last.Place = p.Id; Picked(); }, 26, "Place_" + p.Id); placeBtns.Add(b); Ui.Rect(b.Body, 10, 10, 242, 126, FlowStyle.NightDeep, 4, 6); var pic = Resources.Load<Texture2D>("Paws/Places/" + p.Id);
                if (pic != null) { var g = Ui.Box(b.Body, "Photo", 14, 14, 234, 118).gameObject.AddComponent<RawImage>(); g.texture = pic; g.raycastTarget = false; } else Ui.Badge(b.Body, "?", 91, 33, 80, true, 48);
                Ui.Label(b.Body, p.Name, 8, 136, 246, 40, 24, FlowStyle.Ink, TextAnchor.MiddleCenter);
            }

            // 两种玩法
            var solo = Big("Solo", 110, Look.Brick, Lang.T("和电脑玩"), Lang.T("马上开局，空位都由电脑坐"), FlowStyle.Cream, () => App.Practice(Last.Seats)); go = Big("Go", 816, Look.Lamp, Lang.T("和朋友玩"), Lang.T("先进大堂，把房间码发给朋友"), FlowStyle.Ink, Create); if (First == null) First = solo;
            var tip = Ui.Card(Root, 806, 178, 694, 206, FlowStyle.NightDeep, "Tip");
            if (App.Rooms.IsOnline) { Ui.Label(tip, Lang.T("朋友怎么进来"), 26, 8, 600, 42, 27, FlowStyle.LampLight); Ui.Para(tip, Lang.T("选“和朋友玩”，把 6 位房间码发给他们。人不齐也能开，空座位由电脑补上。\n第一次开桌，Windows 会问让不让游戏联网，请点“允许”，不然朋友连不上。"), 26, 54, 626, 124, 23, FlowStyle.Cream); }
            else
            {
                Ui.Label(tip, Lang.T("怎么进来"), 26, 8, 600, 42, 27, FlowStyle.LampLight); byCode = Ui.Button(tip, Lang.T("凭房间码"), 26, 56, 300, 62, Look.Cream, () => { access = RoomAccess.Code; Refresh(); }, 26); byInvite = Ui.Button(tip, Lang.T("仅限邀请"), 344, 56, 300, 62, Look.Cream, () => { access = RoomAccess.InviteOnly; Refresh(); }, 26); note = Ui.Label(tip, "", 26, 128, 626, 44, 21, FlowStyle.Cream, TextAnchor.MiddleLeft, false);
            }
            Refresh();
        }
        PawsButton Big(string name, float x, Look look, string title, string sub, Color ink, System.Action click) { var b = Ui.Button(Root, null, x, 664, 684, 126, look, click, 40, name); Ui.Label(b.Body, title, 20, 10, 644, 62, 42, ink, TextAnchor.MiddleCenter); Ui.Label(b.Body, sub, 20, 70, 644, 40, 23, ink, TextAnchor.MiddleCenter, false); return b; }
        void Picked() { App.SaveSettings(); Refresh(); }
        void Refresh()
        {
            for (int i = 0; i < seatBtns.Count; i++) seatBtns[i].Chosen = Last.Seats == RoomState.MinPlayers + i; for (int i = 0; i < placeBtns.Count; i++) placeBtns[i].Chosen = PlaceCatalog.Choices[i].Id == Last.Place; if (App.Rooms.IsOnline) return; byCode.Chosen = access == RoomAccess.Code; byInvite.Chosen = access == RoomAccess.InviteOnly;
            note.text = access == RoomAccess.Code ? Lang.T("把房间码发给朋友，填对就能坐下。") : Lang.T("仅限邀请时，别人有房间码也进不来。邀请好友要等联机版。");
        }
        void Create()
        {
            go.interactable = false; go.Repaint(); App.OpenHall(access, r => { if (!r.Ok) { go.interactable = true; go.Repaint(); } });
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
            App.Rooms.Join(App.JoinText, App.Me.Name, App.Me.AnimalId, r => { if (App.Page != this) return; if (r.Ok) { App.EnterHall(); return; } last = r; Busy(false); Status(); }, App.Me.Look);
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
        public override void Tick(float dt) { if (!App.Rooms.Busy) return; dots += dt; waitText.text = Lang.T("正在找这个房间") + new string('.', 1 + (int)(dots * 3) % 3); }
        public override void GoBack() { if (App.Rooms.Busy) { App.Rooms.CancelPending(); return; } App.Show(new MenuPage()); }
    }
}
