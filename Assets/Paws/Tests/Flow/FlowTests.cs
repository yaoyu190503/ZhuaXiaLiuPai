using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.Tests.Flow
{
    public class FlowTests
    {
        string dir; GameObject canvas; FlowApp app; readonly List<string> scenes = new List<string>();
        [SetUp] public void Up() { dir = Path.Combine(Path.GetTempPath(), "paws_test_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); scenes.Clear(); Open(); }
        [TearDown] public void Down() { Close(); Object.DestroyImmediate(canvas); Directory.Delete(dir, true); GameSettings.Apply(new GameSettings()); TableSession.Current = null; TableSession.Finished = null; }
        void Close() { if (canvas != null) app.Show(null); }
        void Open() { Close(); if (canvas != null) Object.DestroyImmediate(canvas); var c = FlowRunner.MakeCanvas(null); canvas = c.gameObject; app = new FlowApp(c, new FlowStore(dir), new LocalRoomService(3)) { LoadScene = scenes.Add }; app.BootReady(); }
        void Run(float sec) { for (float t = 0; t < sec; t += .05f) app.Tick(.05f); }
        void Click(string name) { var b = app.Reachable().OfType<PawsButton>().FirstOrDefault(x => x.name == name); Assert.IsNotNull(b, "找不到能点的按钮 " + name + "，当前页 " + app.Page?.GetType().Name); b.onClick.Invoke(); }
        void At<T>() where T : Page => Assert.IsInstanceOf<T>(app.Page);
        void Type(string s) => app.PageLayer.GetComponentInChildren<InputField>().text = s;
        void FirstRun(string name) { Click("Btn_进店"); At<NamePage>(); Type(name); Click("Next"); At<RolePage>(); Click("Face_otter"); Click("Ok"); At<MenuPage>(); }
        /// <summary>初始界面 → 自定义角色 → 自定义角色外观。</summary>
        void Dress() { Click("Customize"); At<RolePage>(); Click("Dress"); At<MakeoverPage>(); }
        /// <summary>打扮完先回到选角色界面，再回初始界面。</summary>
        void Dressed() { Click("Done"); At<RolePage>(); Click("Ok"); At<MenuPage>(); }

        [Test] public void WholeRound_FromSplashToPlayAgain()
        {
            At<SplashPage>(); FirstRun("小🦊狐"); Click("Btn_开一局"); Click("Seats5"); Click("Go"); Run(1); InHall(); Assert.AreEqual(6, app.Rooms.Room.SeatCount); app.Use(HallDo.Game, GameCatalog.Paws); At<GamePage>(); Assert.IsTrue(B("Seats5").Chosen, "选过的还记着");
            Click("Go"); InHall(); Run(1); Assert.AreEqual(PawsScenes.Table, scenes.Last()); Assert.AreEqual(5, TableSession.Current.Players.Count); Assert.AreEqual("小🦊狐", TableSession.Current.Players[TableSession.Current.LocalSeat].Name); Assert.AreEqual("otter", TableSession.Current.Players[TableSession.Current.LocalSeat].AnimalId);
            bool blocked = false; app.AttachTable(() => new TableResult { Played = 3 }, b => blocked = b); Assert.IsNull(app.Page); app.Escape(); At<TableMenuPage>(); Assert.IsTrue(blocked); app.Escape(); Assert.IsFalse(blocked); Assert.IsNull(app.Page);
            app.Escape(); Click("End"); Assert.AreEqual(PawsScenes.Boot, scenes.Last()); app.BootReady(); At<ResultPage>(); Click("Again"); InHall(); Assert.AreEqual(RoomPhase.Lobby, app.Rooms.Room.Phase);
        }
        /// <summary>换页面、进出大堂、打牌、改画质都不碰窗口，玩家自己切的全屏就不会被缩回去；只有刚打开游戏和改窗口设置时才动。</summary>
        [Test] public void Window_OnlyMovesWhenItsSettingChanges()
        {
            Close(); int n = 0, q = 0; bool full = false; var c = FlowRunner.MakeCanvas(null); Object.DestroyImmediate(canvas); canvas = c.gameObject; app = new FlowApp(c, new FlowStore(dir), new LocalRoomService(3)) { LoadScene = scenes.Add, ApplyScreen = _ => q++, ApplyWindow = s => { n++; full = s.Fullscreen; } }; app.BootReady(); Assert.AreEqual(1, n, "打开时摆一次");
            FirstRun("阿珍"); Click("Btn_开一局"); Click("Seats5"); Click("Go"); Run(1); InHall(); app.Use(HallDo.Game, GameCatalog.Paws); Click("Go"); InHall(); Run(1); app.AttachTable(() => new TableResult { Played = 3 }, _ => { }); app.Escape(); Click("End"); app.BootReady(); Click("Again"); InHall(); app.Escape(); Assert.AreEqual(1, n, "走一整圈都没碰窗口"); Assert.Greater(q, 1);
            app.Show(new SettingsPage(() => { })); Click("画质0"); Assert.AreEqual(1, n, "改画质不动窗口"); Click("窗口1"); Assert.AreEqual(2, n); Assert.IsTrue(full);
        }
        /// <summary>算题：答对一题手里多一个筹码，答错不扣，亮完答案换下一题；键盘上 1 要等一下 0。</summary>
        [Test] public void Sums_EarnChips()
        {
            FirstRun("阿珍"); Click("Btn_开一局"); Click("Go"); Run(1); InHall(); app.Use(HallDo.Chips, ""); Click("Btn_算题赚筹码"); At<SumPage>(); var p = (SumPage)app.Page; int start = app.Rooms.Room.Me.Chips, right = 0; for (int i = 0; i < 24; i++) { var s = p.Now; Assert.IsTrue(s.Fine); bool good = i % 4 != 3; Click("Num" + (good ? s.Answer : (s.Answer + 1) % 11)); if (good) right++; Assert.IsTrue(p.Showing); p.Answer(s.Answer); Assert.AreEqual(right * SumPay.Each, p.Earned, "一题只算一次"); Run(2); Assert.AreNotEqual(s, p.Now); }
            Assert.AreEqual(start + right * SumPay.Each, app.Rooms.Room.Me.Chips); while (p.Now.Answer != 10) { p.Answer(p.Now.Answer); right++; Run(.6f); } var ten = p.Now; p.Type(1); Assert.IsFalse(p.Showing, "等着看有没有 0"); p.Type(0); right++; Assert.IsTrue(p.Showing); Assert.AreEqual(right * SumPay.Each, p.Earned); Run(1); app.Escape(); InHall(); Assert.AreEqual(ten.Answer, 10);
        }
        PawsButton B(string n) => app.PageLayer.GetComponentsInChildren<PawsButton>(true).First(b => b.name == n);
        /// <summary>正要进大堂的话，当作场景载入好了；然后确认人在大堂里、没有页面挡着。</summary>
        void InHall() { if (!app.AtHall) { Assert.AreEqual(PawsScenes.Hall, scenes.Last()); Assert.IsTrue(app.HallWanted); app.AttachHall(); } Assert.IsTrue(app.AtHall && app.Walking); Assert.IsNull(app.Page); }

        [Test] public void Relaunch_SkipsNameAndAnimal() { FirstRun("阿珍"); Open(); Assert.AreEqual("阿珍", app.Me.Name); Assert.AreEqual("otter", app.Me.AnimalId); Click("Btn_进店"); At<MenuPage>(); }
        [Test] public void EmptyName_BecomesDefault_BadNameStays() { Click("Btn_进店"); Type("猫"); Click("Next"); At<NamePage>(); Type("  "); Click("Next"); At<RolePage>(); Assert.AreEqual(Nickname.Default, app.Me.Name); }

        AnimalLook Wearing => ((MakeoverPage)app.Page).Current;
        [Test] public void Makeover_IsSaved_AndReachesTheTable()
        {
            FirstRun("阿珍"); Dress(); Click("hat_2"); Click("earring_1"); Click("glasses_1"); Click("neck_1"); Click("trim_3"); Click("Tab2"); Click("outfit_5"); Click("cloth_4"); Click("Tab3"); Click("fur_12"); Click("light_1");
            Click("Tab1"); foreach (var s in app.PageLayer.GetComponentsInChildren<Slider>()) s.value = s.maxValue; Click("ears_same"); string key = Wearing.Key; Assert.AreEqual(1.25f, Wearing.Eyes, .001f); Assert.AreEqual(1.4f, Wearing.Nose, .001f); Assert.AreEqual(1, Wearing.Ears); Dressed();
            Assert.AreEqual("fedora", app.Me.Look.Hat); Assert.AreEqual("vest", app.Me.Look.Outfit); Assert.AreEqual(LookCatalog.FurColors[11].Id, app.Me.Look.Fur); Open(); Assert.AreEqual(key, app.Me.Look.Key, "重开以后打扮还在"); Click("Btn_进店");
            Click("Btn_开一局"); Click("Seats4"); Click("Solo"); Assert.AreEqual(key, TableSession.Current.Players[0].Look.Key); Assert.IsTrue(TableSession.Current.Players.Skip(1).All(p => p.Look.Plain)); app.Show(new CreatePage()); Click("Go"); Run(1); InHall(); Assert.AreEqual(key, app.Rooms.Room.Me.Look.Key);
        }
        [Test] public void Makeover_ResetShuffleAndBack()
        {
            FirstRun("阿珍"); Dress(); for (int i = 0; i < 60; i++) { string old = Wearing.Key; Click("Shuffle"); Assert.AreNotEqual(old, Wearing.Key); Assert.AreEqual(Wearing.Key, AnimalLook.Clean(Wearing).Key, "随机出来的都要在认识的范围里"); }
            app.Escape(); Assert.IsTrue(app.DialogOpen, "没保存要先问一句"); Click("Btn_接着打扮"); At<MakeoverPage>(); Click("Reset"); Assert.IsTrue(Wearing.Plain); app.Escape(); At<RolePage>(); app.Escape(); At<MenuPage>(); Assert.IsTrue(app.Me.Look.Plain);
        }
        [Test] public void SwappingAnimal_KeepsClothes_DropsFurAndSizes()
        {
            FirstRun("阿珍"); app.Me.Look = new AnimalLook { Hat = "crown", Outfit = "stripe", Fur = "#7FB2D9", Eyes = 1.2f }; Click("Btn_个人资料"); Click("Swap"); At<RolePage>(); Click("Face_fox"); Click("Ok"); At<ProfilePage>(); Click("Dress"); Assert.AreEqual("crown", Wearing.Hat); Assert.AreEqual("stripe", Wearing.Outfit); Assert.AreEqual("", Wearing.Fur); Assert.AreEqual(1, Wearing.Eyes);
            Click("hat_0"); Click("Done"); At<ProfilePage>(); Assert.AreEqual("crown", app.Me.Look.Hat, "没按保存之前不算数"); Click("Save"); Assert.AreEqual("", app.Me.Look.Hat); Assert.AreEqual("fox", app.Me.AnimalId);
        }
        static List<string> Ready => AnimalCatalog.All.Where(a => a.ModelReady).Select(a => a.Id).ToList();
        /// <summary>初始界面只有一只动物和左右箭头，翻一下马上存好；头像和随机都在下一步。</summary>
        [Test] public void Menu_ArrowsOnly()
        {
            FirstRun("阿珍"); app.Me.Look = new AnimalLook { Hat = "crown", Fur = "#7FB2D9" }; app.Show(new MenuPage()); var ready = Ready; int at = ready.IndexOf("otter"); Assert.IsFalse(app.Reachable().Any(b => b.name.StartsWith("Face_") || b.name == "AnimalRandom"), "初始界面不放头像");
            Click("AnimalNext"); At<MenuPage>(); Assert.AreEqual(ready[(at + 1) % ready.Count], app.Me.AnimalId); Assert.AreEqual(app.Me.AnimalId, app.Page.Preview.AnimalId); Assert.AreEqual("crown", app.Me.Look.Hat); Assert.AreEqual("", app.Me.Look.Fur, "毛色回到新动物自己的");
            Click("AnimalPrev"); Assert.AreEqual("otter", app.Me.AnimalId); var seen = new HashSet<string>(); foreach (string _ in ready) { Click("AnimalPrev"); seen.Add(app.Me.AnimalId); } Assert.AreEqual(ready.Count, seen.Count, "一圈都翻得到"); Assert.AreEqual("otter", app.Me.AnimalId); Click("AnimalNext"); string now = app.Me.AnimalId; Open(); Assert.AreEqual(now, app.Me.AnimalId, "重开还在");
        }
        /// <summary>下一步的选角色界面：左右箭头、点头像、随机都行，选了马上存好，怎么离开都算数，带到牌桌上。</summary>
        [Test] public void Role_PickAnotherAnimal()
        {
            FirstRun("阿珍"); app.Me.Look = new AnimalLook { Hat = "crown", Fur = "#7FB2D9" }; Click("Customize"); At<RolePage>(); var ready = Ready; int at = ready.IndexOf("otter"); string Lit() => app.Reachable().OfType<PawsButton>().Single(b => b.name.StartsWith("Face_") && b.Chosen).name; Assert.AreEqual("Face_otter", Lit()); Assert.AreEqual(20, app.Reachable().Count(b => b.name.StartsWith("Face_")), "二十只一页看完");
            Click("AnimalNext"); Assert.AreEqual(ready[(at + 1) % ready.Count], app.Me.AnimalId); Assert.AreEqual("Face_" + app.Me.AnimalId, Lit()); Assert.AreEqual("crown", app.Me.Look.Hat); Assert.AreEqual("", app.Me.Look.Fur); Click("AnimalPrev"); Assert.AreEqual("otter", app.Me.AnimalId);
            for (int i = 0; i < 40; i++) { string was = app.Me.AnimalId; Click("AnimalRandom"); Assert.AreNotEqual(was, app.Me.AnimalId, "随机总会换一只"); Assert.AreEqual("Face_" + app.Me.AnimalId, Lit()); }
            foreach (string id in ready) { Click("Face_" + id); At<RolePage>(); Assert.AreEqual(id, app.Me.AnimalId, "点哪只就是哪只"); Assert.AreEqual(id, app.Page.Preview.AnimalId); Assert.AreEqual("Face_" + id, Lit()); }
            Click("Face_fox"); app.Escape(); At<MenuPage>(); Assert.AreEqual("fox", app.Page.Preview.AnimalId, "直接返回也算选好了"); Open(); Assert.AreEqual("fox", app.Me.AnimalId, "重开还在"); Click("Btn_进店"); Click("Btn_开一局"); Click("Seats4"); Click("Solo"); Assert.AreEqual("fox", TableSession.Current.Players[0].AnimalId);
        }
        /// <summary>第一次启动：选到一半返回去改名字，再回来还是刚才那只；没点“就选它”不算设置完成。</summary>
        [Test] public void FirstRun_BackKeepsThePick() { Click("Btn_进店"); Type("阿珍"); Click("Next"); Click("Face_panda"); Assert.IsFalse(app.Me.Done); app.Escape(); At<NamePage>(); Click("Next"); At<RolePage>(); Assert.AreEqual("panda", app.Page.Preview.AnimalId); Click("Dress"); Click("hat_1"); Click("Done"); At<RolePage>(); Click("Ok"); At<MenuPage>(); Assert.AreEqual("panda", app.Me.AnimalId); Assert.AreEqual("beret", app.Me.Look.Hat); Assert.IsTrue(app.Me.Done); }
        /// <summary>翻牌：翻到一半是两张牌背，翻完三张牌都回到原位，不留东西；连着点也不乱。</summary>
        [Test] public void Menu_CardsTurnOver()
        {
            FirstRun("阿珍"); var cards = app.PageLayer.GetComponentsInChildren<RectTransform>().First(r => r.name == "Cards"); string Look() => string.Join("|", cards.Cast<RectTransform>().Select(r => r.name + r.anchoredPosition + r.localEulerAngles.z.ToString("0") + r.localScale)); string was = Look(); CardTurn.Always = true;
            try
            {
                foreach (string arrow in new[] { "AnimalNext", "AnimalPrev", "AnimalNext" })
                {
                    Click(arrow); var turn = ((MenuPage)app.Page).Cards; Assert.IsTrue(turn.Turning); Assert.AreEqual(4, cards.childCount); var me = (RectTransform)cards.Find("Me"); bool Hidden() => me.Find("Turned").gameObject.activeSelf; turn.Pose(.3f); Assert.IsTrue(Hidden(), "前半程是牌背"); turn.Pose(.5f); Assert.Less(me.localScale.x, .05f, "立起来的那一下"); turn.Pose(.7f); Assert.IsFalse(Hidden(), "后半程翻出来了");
                    if (arrow == "AnimalPrev") continue; for (int i = 0; i < 20; i++) app.Tick(.05f); Assert.IsFalse(turn.Turning); Assert.AreEqual(was, Look());
                }
                Click("AnimalNext"); Click("Btn_设置"); Assert.IsFalse(Resources.FindObjectsOfTypeAll<RenderTexture>().Any(t => t.name == "AnimalPhoto"), "翻到一半换页，照片也收走");
            }
            finally { CardTurn.Always = false; }
        }
        /// <summary>自定义角色页里能改名字：点完成才存，不合格不放行，返回会先问。</summary>
        [Test] public void Makeover_RenamesToo()
        {
            FirstRun("阿珍"); void Type(string s) => app.PageLayer.GetComponentInChildren<InputField>().text = s; Dress(); Assert.AreEqual("阿珍", app.PageLayer.GetComponentInChildren<InputField>().text); Type("老周"); app.Escape(); Assert.IsTrue(app.DialogOpen, "改了名字没存，先问一句"); Click("Btn_接着打扮"); Dressed(); Assert.AreEqual("老周", app.Me.Name);
            Dress(); Type("啊"); Click("Done"); At<MakeoverPage>(); Type("一二三四五六七八九十一二三"); Click("Done"); At<MakeoverPage>(); Assert.AreEqual("老周", app.Me.Name); Type("小满"); Click("hat_2"); Click("Tab2"); Dressed(); Assert.AreEqual("小满", app.Me.Name); Assert.AreNotEqual("", app.Me.Look.Hat); Open(); Assert.AreEqual("小满", app.Me.Name, "重开还在");
            Click("Btn_进店"); Click("Btn_个人资料"); Click("Dress"); Type("狐狸"); Click("Done"); At<ProfilePage>(); Assert.AreEqual("狐狸", app.PageLayer.GetComponentInChildren<InputField>().text); Assert.AreEqual("小满", app.Me.Name, "个人资料页还没按保存"); Click("Save"); Assert.AreEqual("狐狸", app.Me.Name);
        }
        /// <summary>鼠标滑过按钮响一声；鼠标没动、按钮按不了，都不响。</summary>
        [Test] public void Hover_Pops()
        {
            FirstRun("阿珍"); void Over(PawsButton b, float move) => b.OnPointerEnter(new UnityEngine.EventSystems.PointerEventData(null) { delta = new Vector2(move, 0) }); var all = app.Reachable().OfType<PawsButton>().ToList(); int n = UiSounds.Pops; foreach (var b in all) Over(b, 4); Assert.AreEqual(n + all.Count, UiSounds.Pops, "每个按钮一声"); Assert.Greater(all.Count, 8);
            Over(all[0], 0); Assert.AreEqual(n + all.Count, UiSounds.Pops, "换页时鼠标没动，不响"); all[0].interactable = false; Over(all[0], 4); Assert.AreEqual(n + all.Count, UiSounds.Pops, "按不了的不响"); var c = Resources.Load<AudioClip>("Paws/ButtonPop"); Assert.IsNotNull(c); Assert.Less(c.length, .2f, "短短一声");
        }
        [Test] public void Settings_MusicHasItsOwnVolume()
        {
            FirstRun("阿珍"); Assert.AreEqual(.5f, GameSettings.Current.Music); Click("Btn_设置"); var slide = app.PageLayer.GetComponentsInChildren<Text>().First(x => x.text == "音乐").transform.parent.GetComponentsInChildren<Slider>().OrderBy(s => Mathf.Abs(s.transform.position.y - app.PageLayer.GetComponentsInChildren<Text>().First(x => x.text == "音乐").transform.position.y)).First(); slide.value = 0; Assert.AreEqual(0, GameSettings.Current.Music); Assert.AreEqual(.8f, GameSettings.Current.Volume, .3f); Click("Back"); Open(); Assert.AreEqual(0, GameSettings.Current.Music, "关掉以后重开还是关的");
        }
        [Test] public void OldOrBrokenLook_IsCleaned()
        {
            File.WriteAllText(app.Store.ProfilePath, "{\"Name\":\"阿珍\",\"AnimalId\":\"otter\",\"Done\":true}"); Open(); Assert.IsTrue(app.Me.Done, "旧存档没有打扮这一项，照样能用"); Assert.IsTrue(app.Me.Look.Plain);
            File.WriteAllText(app.Store.ProfilePath, "{\"Name\":\"阿珍\",\"AnimalId\":\"otter\",\"Done\":true,\"Look\":{\"Eyes\":9,\"Nose\":-3,\"Ears\":1,\"Fur\":\"red\",\"Cloth\":\"#12345Z\",\"Hat\":\"bomb\",\"Outfit\":\"vest\"}}"); Open(); var l = app.Me.Look;
            Assert.AreEqual(1.25f, l.Eyes, .001f); Assert.AreEqual(.7f, l.Nose, .001f); Assert.AreEqual("", l.Fur + l.Cloth + l.Hat); Assert.AreEqual("vest", l.Outfit);
        }

        [Test] public void LeaveTable_AsksFirst_ThenMenu()
        {
            FirstRun("阿珍"); Click("Btn_开一局"); Click("Seats6"); Click("Solo"); Assert.AreEqual(6, TableSession.Current.SeatCount); app.AttachTable(null, null); app.Escape(); Click("Leave"); Assert.IsTrue(app.DialogOpen); app.Escape(); Assert.IsFalse(app.DialogOpen); At<TableMenuPage>();
            Click("Leave"); Click("Btn_离开"); app.BootReady(); At<MenuPage>();
        }

        [Test] public void JoinError_KeepsText_AndEveryPageGoesBack()
        {
            FirstRun("阿珍"); Click("Btn_输入房间码"); Type("FULL66"); Click("Join"); Run(1.5f); At<JoinPage>(); Assert.AreEqual("FULL66", app.PageLayer.GetComponentInChildren<InputField>().text); Click("Btn_自己开一桌"); At<CreatePage>(); app.Escape(); At<MenuPage>();
            foreach (string b in new[] { "Btn_开一局", "Btn_输入房间码", "Btn_个人资料", "Btn_设置" }) { Click(b); Assert.IsNotInstanceOf<MenuPage>(app.Page); Click("Back"); At<MenuPage>(); }
        }

        void Hall() { FirstRun("阿珍"); Click("Btn_进大堂"); Run(.6f); InHall(); }
        [Test] public void Mirror_ChangesProfile_AppliesToRoom() { Hall(); app.Use(HallDo.Mirror, ""); At<ProfilePage>(); Assert.IsFalse(app.Walking); Type("老周头"); Click("Save"); InHall(); Assert.AreEqual("老周头", app.Rooms.Room.Me.Name); }
        /// <summary>Tab 打开房间码，再按一次收起来；G 也一样。正在打字、开着别的页时不抢。</summary>
        [Test] public void Hall_TabAndG_CloseWhatTheyOpen()
        {
            Assert.IsFalse(app.HallKey('T', false), "不在大堂里不归它管"); Hall(); Assert.IsTrue(app.HallKey('T', false)); At<DeskPage>(); Assert.IsFalse(app.HallKey('T', true), "正在打字"); Assert.IsFalse(app.HallKey('G', false)); At<DeskPage>(); Assert.IsTrue(app.HallKey('T', false)); InHall(); Assert.IsTrue(app.HallKey('G', false)); At<GamePage>(); Assert.IsFalse(app.HallKey('T', false)); At<GamePage>(); Assert.IsTrue(app.HallKey('G', false)); InHall();
            app.Escape(); At<HallMenuPage>(); Assert.IsFalse(app.HallKey('T', false)); At<HallMenuPage>(); app.Home(); app.Use(HallDo.Leave, ""); Assert.IsFalse(app.HallKey('T', false)); Assert.IsTrue(app.DialogOpen);
        }
        /// <summary>挑二十一点：不用选地方和椅子，一点就坐到大堂那张桌上，不换场景。</summary>
        [Test] public void Hall_Twenty_StaysInTheHall()
        {
            Hall(); app.Show(new GamePage()); Click("Game_blackjack"); Assert.IsFalse(app.Reachable().Any(b => b.name.StartsWith("Place_") || b.name.StartsWith("Seats") || b.name == "Bots")); int went = scenes.Count; Click("Go"); InHall(); Run(1.5f); Assert.AreEqual(went, scenes.Count); InHall(); var r = app.Rooms; Assert.GreaterOrEqual(r.Twenty.ChairOf(r.Room.Me.Peer), 0); Assert.AreEqual(RoomPhase.Lobby, r.Room.Phase);
            app.Show(new GamePage()); Click("Game_paws"); Assert.IsTrue(app.Reachable().Any(b => b.name == "Place_train"), "换回来还能挑地方"); app.Escape(); app.Show(new DeskPage()); Assert.IsTrue(app.PageLayer.GetComponentsInChildren<Text>().Any(t => t.text.Contains("筹码 10,000"))); app.Escape(); app.Use(HallDo.Chips, ""); Assert.IsTrue(app.DialogLayer.GetComponentsInChildren<Text>().Any(t => t.text.Contains("10,000"))); Click("Btn_知道了");
        }
        /// <summary>左上角的积分板：大堂和牌桌上都在，多的在上面，数一变马上变，亮一会儿变了多少；开着页面时让开；没进房间时没有。</summary>
        [Test] public void ScoreBoard_IsLive()
        {
            FirstRun("阿珍"); Run(.1f); Assert.IsFalse(app.Board.Showing); Click("Btn_进大堂"); Run(.6f); InHall(); Run(4); var r = app.Rooms.Room; Assert.Greater(r.Players.Count, 1); Assert.IsTrue(app.Board.Showing); Assert.AreEqual(r.Players.Count, app.Board.Rows.Count); Assert.IsTrue(app.Board.Rows.All(x => x.Chips == 10000 && x.Delta == 0));
            var other = r.Players.First(p => !p.IsLocal); r.Me.Chips -= 700; other.Chips += 700; app.Tick(.01f); Assert.AreEqual((other.Peer, 10700, 700), app.Board.Rows[0]); Assert.AreEqual((r.Me.Peer, 9300, -700), app.Board.Rows.Last()); var says = app.TopLayer.Find("ScoreBoard").GetComponentsInChildren<Text>().Select(t => t.text).ToList(); foreach (string s in new[] { "10,700", "9,300", "+700", "-700", "阿珍" }) CollectionAssert.Contains(says, s); Run(6); Assert.IsTrue(app.Board.Rows.All(x => x.Delta == 0), "过几秒收起来"); Assert.AreEqual(10700, app.Board.Rows[0].Chips);
            r.Me.Debt = 2000; Run(.1f); Assert.IsTrue(app.TopLayer.Find("ScoreBoard").GetComponentsInChildren<Text>().Any(t => t.text == "欠 2,000")); app.Show(new DeskPage()); Run(.1f); Assert.IsFalse(app.Board.Showing); app.Escape(); Run(.1f); Assert.IsTrue(app.Board.Showing); app.AttachTable(null, null); Run(.1f); Assert.IsTrue(app.Board.Showing, "牌桌上也有"); app.OpenTableMenu(); Run(.1f); Assert.IsFalse(app.Board.Showing);
        }
        /// <summary>二十一点推上桌的注还没输：积分板不动也不亮，结了账才写这一手的输赢；平手就什么都不写。</summary>
        [Test] public void ScoreBoard_BetsAreNotLosses()
        {
            Hall(); app.Show(new GamePage()); Click("Game_blackjack"); Click("Go"); Run(1.5f); var r = app.Rooms; int me = r.Room.Me.Peer; (int Peer, int Chips, int Delta) Row() => app.Board.Rows.First(x => x.Peer == me); Assert.IsTrue(app.Board.Showing); bool dealt = false; r.Play(TwentyAct.Ready);
            for (int i = 0; i < 1200 && r.Twenty.Phase != TwentyPhase.Pay; i++) { Assert.AreEqual((me, 10000, 0), Row(), "还在 " + r.Twenty.Phase); dealt |= r.Room.Me.Chips < 10000; r.Play(r.Twenty.Phase == TwentyPhase.Insurance ? TwentyAct.NoInsure : TwentyAct.Stand); Run(.05f); }
            Assert.IsTrue(dealt); Assert.AreEqual(TwentyPhase.Pay, r.Twenty.Phase); int won = r.Twenty.Of(me).Won; Assert.AreEqual((me, 10000 + won, won), Row()); Assert.AreEqual(r.Room.Me.Chips, Row().Chips);
        }
        /// <summary>按 Tab，点“送筹码”：只列送得起的，送完两边的数都变。</summary>
        [Test] public void Desk_GiveChips()
        {
            Hall(); Run(4); var r = app.Rooms.Room; var to = r.Players.First(p => !p.IsLocal); r.Me.Chips = 1200; app.Show(new DeskPage()); Assert.IsFalse(app.PageLayer.GetComponentsInChildren<PawsButton>().Any(b => b.name == "Give" + r.Me.Seat), "不能送给自己"); Click("Give" + to.Seat); Assert.IsTrue(app.DialogOpen); var picks = app.Reachable().Select(b => b.name).ToList(); CollectionAssert.Contains(picks, "Btn_1,000"); CollectionAssert.DoesNotContain(picks, "Btn_5,000"); Click("Btn_1,000"); Assert.IsFalse(app.DialogOpen); Assert.AreEqual((200, 11000), (r.Me.Chips, to.Chips)); Assert.IsTrue(app.Notes.Any(n => n.Contains("送给")));
            Click("Give" + to.Seat); Click("Btn_算了"); Assert.AreEqual(200, r.Me.Chips); r.Me.Chips = 50; app.Show(new DeskPage()); Assert.IsFalse(B("Give" + to.Seat).interactable, "不到一百就没法送");
        }
        /// <summary>大堂里走到每一处按 E：打开的是对的那一页，关掉都回到大堂。</summary>
        [Test] public void Hall_EverySpotOpens_AndComesBack()
        {
            Hall(); foreach (var g in GameCatalog.All) { app.Use(HallDo.Game, g.Id); At<GamePage>(); Assert.IsTrue(B("Game_" + g.Id).Chosen, g.Id); Assert.AreEqual(g.Ready, app.Reachable().Any(b => b.name == "Go"), "没做好的不能开"); app.Escape(); InHall(); }
            app.Use(HallDo.Game, ""); At<GamePage>(); Assert.IsTrue(B("Game_" + GameCatalog.All[0].Id).Chosen, "大桌和黑板：先停在第一个"); app.Escape(); InHall();
            foreach (var p in PlaceCatalog.All) { app.Use(HallDo.Place, p.Id); At<GamePage>(); Assert.IsTrue(B("Place_" + p.Id).Chosen); app.Escape(); InHall(); }
            app.Use(HallDo.Desk, ""); At<DeskPage>(); Click("Games"); At<GamePage>(); app.Escape(); InHall(); foreach (var d in new[] { HallDo.Shop, HallDo.Chips }) { app.Use(d, ""); Assert.IsTrue(app.DialogOpen); Assert.IsFalse(app.Walking); Click("Btn_知道了"); InHall(); }
            app.Escape(); At<HallMenuPage>(); foreach (string b in new[] { "Games", "Desk", "Guide", "Btn_设置" }) { Click(b); Assert.IsNotInstanceOf<HallMenuPage>(app.Page); app.Escape(); if (app.Page == null) app.Escape(); At<HallMenuPage>(); } Click("Stay"); InHall();
            app.Use(HallDo.Leave, ""); Click("Btn_留下"); InHall(); app.Use(HallDo.Leave, ""); Click("Btn_离开"); Assert.AreEqual(PawsScenes.Boot, scenes.Last()); Assert.IsNull(app.Rooms.Room); Assert.IsFalse(app.AtHall); app.BootReady(); At<MenuPage>();
        }
        /// <summary>有人叫大家坐下：横幅出来，写着玩什么、在哪里；喊等一下就收起来；数完换到牌桌。还在载入大堂时就开局了，大堂不用再搭。</summary>
        [Test] public void Hall_Call_Banner_Hold()
        {
            Hall(); Run(4); Assert.Greater(app.Rooms.Room.Players.Count, 1); GameObject Banner() => app.TopLayer.Find("CallBanner").gameObject; Assert.IsFalse(Banner().activeSelf); app.Show(new GamePage()); Click("Place_train"); Click("Go"); InHall(); Run(.2f); Assert.IsTrue(Banner().activeSelf); var says = Banner().GetComponentsInChildren<Text>().Select(t => t.text).ToList(); CollectionAssert.Contains(says, "5"); Assert.IsTrue(says.Any(t => t.Contains("爪下留牌") && t.Contains("夜行列车"))); CollectionAssert.Contains(says, "你叫大家坐下");
            app.Hold(); Run(.2f); Assert.IsFalse(Banner().activeSelf); Run(6); Assert.IsTrue(app.AtHall); app.EnterHall(); app.Rooms.Call(GameCatalog.Paws, "train", 6, true); Run(5.3f); Assert.AreEqual(PawsScenes.Table, scenes.Last()); Assert.IsFalse(app.HallWanted); Assert.IsFalse(app.AtHall); Assert.IsFalse(Banner().activeSelf);
        }
        /// <summary>大堂里能换语言，牌桌上不能。</summary>
        [Test] public void Hall_LanguageCanChange() { Hall(); app.Show(new SettingsPage(app.Home)); app.SetLanguage("en"); Assert.AreEqual("en", Lang.Now); Assert.IsTrue(app.AtHall); app.SetLanguage("zh"); }

        [TestCase("")] [TestCase("{ 坏掉")] [TestCase("\0\0\0\0")] [TestCase("[1,2]")]
        public void BrokenSave_RestoresDefaults_AndSaysSo(string junk)
        {
            FirstRun("阿珍"); GameSettings.Current.TextSize = 2; app.SaveSettings(); File.WriteAllText(app.Store.ProfilePath, junk); File.WriteAllText(app.Store.SettingsPath, junk); Open();
            Assert.IsNotEmpty(app.Store.Warning); Assert.IsFalse(app.Me.Done); Assert.AreEqual(1, GameSettings.Current.TextSize); Assert.IsTrue(File.Exists(app.Store.ProfilePath + ".bak")); FirstRun("阿珍"); Open(); Assert.IsEmpty(app.Store.Warning); Assert.AreEqual("阿珍", app.Me.Name);
        }
        [Test] public void OddSaveValues_AreClamped()
        {
            File.WriteAllText(app.Store.ProfilePath, "{\"Name\":\"x\",\"AnimalId\":\"dragon\",\"Done\":true}"); File.WriteAllText(app.Store.SettingsPath, "{\"Quality\":99,\"Width\":3,\"FieldOfView\":-5,\"TextSize\":-1,\"Smoke\":7}"); Open(); var s = GameSettings.Current;
            Assert.IsFalse(app.Me.Done); Assert.AreEqual(AnimalCatalog.All[0].Id, app.Me.AnimalId); Assert.AreEqual(2, s.Quality); Assert.AreEqual(1600, s.Width); Assert.AreEqual(GameSettings.FovMin, s.FieldOfView); Assert.AreEqual(0, s.TextSize); Assert.AreEqual(1f, s.Smoke);
        }
        [Test] public void Preview_LeavesNothingBehind()
        {
            Assert.IsNull(GameObject.Find("AnimalPreviewStage")); int cams = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Length, lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length; FirstRun("阿珍"); Assert.IsNotNull(app.Page.Preview);
            foreach (string b in new[] { "Btn_个人资料", "Btn_输入房间码", "Btn_开一局" }) { Click(b); Click("Back"); } app.Show(new ResultPage(null)); app.Show(new JoinPage());
            Assert.AreEqual(cams, Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Length); Assert.AreEqual(lights, Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length); Assert.IsNull(GameObject.Find("AnimalPreviewStage"));
            Assert.IsFalse(Resources.FindObjectsOfTypeAll<RenderTexture>().Any(t => t.name == "AnimalPreview"));
        }

        /// <summary>有的动物还没做好时：点不了、翻不到、随机不到；存档里那只没做好，就换成第一只做好的。</summary>
        [Test] public void UnfinishedAnimals_CantBePicked()
        {
            var was = AnimalCatalog.All.Select(a => a.ModelReady).ToArray(); RolePage.Role got = null; FirstRun("阿珍");
            try
            {
                foreach (var a in AnimalCatalog.All) a.ModelReady = a.Number == 3 || a.Number == 5; app.Show(new RolePage(new RolePage.Role { Animal = "otter", Look = new AnimalLook(), Name = "阿珍" }, "好", r => got = r)); Assert.IsFalse(app.Reachable().Any(s => s.name == "Face_otter")); Click("Ok"); Assert.AreEqual("raccoon", got.Animal);
                Click("AnimalNext"); Assert.AreEqual("badger", got.Animal); Click("AnimalNext"); Assert.AreEqual("raccoon", got.Animal); Click("AnimalRandom"); Assert.AreEqual("badger", got.Animal);
            }
            finally { for (int i = 0; i < was.Length; i++) AnimalCatalog.All[i].ModelReady = was[i]; }
        }

        [Test] public void Settings_OnlyUnconnectedOnesSayLater()
        {
            bool Says(string s) => app.PageLayer.GetComponentsInChildren<Text>().Any(t => t.text == s); app.Show(new SettingsPage(() => { }));
            // 别的组可能已经登记过，所以只查“标注和登记状态一致”
            int marked = app.PageLayer.GetComponentsInChildren<Text>().Count(t => t.text == "稍后接入"); Assert.AreEqual(new[] { "LookSpeed", "FieldOfView", "Smoke" }.Count(n => !GameSettings.IsConnected(n)), marked); Assert.AreEqual(!GameSettings.IsConnected("ReduceShake"), Says("牌桌上稍后接入"));
        }

        [Test] public void Help_OpensFromCreateAndTable()
        {
            FirstRun("阿珍"); Click("Btn_开一局"); Click("Btn_怎么操作"); At<HelpPage>(); app.Escape(); At<CreatePage>(); Click("Solo"); app.AttachTable(null, null);
            app.Escape(); Click("Btn_怎么操作"); At<HelpPage>(); app.Escape(); At<TableMenuPage>(); app.Escape(); Assert.IsNull(app.Page);
        }

        /// <summary>练习并进了“开一局”：选几个座位、在哪里打，和电脑玩马上坐下；选过的重开还在。</summary>
        [Test] public void Create_PlayWithBots_RemembersChoices()
        {
            FirstRun("阿珍"); Assert.IsFalse(app.Reachable().Any(b => b.name == "Btn_练习"), "主菜单没有单独的练习了"); Click("Btn_开一局"); foreach (var p in PlaceCatalog.Choices) Assert.IsTrue(app.Reachable().Any(b => b.name == "Place_" + p.Id), p.Id); foreach (var p in PlaceCatalog.All) Assert.IsNotNull(Resources.Load<Texture2D>("Paws/Places/" + p.Id), "少了小图 " + p.Id);
            Click("Seats5"); Click("Place_terrace"); Click("Solo"); var s = TableSession.Current; Assert.AreEqual(5, s.SeatCount); Assert.AreEqual("terrace", s.Place); Assert.IsTrue(s.FullRound && !s.Online); Assert.AreEqual(5, s.Players.Count); Assert.IsNull(app.Rooms.Room);
            Open(); Click("Btn_进店"); Click("Btn_开一局"); Assert.AreEqual(5, GameSettings.Current.Seats); Assert.AreEqual("terrace", GameSettings.Current.Place); var lit = app.Reachable().OfType<PawsButton>().Where(b => b.Chosen).Select(b => b.name).ToList(); CollectionAssert.IsSubsetOf(new[] { "Seats5", "Place_terrace" }, lit);
            Click("Place_random"); var seen = new HashSet<string>(); for (int i = 0; i < 60; i++) { app.Practice(4); seen.Add(TableSession.Current.Place); } CollectionAssert.AreEquivalent(PlaceCatalog.All.Select(p => p.Id), seen, "随机的每一处都抽得到，不会留着“随机”");
        }
        /// <summary>选游戏页的“电脑补位”：开着时一个人就能开，关着时要 4 个真人。人多了，小桌子点不了。</summary>
        [Test] public void Games_BotsSeatsAndPlace()
        {
            Hall(); app.Show(new GamePage()); Assert.AreEqual(1, app.Rooms.Room.Players.Count); Assert.IsTrue(B("Go").interactable, "一个人也能开"); Click("Bots"); Assert.IsFalse(GameSettings.Current.Bots); Assert.IsFalse(B("Go").interactable); Click("Bots"); Assert.IsTrue(B("Go").interactable);
            foreach (var p in PlaceCatalog.Choices) { Click("Place_" + p.Id); Assert.IsTrue(B("Place_" + p.Id).Chosen); Assert.AreEqual(p.Id, GameSettings.Current.Place); } Click("Seats4"); Assert.IsTrue(B("Seats4").Chosen); Run(12); int n = app.Rooms.Room.Players.Count; Assert.Greater(n, 4); Assert.IsFalse(B("Seats4").interactable, "坐不下了"); Assert.IsTrue(B("Seats" + n).Chosen);
            Click("Place_train"); Click("Go"); Run(5.3f); var s = TableSession.Current; Assert.AreEqual(n, s.Players.Count); Assert.AreEqual("train", s.Place);
        }

        [Test] public void Settings_SurviveRelaunch() { GameSettings.Current.TextSize = 2; GameSettings.Current.Smoke = .25f; GameSettings.Current.Width = 1920; GameSettings.Current.Height = 1080; app.SaveSettings(); GameSettings.Current = new GameSettings(); Open(); Assert.AreEqual(2, GameSettings.Current.TextSize); Assert.AreEqual(.25f, GameSettings.Current.Smoke); Assert.AreEqual(1920, GameSettings.Current.Width); }

        /// <summary>初始界面的玩法介绍：三页随便切，从哪来回哪去，张数和真牌堆一样。</summary>
        [Test] public void Guide_FromMenu_ThreeTabs()
        {
            FirstRun("阿珍"); Click("Btn_玩法介绍"); At<CardsPage>(); var deck = CardCatalog.BuildDeck(); foreach (CardKind k in System.Enum.GetValues(typeof(CardKind)))
            {
                int n = deck.Count(c => c.Face.Kind == k); var box = app.PageLayer.GetComponentsInChildren<RectTransform>().FirstOrDefault(x => x.name == "Kind_" + k); Assert.IsNotNull(box, "少了 " + k); var says = box.GetComponentsInChildren<Text>().Select(x => x.text).ToList(); CollectionAssert.Contains(says, n + " 张"); CollectionAssert.Contains(says, CardCatalog.KindName(k)); Assert.AreEqual(3, box.GetComponentsInChildren<RectTransform>().Count(x => x.name == "Dot"), "三条说明"); Assert.IsNotNull(box.GetComponentInChildren<RawImage>()?.texture, "有牌面图");
                var edge = new Vector3[4]; box.GetWorldCorners(edge); foreach (var x in box.GetComponentsInChildren<Text>()) { var at = x.transform.TransformPoint(new Vector3(0, x.rectTransform.rect.yMax - x.preferredHeight, 0)); Assert.Greater(at.y, edge[0].y, "写出格子了：" + x.text); }
            }
            Click("GuideKeys"); At<HelpPage>(); Click("GuideRules"); At<RulesPage>(); Click("GuideTwenty"); At<TwentyPage>(); Click("GuideCards"); At<CardsPage>(); app.Escape(); At<MenuPage>(); Assert.IsFalse(app.DialogOpen);
            Click("Btn_开一局"); Click("Btn_怎么操作"); At<HelpPage>(); Click("GuideCards"); At<CardsPage>(); Click("GuideRules"); app.Escape(); At<CreatePage>();
        }
        /// <summary>输入框的竖条会排到文字那一层的最底下，所以那一层不能有别的底板挡着。</summary>
        [Test] public void Input_CaretIsNotCovered()
        {
            FirstRun("阿珍"); foreach (string go in new[] { "Btn_个人资料", "Dress" }) { Click(go); var f = app.PageLayer.GetComponentInChildren<InputField>(); var layer = f.textComponent.transform.parent; Assert.AreNotSame(f.transform, layer, "文字要单独一层"); foreach (Transform x in layer) Assert.IsNull(x.GetComponent<Shape>(), "这一层里不能有底板 " + x.name); Assert.Greater(layer.GetSiblingIndex(), 0, "文字层在底板上面"); Assert.Greater(f.caretWidth, 2); Assert.Greater(f.caretColor.a, .9f); }
        }
    }
}
