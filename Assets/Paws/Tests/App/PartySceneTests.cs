using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Paws.App;
using Paws.Core;
using Paws.Flow;
using Paws.Party;
using Paws.Shared;

namespace Paws.Tests.App
{
    /// <summary>假装接进来了好几个小游戏：样品之外再添几个只有名字的。用完就撤掉。</summary>
    public sealed class ExtraGames : IDisposable
    {
        static readonly System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic; readonly object was;
        static void Set(string name, object v) => typeof(PartyGames).GetField(name, Hidden).SetValue(null, v);
        public ExtraGames(int n) { var l = PartyGames.Every.ToList(); was = l.ToList(); for (int i = 0; i < n; i++) l.Add(new Extra(i)); Set("every", l); PartyGames.Samples = true; Set("shown", null); }
        public void Dispose() { Set("every", was); Set("shown", null); PartyGames.Samples = false; }
        sealed class Extra : PartyRules
        {
            readonly int n; public Extra(int n) { this.n = n; } public override string Id => "zz" + n; public override string Name => "添的游戏" + n; public override string Hint => "只有名字"; public override int Min => 2; public override int Max => 6; public override IReadOnlyList<string> Guide => new[] { "只是占个位置。" }; public override IEnumerable<(string Zh, string En, string De)> Words => new (string, string, string)[0];
            public override IPartyGame NewGame(IReadOnlyList<SeatPlayer> people, Func<int, int> below) => throw new NotSupportedException(); public override IPartyTable Read(WireReader r) => throw new NotSupportedException(); public override (int Act, int N)? Think(IPartyTable table, int me) => null;
        }
    }

    /// <summary>接进来的小游戏的画面：从大堂叫人坐下，一直打到回大堂。每个小游戏都跑一遍；样品再细看桌上摆的对不对。</summary>
    public class PartySceneTests
    {
        const float Dt = 1f / 20; FlowApp app; PartyScene scene; readonly List<string> scenes = new List<string>(), logs = new List<string>(); LocalRoomService Rooms => (LocalRoomService)app.Rooms;
        static IEnumerable<string> Ids() => PartyGames.Every.Select(g => g.Id).DefaultIfEmpty("");
        [SetUp] public void Up() { PartyGames.Samples = true; PawsBootstrap.Register(); logs.Clear(); scenes.Clear(); PartyHost.Log = logs.Add; }
        [TearDown] public void Down() { PartyGames.Samples = false; PartyHost.Log = _ => { }; TableSession.Current = null; GameSettings.Apply(new GameSettings()); foreach (var g in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) UnityEngine.Object.DestroyImmediate(g); }

        void Open(string id, int seats, int friends = 1, bool ready = true)
        {
            string dir = Path.Combine(Path.GetTempPath(), "paws_party_tests"); if (Directory.Exists(dir)) Directory.Delete(dir, true); app = new FlowApp(FlowRunner.MakeCanvas(null), new FlowStore(dir), new LocalRoomService(5)) { LoadScene = scenes.Add }; app.Me.Name = "测试"; app.Me.AnimalId = "fox"; app.Me.Done = true; app.Rooms.Create("测试", "fox", 6, RoomAccess.Code, null); for (float t = 0; t < 40 && (app.Rooms.Room == null || app.Rooms.Room.Players.Count < friends + 1); t += .1f) app.Tick(.1f);
            app.EnterHall(); app.AttachHall(); Assert.IsTrue(app.Rooms.Call(id, "hotel", seats, true).Ok); for (float t = 0; t < 9 && app.Rooms.Party == null; t += .05f) app.Tick(.05f); Assert.AreEqual(PawsScenes.Party, scenes.Last()); Assert.IsFalse(app.AtHall); Assert.IsTrue(app.PartyWanted); scene = new GameObject("Party").AddComponent<PartyScene>(); scene.Build(app, TableSession.Current); app.AttachParty(); Assert.IsTrue(app.AtParty && app.Page == null); if (ready) app.Rooms.PartyReady(); Run(.1f);
        }
        void Run(float s) { for (float t = 0; t < s; t += Dt) { app.Tick(Dt); if (app.AtParty) scene.Step(Dt, app.Page != null || app.DialogOpen); } }
        bool Until(Func<bool> done, float most, Action each = null) { for (float t = 0; t < most; t += Dt) { if (done()) return true; each?.Invoke(); Run(Dt); } return done(); }
        /// <summary>轮到我时，照它自己的电脑补位那样做。</summary>
        void Auto() { var p = app.Rooms.Party; if (p?.Table == null || p.Stage != PartyStage.Play) return; var a = PartyGames.Find(TableSession.Current.Game).Think(p.Table, app.Rooms.Room.Me.Peer); if (a != null) scene.Setup.Do(a.Value.Act, a.Value.N); }

        /// <summary>联机的客人先收到“开始”，隔几十毫秒才收到桌面。场景先载入好了也要等着，不能当成收桌了退回大堂。</summary>
        [Test] public void Guest_SceneIsReadyBeforeTheTable_StaysAndWaits()
        {
            NetRoomService.OnlyThisPc = true; var h = new NetRoomService(); var g = new NetRoomService();
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "paws_party_tests"); if (Directory.Exists(dir)) Directory.Delete(dir, true); app = new FlowApp(FlowRunner.MakeCanvas(null), new FlowStore(dir), g) { LoadScene = scenes.Add }; app.Me.Name = "阿珍"; app.Me.AnimalId = "otter"; app.Me.Done = true; double last = NetPipe.Clock;
                bool Wait(Func<bool> done, double most = 9) { double end = NetPipe.Clock + most; while (NetPipe.Clock < end && !done()) { double now = NetPipe.Clock; float dt = (float)(now - last); last = now; h.Tick(dt); app.Tick(dt); if (app.AtParty) scene.Step(dt); System.Threading.Thread.Sleep(1); } return done(); }
                h.Create("房主", "fox", 4, RoomAccess.Code, null); RoomReply got = null; g.Join(h.Room.Code, "阿珍", "otter", r => got = r); Assert.IsTrue(Wait(() => got != null)); Assert.IsTrue(got.Ok); app.EnterHall(); app.AttachHall(); h.Started += _ => h.PartyReady();
                bool started = false, early = false, wanted = false, gone = true; g.Started += s => { started = true; early = g.Party == null; wanted = app.PartyWanted; gone = app.PartyGone; scene = new GameObject("Party").AddComponent<PartyScene>(); scene.Build(app, s); app.AttachParty(); g.PartyReady(); };
                Assert.IsTrue(h.Call("sample", "train", 3, true).Ok); Assert.IsTrue(Wait(() => started)); Assert.IsTrue(early, "这时候桌面还没到"); Assert.IsTrue(wanted); Assert.IsFalse(gone); Assert.IsTrue(app.AtParty); Assert.AreEqual(PawsScenes.Party, scenes.Last()); Assert.IsTrue(Wait(() => g.Party != null && g.Party.Stage == PartyStage.Play), "桌面到了就接着玩"); Assert.IsTrue(app.AtParty); Assert.IsNull(scene.Failed);
                h.CloseParty(); Assert.IsTrue(Wait(() => scenes.Last() == PawsScenes.Hall), "真的收桌了才回大堂"); Assert.IsFalse(app.AtParty);
            }
            finally { h.Leave(); g.Leave(); NetRoomService.OnlyThisPc = false; }
        }
        /// <summary>每个小游戏：坐下、打完、看名次、回大堂，画面一次错都没有；名次和积分板对得上。</summary>
        [Test] public void EveryGame_FromSittingDown_ToTheHall([ValueSource(nameof(Ids))] string id)
        {
            var g = PartyGames.Find(id); foreach (int seats in new[] { g.Min, g.Max }.Distinct())
            {
                Open(id, seats); Assert.IsNull(scene.Failed); Assert.AreEqual(seats, scene.Room.Rigs.Count); Assert.IsNotNull(scene.Room.Eyes.Camera); Assert.IsTrue(Until(() => app.Rooms.Party.Stage == PartyStage.Done, 3600, Auto), "打不完"); Assert.IsNull(scene.Failed); if (g.UsesChips) { Run(.2f); Assert.AreEqual(PartySheet.Ranking, scene.Curtain.Now); foreach (var r in app.Board.Rows) Assert.AreEqual(app.Rooms.Room.Players.First(p => p.Peer == r.Peer).Chips, r.Chips); }
                Assert.IsTrue(Until(() => !app.AtParty, 20)); Assert.AreEqual(PawsScenes.Hall, scenes.Last()); Assert.AreEqual(RoomPhase.Lobby, app.Rooms.Room.Phase); CollectionAssert.IsEmpty(logs); UnityEngine.Object.DestroyImmediate(scene.gameObject);
            }
        }
        /// <summary>样品：手里的牌、桌上的牌和筹码、字牌、按钮，跟着桌面走；该收的都收走。</summary>
        [Test] public void Sample_TableShowsWhatIsThere()
        {
            Open("sample", 4, 1, false); var room = (PartyRoom)scene.Room; int me = app.Rooms.Room.Me.Peer; Assert.AreEqual(PartySheet.Wait, scene.Curtain.Now); app.Rooms.PartyReady(); Run(.2f); Assert.AreEqual(PartySheet.None, scene.Curtain.Now);
            Assert.AreEqual(1, room.Body(me).Held.Count); Assert.AreNotEqual(Poker.Hidden, room.Body(me).Held[0]); foreach (var p in scene.Setup.People) if (p.Peer != me) CollectionAssert.AreEqual(new[] { Poker.Hidden }, room.Body(p.Peer).Held); Assert.AreEqual(4, room.On.Piles); Assert.AreEqual("100", room.Tags.Say("bet" + me)); Assert.AreEqual("", room.Bar.Keys);
            Assert.IsTrue(Until(() => room.Bar.Keys == "12", 60)); app.Escape(); Run(.1f); Assert.IsTrue(app.Page is PartyMenuPage); Assert.AreEqual("", room.Bar.Keys, "开着菜单按不动"); Assert.IsFalse(room.Bar.Press('1')); app.Escape(); Run(.1f); Assert.IsNull(app.Page); Assert.IsFalse(room.Bar.Press('9')); Assert.IsTrue(room.Bar.Press('1')); Run(.1f); Assert.AreEqual("200", room.Tags.Say("bet" + me)); Assert.AreEqual("", room.Bar.Keys);
            Assert.IsTrue(Until(() => room.Tags.Say("bet" + me) == null, 60), "分完钱，注收走了"); Run(1); Assert.AreEqual(0, room.On.Piles); Assert.AreEqual(0, room.On.Moving); Assert.AreEqual(4, room.On.Cards); Assert.AreEqual(0, room.Body(me).Held.Count);
        }
        /// <summary>每个小游戏里都一样：按住 Q，自己的手马上动，桌上的人都知道；一直按着就一口接一口；松开就收。开了菜单当松开。</summary>
        [Test] public void EveryGame_HoldQToSmoke([ValueSource(nameof(Ids))] string id)
        {
            InputSystem.settings.SetInternalFeatureFlag("RUN_PLAYER_UPDATES_IN_EDIT_MODE", true); var kb = InputSystem.AddDevice<Keyboard>("TestKeys"); try
            {
                void Hold(bool on) { InputSystem.QueueStateEvent(kb, on ? new KeyboardState(Key.Q) : new KeyboardState()); InputSystem.Update(); kb.MakeCurrent(); }
                Open(id, PartyGames.Find(id).Min); var room = (PartyRoom)scene.Room; int me = app.Rooms.Room.Me.Peer; var mine = room.Smoke(me); bool Told() => app.Rooms.Party.Purses.First(p => p.Peer == me).Smoking; Run(.2f); Assert.IsFalse(mine.Busy); Assert.IsTrue(room.Screen.Find("KeyHint").gameObject.activeSelf);
                Hold(true); Run(.1f); Assert.IsTrue(mine.Smoking && mine.Busy); Assert.IsTrue(Told(), "告诉大家了"); Assert.IsFalse(Rooms.PartyHost.Broken); int most = 0; for (float t = 0; t < 3; t += .1f) { Run(.1f); most = Mathf.Max(most, mine.Puffs); } Assert.IsTrue(mine.Busy, "按着就一直抽"); Assert.Greater(most, 0, "吐出来的烟");
                Hold(false); Run(.7f); Assert.IsFalse(mine.Smoking || mine.Busy, "松开就放下"); Assert.IsFalse(Told()); Hold(true); Run(.1f); Assert.IsTrue(Told()); app.Escape(); Run(.7f); Assert.IsFalse(mine.Smoking || Told(), "开着菜单当松开了"); app.Escape(); Run(.1f); Assert.IsTrue(Told(), "关了菜单还按着，接着抽"); Hold(false); Run(.1f); Assert.IsFalse(Told()); Assert.IsNull(scene.Failed);
            }
            finally { InputSystem.RemoveDevice(kb); InputSystem.settings.SetInternalFeatureFlag("RUN_PLAYER_UPDATES_IN_EDIT_MODE", false); }
        }
        /// <summary>每个小游戏里都一样：鼠标指着谁按右键就揍谁，脸上青 3 秒；别人揍我我也看得到；开着菜单不算；不碰筹码。</summary>
        [Test] public void EveryGame_RightClickPunches([ValueSource(nameof(Ids))] string id)
        {
            InputSystem.settings.SetInternalFeatureFlag("RUN_PLAYER_UPDATES_IN_EDIT_MODE", true); var mouse = InputSystem.AddDevice<Mouse>("TestMouse"); try
            {
                Open(id, PartyGames.Find(id).Max); var room = (PartyRoom)scene.Room; int me = app.Rooms.Room.Me.Peer; var look = (Paws.World.SeatCameraView)room.Eyes; room.Eyes.Camera.aspect = 16f / 9; Run(.2f); int landed = 0; room.Fight.Landed += (a, b, side) => { if (a == me) landed++; }; int[] Purses() => app.Rooms.Party.Purses.Select(p => p.Chips + p.OnTable).ToArray();
                void Right(Vector2 at) { foreach (bool down in new[] { false, true, false }) { InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Right, down)); InputSystem.Update(); mouse.MakeCurrent(); Run(Dt); } }
                Vector2 Find(int who) { for (float x = 0; x <= 1; x += .1f) foreach (int s in new[] { 1, -1 }) { look.LookNow(x * s, 0); var c = room.Eyes.Camera.WorldToViewportPoint(scene.Room.Rigs[scene.Setup.Of(who).Seat].Root.TransformPoint(new Vector3(0, 1.13f, .04f))); if (c.z > .3f && c.x > .1f && c.x < .9f && room.Fight.At(c) == who) return room.Eyes.Camera.ViewportToScreenPoint(c); } Assert.Fail("看不见 " + who); return default; }
                foreach (var p in scene.Setup.People.Where(p => p.Peer != me)) { var at = Find(p.Peer); int n = landed; Right(at); Assert.IsTrue(room.Fight.Busy(me)); Run(HandTiming.PunchHit + .1f); Assert.AreEqual(n + 1, landed); Assert.Greater(room.Fight.Blue(p.Peer), 2, p.Name); Run(1); Assert.IsFalse(room.Fight.Busy(me)); Assert.AreEqual(Vector3.one, room.Body(me).Rig.Arm(HandSide.Right).Elbow.localScale, "手臂变回原来的长短"); }
                Run(3.2f); int foe = scene.Setup.People.First(p => p.Peer != me).Peer; Right(new Vector2(2, 2)); Assert.IsFalse(room.Fight.Busy(me), "没指着人"); app.Escape(); Run(.1f); Right(Find(foe)); Assert.IsFalse(room.Fight.Busy(me), "开着菜单打不了"); app.Escape(); Run(.1f);
                scene.Setup.Punches(foe, me); Run(HandTiming.PunchHit + .1f); Assert.Greater(room.Fight.Blue(me), 2, "别人揍我"); Assert.IsNull(scene.Failed); CollectionAssert.IsEmpty(logs);
            }
            finally { InputSystem.RemoveDevice(mouse); InputSystem.settings.SetInternalFeatureFlag("RUN_PLAYER_UPDATES_IN_EDIT_MODE", false); }
        }
        /// <summary>画面出错只影响自己这一桌：说一声，照样能打完回大堂。</summary>
        [Test] public void BrokenPicture_DoesNotStopTheGame()
        {
            Open("sample", 3); LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("画面出错了")); UnityEngine.Object.DestroyImmediate(scene.Room.Rigs[1].Root.gameObject); Run(1); Assert.IsNotNull(scene.Failed); Assert.AreEqual(PartySheet.Lame, scene.Curtain.Now); Assert.IsTrue(Until(() => !app.AtParty, 400)); Assert.AreEqual(PawsScenes.Hall, scenes.Last());
        }
        /// <summary>房主在菜单里收桌；还在换场景时桌子就收了，也会回大堂；离开就回主菜单。</summary>
        [Test] public void Menu_CloseAndLeave()
        {
            Open("sample", 3); Run(3); app.Escape(); Click("Close"); Assert.IsNull(app.Page); Assert.IsTrue(Until(() => !app.AtParty, 3)); Assert.AreEqual(PawsScenes.Hall, scenes.Last()); Assert.AreEqual(Chips.Start, app.Rooms.Room.Me.Chips); UnityEngine.Object.DestroyImmediate(scene.gameObject);
            app.AttachHall(); app.Rooms.Call("sample", "hotel", 3, true); for (float t = 0; t < 9 && app.Rooms.Party == null; t += .05f) app.Tick(.05f); app.Rooms.CloseParty(); app.Tick(.1f); Assert.IsTrue(app.PartyGone); app.AttachParty(); Assert.IsFalse(app.AtParty); Assert.AreEqual(PawsScenes.Hall, scenes.Last()); Open("sample", 3); app.Escape(); Click("Leave"); Assert.IsTrue(app.DialogOpen); app.Reachable().OfType<PawsButton>().First(b => b.name == "Btn_离开").onClick.Invoke(); Assert.AreEqual(PawsScenes.Boot, scenes.Last()); Assert.IsNull(app.Rooms.Room);
        }
        void Click(string n) => app.Reachable().OfType<PawsButton>().First(b => b.name == n).onClick.Invoke();
        /// <summary>接进来很多游戏时，挑游戏那一页会翻页，每个都点得到，右边的字和按钮都在卡片里。</summary>
        [Test] public void GamePage_FitsPluggedGames()
        {
            Open("sample", 3); app.Rooms.CloseParty(); Until(() => !app.AtParty, 3); app.AttachHall(); app.Use(HallDo.Game, "sample"); Assert.IsTrue(app.Page is GamePage); foreach (string n in new[] { "Game_sample", "Place_train", "Seats2", "Seats6", "Bots", "Go" }) Assert.IsTrue(app.PageLayer.GetComponentsInChildren<PawsButton>().Any(b => b.name == n), n); Click("Place_train"); Click("Seats5"); Click("Go"); Assert.AreEqual("sample", app.Rooms.Room.Game); Assert.AreEqual("train", app.Rooms.Room.Place); Assert.AreEqual(5, app.Rooms.Room.Chairs);
        }
        /// <summary>两三个人的桌也开得成：存设置时座位最少是 4，开桌要用刚才挑的那个数。</summary>
        [Test] public void GamePage_SmallTablesStaySmall()
        {
            Open("sample", 3, 0); app.Rooms.CloseParty(); Until(() => !app.AtParty, 3); app.AttachHall(); foreach (int n in new[] { 2, 3 }) { app.Use(HallDo.Game, "sample"); if (!app.PageLayer.GetComponentsInChildren<PawsButton>().First(b => b.name == "Seats" + n).interactable) continue; Click("Seats" + n); Click("Go"); Assert.AreEqual(n, app.Rooms.Room.Chairs); app.Rooms.Hold(); Run(.1f); }
        }
        /// <summary>每个小游戏的牌：有自己一副的，手里、桌上都用那一副；桌椅在哪里打都一样。</summary>
        [Test] public void EveryGame_OwnCards_AndTheSameTable([ValueSource(nameof(Ids))] string id)
        {
            var sheet = PartyGames.Find(id).Cards ?? CardSheet.Standard; Assert.IsNotNull(Resources.Load<Texture2D>(sheet.Picture), sheet.Picture); foreach (int c in sheet.Samples) Assert.That(sheet.Cell(c), Is.InRange(0, sheet.Columns * sheet.Rows - 1)); Assert.Less(sheet.Back, sheet.Columns * sheet.Rows);
            var a = PokerLook.Make(sheet.Samples[0], null, sheet); var b = PokerLook.Make(Poker.Hidden, null, sheet); try { Assert.AreEqual(2, a.GetComponent<MeshRenderer>().sharedMaterials.Length); Assert.AreSame(Resources.Load<Texture2D>(sheet.Picture), a.GetComponent<MeshRenderer>().sharedMaterials[0].GetTexture("_BaseMap")); var both = b.GetComponent<MeshRenderer>().sharedMaterials; Assert.AreSame(both[0], both[1], "扣着的牌两面都是牌背"); Assert.AreNotSame(a.GetComponent<MeshFilter>().sharedMesh, b.GetComponent<MeshFilter>().sharedMesh); } finally { UnityEngine.Object.DestroyImmediate(a.gameObject); UnityEngine.Object.DestroyImmediate(b.gameObject); }
            var tables = new List<string>(); foreach (var p in PlaceCatalog.All) { var root = new GameObject("Place"); try { var t = PawsFactories.PlainTable(root.transform, 4, p.Id); tables.Add(string.Join("|", t.Root.Find("RoundTable").GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh.GetInstanceID() + ":" + f.GetComponent<MeshRenderer>().sharedMaterial.GetInstanceID()))); } finally { UnityEngine.Object.DestroyImmediate(root); } } Assert.AreEqual(1, tables.Distinct().Count(), "接进来的小游戏都用同一张桌子"); Assert.IsNotEmpty(tables[0]);
        }
        /// <summary>游戏多到一页放不下：翻着看，每个都挑得到；从牌子过来的，直接翻到它那一页。</summary>
        [Test] public void GamePage_TurnsPages()
        {
            Open("sample", 3); app.Rooms.CloseParty(); Until(() => !app.AtParty, 3); app.AttachHall(); using (new ExtraGames(5))
            {
                app.Show(new GamePage()); var seen = new List<string>(); PawsButton B(string n) => app.PageLayer.GetComponentsInChildren<PawsButton>().FirstOrDefault(b => b.name == n); for (int page = 0; page < 9; page++)
                {
                    Canvas.ForceUpdateCanvases(); var here = app.PageLayer.GetComponentsInChildren<PawsButton>().Where(b => b.name.StartsWith("Game_")).ToList(); Assert.That(here.Count, Is.InRange(1, 5)); foreach (var b in here) { b.onClick.Invoke(); Assert.IsTrue(b.Chosen, b.name); seen.Add(b.name.Substring(5)); } Assert.IsFalse(B("PagePrev").interactable != page > 0); if (!B("PageNext").interactable) break; Click("PageNext");
                }
                CollectionAssert.AreEqual(GameCatalog.All.Select(g => g.Id), seen); Assert.AreEqual(3 + PartyGames.All.Count(g => g.Id != GameCatalog.Holdem), seen.Count); Assert.Greater(seen.Count, 8); app.Escape(); app.Use(HallDo.Game, "zz4"); Assert.IsTrue(B("Game_zz4").Chosen, "从牌子过来，翻到它那一页"); app.Escape();
            }
        }
    }
}
