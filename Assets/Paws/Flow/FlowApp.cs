using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Paws.Core;
using Paws.Shared;

namespace Paws.Flow
{
    /// <summary>一页界面。Build 里用 Ui 摆东西，坐标是 1600×900。</summary>
    public abstract class Page
    {
        public FlowApp App; public RectTransform Root; public Backdrop Back; public Selectable First;
        /// <summary>这一页的回车自己管：没选中按钮时按回车，不去替玩家挑一个。</summary>
        public virtual bool OwnEnter => false;
        /// <summary>这一页的 3D 预览，离开时自动收走。</summary>
        public AnimalPreview Preview;
        public abstract void Build();
        public virtual void Tick(float dt) { }
        /// <summary>不挡住后面的大堂或牌桌，只压暗一点。</summary>
        protected void Veil(float dark = .66f) { var v = Ui.Fill(App.BackLayer, "Veil").gameObject.AddComponent<Image>(); v.color = new Color(.05f, .04f, .08f, dark); }
        /// <summary>按 Esc 或返回按钮。</summary>
        public virtual void GoBack() { }
        public virtual void Closed() { }

        protected void Scene(Color sky, float lampX, float lampY, float angle, float size = 1, float tableY = 720, bool lamp = true) => Back = new Backdrop(App.BackLayer, sky, lampX, lampY, angle, size, tableY, lamp);
        protected void Header(string title, string seal, string back = null)
        {
            Ui.Button(Root, back ?? Lang.T("← 返回"), 48, 40, 160, 60, Look.Night, GoBack, 26, "Back"); Ui.Title(Root, title, 240, 28, 760, 84, 54, FlowStyle.Cream);
            Ui.Seal(Root, seal, 1500, 30, 50);
        }
    }

    /// <summary>
    /// 整套流程：当前在哪一页、房间、存档、进出大堂和牌桌。不依赖播放模式，测试和截图里也能直接用。
    /// </summary>
    public sealed class FlowApp
    {
        public static string DemoText => Lang.T("本机演示，还没联机");

        public readonly FlowStore Store; public readonly IRoomService Rooms; public readonly Canvas Canvas;
        public readonly RectTransform BackLayer, PageLayer, DialogLayer, TopLayer;
        public Page Page { get; private set; }
        /// <summary>加入页打过的房间码，来回切页也留着。</summary>
        public string JoinText = "";
        public readonly List<string> Notes = new List<string>();
        /// <summary>换场景、退出、调分辨率由外面接手，测试里换成记录用的函数。</summary>
        public Action<string> LoadScene = _ => { }; public Action Quit = () => { }; /* 画质：进出大堂也会再调一次 */ public Action<GameSettings> ApplyScreen = _ => { };
        /// <summary>窗口多大、是不是全屏。只在刚打开游戏、和玩家自己改设置时叫，换页面和进出大堂都不碰。</summary>
        public Action<GameSettings> ApplyWindow = _ => { };
        /// <summary>存档读过了。</summary>
        public bool Started => started;

        Func<Page> afterBoot; Func<TableResult> tableResult; Action<bool> tableBlock; GameObject hint; bool started; int practiceSeats; string going; CallBanner banner;
        /// <summary>左上角的积分板。</summary>
        public ScoreBoard Board { get; private set; }
        CanvasGroup pageGroup; Text toast; RectTransform toastBox; float toastLeft; GameObject lastFocus;

        public PlayerProfile Me => Store.Profile;
        public bool AtTable => tableResult != null;
        /// <summary>在大堂里走动。没有打开页面和弹窗时，键盘鼠标归大堂管。</summary>
        public bool AtHall { get; private set; }
        public bool Walking => AtHall && Page == null && !DialogOpen;
        /// <summary>坐在接进来的小游戏的桌边。</summary>
        public bool AtParty { get; private set; }
        /// <summary>在大堂、牌桌或者小游戏里：后面有画面，不是只有菜单。</summary>
        public bool Inside => AtHall || AtTable || AtParty;
        public bool DialogOpen => DialogLayer.childCount > 0;

        public FlowApp(Canvas canvas, FlowStore store, IRoomService rooms)
        {
            Canvas = canvas; Store = store; Rooms = rooms; BackLayer = Ui.Fill(canvas.transform, "BackLayer"); PageLayer = Ui.Fill(canvas.transform, "Pages"); DialogLayer = Ui.Fill(canvas.transform, "Dialogs"); TopLayer = Ui.Fill(canvas.transform, "Top");
            pageGroup = PageLayer.gameObject.AddComponent<CanvasGroup>(); BuildTop();
            rooms.Notice += n => { Notes.Add(n); if (Notes.Count > 30) Notes.RemoveAt(0); };
            rooms.Notice += n => { if (Inside) Toast(n, 4.5f); };
            rooms.Started += s => EnterTable(s); rooms.Lost += Lost;
        }

        string lost;
        /// <summary>房间没了（房主走了、断线了、被请出去了）：不管在哪一页，都平安回到主菜单，再说清楚原因。</summary>
        void Lost(string why)
        {
            lost = why; if (AtTable) LeaveTable(); else if (AtParty) LeaveParty(); else if (AtHall) LeaveHall(); else if (Page is LoadingPage) afterBoot = () => new MenuPage(); else { Show(new MenuPage()); Explain(); }
        }
        void Explain() { if (lost == null) return; string why = lost; lost = null; Ask(why, Lang.T("已经回到主菜单。可以再输入一次房间码，或者自己开一桌。"), (Lang.T("知道了"), Look.Lamp, null)); }

        /// <summary>大堂和牌桌上左上角写的：和谁在玩。</summary>
        string TagText => !Rooms.IsOnline ? DemoText : AtHall ? HallTag : TableSession.Current == null || !TableSession.Current.Online ? Lang.T("和电脑玩") : TableSession.Current.Follows ? Lang.F("联机　来回 {0} 毫秒", TableSession.Current.Wire.Ping) : Lang.T("联机　你是房主");
        string HallTag { get { var r = Rooms.Room; return r == null || r.Players.Count < 2 ? Lang.T("大堂里只有你") : r.IAmHost ? Lang.F("{0} 个人　你是房主", r.Players.Count) : Lang.F("{0} 个人　来回 {1} 毫秒", r.Players.Count, Rooms.Ping); } }
        Text demoText; float tagIn;
        RectTransform demoTag;
        /// <summary>菜单里放左下角；大堂和牌桌上放左上角。</summary>
        void PlaceDemoTag(bool table)
        {
            if (demoTag == null) return; demoTag.gameObject.SetActive(table || !Rooms.IsOnline); demoText.text = TagText;
            demoTag.anchorMin = demoTag.anchorMax = demoTag.pivot = table ? new Vector2(0, 1) : Vector2.zero; demoTag.anchoredPosition = new Vector2(20, table ? -16 : 16);
        }

        void BuildTop()
        {
            // 固定位置的演示标记，每一页和牌桌上都有
            var tag = Ui.Rect(TopLayer, 0, 0, 250, 34, new Color(.08f, .07f, .11f, .86f), 0, 6, "DemoTag"); demoTag = tag.rectTransform;
            Ui.Oval(tag.transform, 12, 11, 12, 12, FlowStyle.Lamp, 0); demoText = Ui.Label(tag.transform, DemoText, 34, 1, 210, 32, 19, FlowStyle.Cream); PlaceDemoTag(false);
            var t = Ui.Rect(TopLayer, 0, 0, 760, 58, FlowStyle.Ink, 4, 9, "Toast"); t.Line = FlowStyle.Lamp; toastBox = t.rectTransform; toastBox.anchorMin = toastBox.anchorMax = new Vector2(.5f, 0); toastBox.anchoredPosition = new Vector2(0, 42);
            toast = Ui.Label(toastBox, "", 20, 3, 720, 52, 23, FlowStyle.Cream, TextAnchor.MiddleCenter); toastBox.gameObject.SetActive(false); banner = new CallBanner(this); Board = new ScoreBoard(this);
        }

        // ---- 切页 ----
        public void Show(Page p)
        {
            CloseDialog(); Page?.Closed(); Page?.Preview?.Dispose(); Ui.Clear(PageLayer); Ui.Clear(BackLayer); Page = p; lastFocus = null; if (p == null) return;
            p.App = this; p.Root = Center(PageLayer, p.GetType().Name); p.Build();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(p.First != null && (PawsButton.KeyboardMode || p.First is InputField) ? p.First.gameObject : null);
        }
        /// <summary>原地重画当前页，例如改了文字大小。</summary>
        public void Redraw() { var p = Page; if (p == null) return; string focus = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null ? EventSystem.current.currentSelectedGameObject.name : null; Show(p); if (focus != null) foreach (var s in Reachable()) if (s.name == focus) { s.Select(); break; } }
        static RectTransform Center(Transform parent, string name) { var r = Ui.Box(parent, name, 0, 0, FlowStyle.W, FlowStyle.H); r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.anchoredPosition = Vector2.zero; return r; }

        /// <summary>底下有一排按钮时，提示条挪到画面最上面，别盖住它们。</summary>
        public bool ToastUp { set { float side = value ? 1 : 0; if (toastBox.anchorMin.y != side) { toastBox.anchorMin = toastBox.anchorMax = new Vector2(.5f, side); toastBox.anchoredPosition = new Vector2(0, value ? -46 : 42); } } }
        public void Toast(string text, float seconds = 3.2f) { toast.text = text; toastLeft = seconds; toastBox.gameObject.SetActive(true); }

        // ---- 弹窗 ----
        Action dialogCancel;
        /// <summary>弹窗。最后一个按钮当作取消，Esc 也走它。</summary>
        public void Ask(string title, string body, params (string Text, Look Look, Action Do)[] options)
        {
            CloseDialog(); pageGroup.interactable = false; var veil = Ui.Fill(DialogLayer, "Veil").gameObject.AddComponent<Image>(); veil.color = new Color(.05f, .04f, .08f, .72f);
            var root = Center(DialogLayer, "Dialog"); float w = Mathf.Max(720, options.Length * 226 + 60), x = (FlowStyle.W - w) / 2; var card = Ui.Card(root, x, 268, w, 340, FlowStyle.Dusk);
            Ui.Label(card, title, 36, 22, w - 96, 60, 38, FlowStyle.LampLight); Ui.Para(card, body, 36, 90, w - 96, 110, 25, FlowStyle.Cream);
            float bw = (w - 96 - (options.Length - 1) * 18) / options.Length; Selectable first = null;
            for (int i = 0; i < options.Length; i++) { var o = options[i]; var b = Ui.Button(card, o.Text, 36 + i * (bw + 18), 216, bw, 70, o.Look, () => { CloseDialog(); o.Do?.Invoke(); }, 26); if (i == options.Length - 1) first = b; }
            dialogCancel = options[options.Length - 1].Do; lastFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null; if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }
        public void CloseDialog() { if (!DialogOpen) return; Ui.Clear(DialogLayer); pageGroup.interactable = true; dialogCancel = null; if (lastFocus != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(lastFocus); }

        // ---- 键盘 ----
        public List<Selectable> Reachable() => (DialogOpen ? DialogLayer : PageLayer).GetComponentsInChildren<Selectable>(false).Where(s => s.IsInteractable()).ToList();
        /// <summary>大堂里的 Tab（前台：房间码和客人）和 G（挑游戏）：按一下打开，再按一下收起来回大堂。typing 是正在打字。归它管就返回 true。</summary>
        public bool HallKey(char key, bool typing)
        {
            if (!AtHall || DialogOpen || typing) return false; if (Page == null) { if (key == 'T') Show(new DeskPage()); else Show(new GamePage()); return true; }
            if (key == 'T' ? Page is DeskPage : Page is GamePage) { Page.GoBack(); return true; } return false;
        }
        public void MoveFocus(int step)
        {
            var list = Reachable(); if (list.Count == 0 || EventSystem.current == null) return; PawsButton.SetKeyboardMode(true);
            int i = list.FindIndex(s => s.gameObject == EventSystem.current.currentSelectedGameObject);
            var next = i < 0 ? (Page?.First != null && list.Contains(Page.First) ? Page.First : list[step > 0 ? 0 : list.Count - 1]) : list[(i + step + list.Count) % list.Count]; next.Select();
        }
        public void Escape()
        {
            if (DialogOpen) { var c = dialogCancel; CloseDialog(); c?.Invoke(); }
            else if (AtTable && Page == null) OpenTableMenu();
            else if (AtHall && Page == null) Show(new HallMenuPage());
            else if (AtParty && Page == null) Show(new PartyMenuPage());
            else Page?.GoBack();
        }

        public void Tick(float dt)
        {
            Rooms.Tick(dt); if (AtParty && !Rooms.PartyOpen && Rooms.Room != null) EnterHall(); if (Page != null) { Page.Back?.Tick(dt); Page.Preview?.Tick(dt); Page.Tick(dt); }
            if (Inside) { bool clear = Page == null; if (demoTag.gameObject.activeSelf != clear) demoTag.gameObject.SetActive(clear); if (hint != null && hint.activeSelf != clear) hint.SetActive(clear); }   // 有页面打开时，角上这两块会压住页面的按钮
            banner.Tick(dt); Board.Tick(dt); if (Inside && Rooms.IsOnline && (tagIn -= dt) <= 0) { tagIn = 1; demoText.text = TagText; }
            if (toastLeft > 0 && (toastLeft -= dt) <= 0) toastBox.gameObject.SetActive(false);
        }

        // ---- 启动 ----
        /// <summary>启动场景准备好了。第一次进来是启动页；从牌桌回来时接着走结算或主菜单。</summary>
        public void BootReady()
        {
            DetachTable(); DetachHall(); DetachParty();
            if (!started) { FirstOpen(); Show(new SplashPage()); if (Store.Warning != "") Toast(Store.Warning, 9); return; }
            var next = afterBoot; afterBoot = null; Show(next != null ? next() : new MenuPage()); Explain();
        }
        void FirstOpen() { started = true; Store.Load(); ApplyScreen(GameSettings.Current); ApplyWindow(GameSettings.Current); }
        public void EnterFromSplash() { if (Me.Done) Show(new MenuPage()); else Show(new NamePage()); }
        public void SaveProfile() { Me.Done = true; Store.SaveProfile(); if (Store.Warning != "") Toast(Store.Warning, 6); }
        /// <summary>换语言：存好，当前这一页和左下角的标记马上换过来。牌桌上不换，那边的字和牌面开局时就摆好了。</summary>
        public void SetLanguage(string id) { if (AtTable || AtParty || Lang.Now == id) return; GameSettings.Current.Language = id; SaveSettings(); PlaceDemoTag(AtHall); if (AtHall) MakeHint(); toastLeft = 0; toastBox.gameObject.SetActive(false); Redraw(); }
        public void SaveSettings() { GameSettings.Apply(GameSettings.Current); Store.SaveSettings(); }

        /// <summary>换场景：先盖住画面。going 记着最后要去哪，半路改主意时，先载入好的那个场景就不用搭了。</summary>
        void Go(string scene) { going = scene; Show(new LoadingPage(scene)); LoadScene(scene); }

        // ---- 大堂 ----
        /// <summary>自己开一个房间，进大堂。</summary>
        public void OpenHall(RoomAccess access = RoomAccess.Code, Action<RoomReply> done = null)
        {
            var from = Page; Notes.Clear(); Rooms.Create(Me.Name, Me.AnimalId, RoomState.MaxPlayers, access, r => { if (Page != from) return; if (r.Ok) EnterHall(); else Toast(Lang.F("{0}。{1}", r.Reason, r.NextStep)); done?.Invoke(r); }, Me.Look);
        }
        /// <summary>已经在房间里了，进大堂。打完一局也从这里回去。</summary>
        public void EnterHall() { if (Application.isPlaying && PawsFactories.Walkers != null && Rooms.Room != null) foreach (var p in Rooms.Room.Players) PawsFactories.Walkers.Warm(p.AnimalId, p.Look); DetachHall(); DetachParty(); Go(PawsScenes.Hall); }
        /// <summary>大堂场景载入好了，先问一声还要不要搭：可能半路就开局了，或者房间没了。</summary>
        public bool HallWanted => going == null || going == PawsScenes.Hall;
        /// <summary>大堂搭好了，把画面交给它。</summary>
        public void AttachHall()
        {
            if (!started) FirstOpen(); DetachTable(); DetachParty(); AtHall = true; Show(null); PlaceDemoTag(true); MakeHint(); ApplyScreen(GameSettings.Current); if (lost != null) LeaveHall();   // 大堂还没搭好，房主就走了
        }
        void DetachHall() { if (!AtHall) return; AtHall = false; ToastUp = false; DropHint(); PlaceDemoTag(false); ApplyScreen(GameSettings.Current); }
        void LeaveHall() { DetachHall(); Rooms.Leave(); afterBoot = () => new MenuPage(); Go(PawsScenes.Boot); }
        /// <summary>关掉页面：在大堂里就接着走，不在就回主菜单。</summary>
        public void Home() => Show(AtHall || AtParty ? null : new MenuPage());
        /// <summary>大堂里走到一处按了 E。</summary>
        public void Use(HallDo what, string id)
        {
            switch (what)
            {
                case HallDo.Game: Show(new GamePage(id)); break;
                case HallDo.Place: Show(new GamePage(GameCatalog.Paws, id)); break;
                case HallDo.Desk: Show(new DeskPage()); break;
                case HallDo.Mirror: Show(new ProfilePage(true)); break;
                case HallDo.Leave: AskLeaveHall(); break;
                case HallDo.Shop: Ask(Lang.T("道具商店还在筹备"), Lang.T("以后在这里用筹码换小道具，带到牌桌上用。规则定下来就开门。"), (Lang.T("知道了"), Look.Lamp, null)); break;
                case HallDo.Chips: { var me = Rooms.Room?.Me; if (me == null) break; Ask(Lang.F("你手里有 {0} 筹码", Chips.Say(me.Chips)), Lang.F("进大堂每人领 {0}，这一晚哪张桌上都能用，房间关了才清零。", Chips.Say(Chips.Start)) + "\n" + (me.Debt > 0 ? Lang.F("已经借过了，欠着酒店 {0}。再不够就按 Tab 请朋友送。", Chips.Say(me.Debt)) : Lang.F("输光了酒店先借 {0}，一晚只借一次。", Chips.Say(Chips.Loan))), (Lang.T("算题赚筹码"), Look.Lamp, () => Show(new SumPage())), (Lang.T("知道了"), Look.Night, null)); break; }
            }
        }
        public void AskLeaveHall() => Ask(Lang.T("离开大酒店？"), Rooms.Room != null && Rooms.Room.IAmHost && Rooms.Room.Players.Count > 1 ? Lang.T("你是房主，你走了，大家都会回到主菜单。") : Lang.T("想回来的话，再开一次，或者再输入一次房间码。"), (Lang.T("离开"), Look.Brick, BackToMenu), (Lang.T("留下"), Look.Night, null));
        /// <summary>有人叫大家坐下，正在数。</summary>
        public bool Counting => Rooms.Room != null && Rooms.Room.Phase == RoomPhase.Countdown;
        /// <summary>等一下，我还没好。</summary>
        public void Hold() { if (!Counting) return; var r = Rooms.Hold(); if (!r.Ok) Toast(r.Reason); }

        // ---- 牌桌 ----
        /// <summary>和电脑玩：空位全由电脑坐，不用等人，也不用联网。</summary>
        public void Practice(int seats)
        {
            practiceSeats = seats; Rooms.Leave(); var rng = new System.Random(); var s = new TableSession { SeatCount = seats, LocalSeat = 0, Seed = rng.Next(1, int.MaxValue), FullRound = true }; s.Place = PlaceCatalog.Settle(GameSettings.Current.Place, s.Seed);
            for (int i = 0; i < seats; i++) s.Players.Add(new SeatPlayer { Seat = i, Name = i > 0 ? Lang.F("陪练{0}", i) : Me.Name != "" ? Me.Name : Nickname.Default, AnimalId = i == 0 ? Me.AnimalId : LocalRoomService.PickAnimal(s.Players.Select(p => p.AnimalId), rng), Look = i == 0 ? AnimalLook.Clean(Me.Look) : new AnimalLook(), IsLocal = i == 0, IsHost = i == 0 });
            EnterTable(s);
        }
        void EnterTable(TableSession s)
        {
            if (Application.isPlaying) foreach (var p in s.Players) PawsFactories.Characters.Warm(p.AnimalId, p.Look); // 趁着换场景，先在后台把大家的头和毛算好
            TableSession.Current = s; bool party = s.Game != ""; TableSession.Finished = party ? null : (Action<TableResult>)FinishTable; DetachHall(); Go(party ? PawsScenes.Party : PawsScenes.Table);
        }

        // ---- 接进来的小游戏 ----
        /// <summary>小游戏的场景载入好了，先问一声还要不要搭：可能这会儿已经收桌了。</summary>
        public bool PartyWanted => Rooms.PartyOpen && (going == null || going == PawsScenes.Party);
        /// <summary>正往小游戏里走，可是桌子已经收了。</summary>
        public bool PartyGone => !Rooms.PartyOpen && going == PawsScenes.Party;
        /// <summary>小游戏的画面搭好了，把画面和 Esc 菜单交给它。已经收桌了就直接回大堂。</summary>
        public void AttachParty()
        {
            if (!started) FirstOpen(); DetachTable(); AtParty = true; Show(null); PlaceDemoTag(true); MakeHint(); ToastUp = true; if (lost != null) LeaveParty(); else if (Rooms.Room == null) { DetachParty(); Go(PawsScenes.Boot); } else if (!Rooms.PartyOpen) EnterHall();
        }
        void DetachParty() { if (!AtParty) return; AtParty = false; ToastUp = false; DropHint(); PlaceDemoTag(false); }
        public void LeaveParty() { DetachParty(); Rooms.Leave(); afterBoot = () => new MenuPage(); Go(PawsScenes.Boot); }

        /// <summary>牌桌场景摆好了，把暂停菜单挂上去。直接打开牌桌场景时也走这里。</summary>
        public void AttachTable(Func<TableResult> result, Action<bool> block)
        {
            if (!started) FirstOpen();
            DetachTable(); tableResult = result ?? (() => new TableResult()); tableBlock = block; TableSession.Finished = FinishTable; Show(null); PlaceDemoTag(true);
            if (lost != null) { LeaveTable(); return; }   // 牌桌还没摆好，房主就走了
            MakeHint();
        }
        void MakeHint()
        {
            DropHint(); var h = Ui.Rect(TopLayer, 0, 0, 132, 38, new Color(.08f, .07f, .11f, .86f), 0, 6, "EscHint"); var r = h.rectTransform; r.anchorMin = r.anchorMax = r.pivot = Vector2.one; r.anchoredPosition = new Vector2(-20, -16); Ui.Label(r, Lang.T("Esc 菜单"), 0, 1, 132, 36, 20, FlowStyle.Cream, TextAnchor.MiddleCenter); hint = h.gameObject;
        }
        void DropHint() { if (hint != null) { Ui.Remove(hint); hint = null; } }
        void DetachTable() { tableResult = null; tableBlock = null; PlaceDemoTag(false); if (!AtHall) DropHint(); }

        public void OpenTableMenu() { tableBlock?.Invoke(true); if (hint != null) hint.SetActive(false); Show(new TableMenuPage()); }
        public void CloseTableMenu() { Show(null); if (hint != null) hint.SetActive(true); tableBlock?.Invoke(false); }
        public void EndTable() => FinishTable(tableResult != null ? tableResult() : new TableResult());
        void FinishTable(TableResult r)
        {
            if (Rooms.Room != null) Rooms.ReturnToLobby();   // 房主一收桌，大家都收
            DetachTable(); afterBoot = () => new ResultPage(r); Go(PawsScenes.Boot);
        }
        public void LeaveTable() { DetachTable(); Rooms.Leave(); practiceSeats = 0; afterBoot = () => new MenuPage(); Go(PawsScenes.Boot); }

        /// <summary>再来一局：和朋友玩就一起回大堂；和电脑玩就直接重开。</summary>
        public void PlayAgain()
        {
            if (Rooms.Room != null) EnterHall();
            else Practice(practiceSeats > 0 ? practiceSeats : TableSession.Current != null ? TableSession.Current.SeatCount : 4);
        }
        public void BackToMenu() { practiceSeats = 0; if (AtHall) { LeaveHall(); return; } if (AtParty) { LeaveParty(); return; } Rooms.Leave(); Show(new MenuPage()); }
    }
}
