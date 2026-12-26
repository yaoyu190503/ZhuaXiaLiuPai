using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;
using Object = UnityEngine.Object;

namespace Paws.Tests.Flow
{
    /// <summary>语言设置，和三种语言下每一页放不放得下。</summary>
    public class LangPageTests
    {
        string dir; GameObject canvas; FlowApp app;
        [SetUp] public void Up() { dir = Path.Combine(Path.GetTempPath(), "paws_test_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); Open(); }
        [TearDown] public void Down() { app.Show(null); Object.DestroyImmediate(canvas); Directory.Delete(dir, true); GameSettings.Apply(new GameSettings()); TableSession.Current = null; TableSession.Finished = null; }
        void Open(string first = "zh") { if (canvas != null) { app.Show(null); Object.DestroyImmediate(canvas); } var c = FlowRunner.MakeCanvas(null); canvas = c.gameObject; app = new FlowApp(c, new FlowStore(dir) { FirstLanguage = first }, new LocalRoomService(3)) { LoadScene = _ => { } }; app.BootReady(); }
        void Run(float sec) { for (float t = 0; t < sec; t += .05f) app.Tick(.05f); }
        bool Can(string name) => app.Reachable().Any(b => b.name == name);
        void Click(string name) { var b = app.Reachable().OfType<PawsButton>().FirstOrDefault(x => x.name == name); Assert.IsNotNull(b, "找不到能点的按钮 " + name + "，当前页 " + app.Page?.GetType().Name); b.onClick.Invoke(); }

        [Test] public void Splash_SwitchesAtOnce_AndRemembers()
        {
            Assert.AreEqual("zh", Lang.Now); Click("Lang_en"); Assert.IsInstanceOf<SplashPage>(app.Page); Assert.IsTrue(Can("Btn_Come in")); Assert.IsFalse(Can("Btn_进店")); Assert.IsTrue(app.Reachable().OfType<PawsButton>().Single(b => b.name == "Lang_en").Chosen); Open(); Assert.AreEqual("en", Lang.Now, "重开还在"); Assert.IsTrue(Can("Btn_Come in"));
            Click("Lang_de"); Assert.IsTrue(Can("Btn_Reinkommen")); Click("Lang_zh"); Assert.IsTrue(Can("Btn_进店")); Open("en"); Assert.AreEqual("zh", Lang.Now, "选过的比系统语言优先");
        }
        [Test] public void Menu_And_Settings_SwitchToo_ResetKeepsLanguage()
        {
            app.Me.Name = "Momo"; app.Me.AnimalId = "fox"; app.Me.Done = true; app.Show(new MenuPage()); Click("Lang_de"); Assert.IsInstanceOf<MenuPage>(app.Page); Assert.IsTrue(Can("Btn_Neues Spiel")); Assert.AreEqual("fox", app.Me.AnimalId);
            Click("Btn_Einstellungen"); Assert.IsInstanceOf<SettingsPage>(app.Page); Click("Lang_en"); Assert.IsInstanceOf<SettingsPage>(app.Page); GameSettings.Current.Smoke = .2f; Click("Btn_Reset all"); Click("Btn_Reset"); Assert.AreEqual(new GameSettings().Smoke, GameSettings.Current.Smoke); Assert.AreEqual("en", Lang.Now, "恢复默认不改语言"); app.Escape(); Assert.IsTrue(Can("Btn_Start a game"));
        }
        [Test] public void FirstTime_FollowsTheSystem_OldSavesStayChinese()
        {
            Open("de"); Assert.AreEqual("de", Lang.Now); File.WriteAllText(app.Store.SettingsPath, "{\"Smoke\":0.5}"); Open("de"); Assert.AreEqual("zh", Lang.Now, "加语言以前的存档都是中文玩家的"); Assert.AreEqual(.5f, GameSettings.Current.Smoke);
            File.WriteAllText(app.Store.SettingsPath, "{\"Language\":\"xx\"}"); Open("de"); Assert.IsTrue(Lang.Has(GameSettings.Current.Language)); Assert.AreEqual(GameSettings.Current.Language, Lang.Now);
        }
        /// <summary>牌桌上的字和牌面开局时就摆好了，中途不换。</summary>
        [Test] public void AtTheTable_LanguageStays()
        {
            app.AttachTable(() => new TableResult(), _ => { }); app.OpenTableMenu(); app.Show(new SettingsPage(() => { })); Assert.IsFalse(app.Reachable().Any(b => b.name.StartsWith("Lang_"))); app.SetLanguage("en"); Assert.AreEqual("zh", Lang.Now);
        }

        static readonly string[] names = (string[])typeof(LocalRoomService).GetField("Friends", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
        /// <summary>这一页上每个字：不许有中文，不许放不下，不许缩得看不清。</summary>
        void Look(string where, List<string> bad)
        {
            Canvas.ForceUpdateCanvases(); foreach (var t in canvas.GetComponentsInChildren<Text>())
            {
                string s = t.text; if (!t.isActiveAndEnabled || string.IsNullOrWhiteSpace(s) || s == "中文") continue; foreach (string n in names) s = s.Replace(n, ""); if (s.Any(c => c >= 0x3001 && c <= 0x9FFF || c >= 0xFF01 && c <= 0xFF60)) bad.Add(Lang.Now + " " + where + " 没翻：" + s);
                if (t is LatinText l && (!l.Fits || l.Drawn < 12 || l.Drawn < l.fontSize * .58f)) bad.Add(Lang.Now + " " + where + " 太小 " + l.Drawn + "/" + l.fontSize + "：" + s);
            }
        }
        [Test] public void EveryPage_Fits([Values("en", "de")] string id, [Values(1, 2)] int textSize)
        {
            var bad = new List<string>(); GameSettings.Current.TextSize = textSize; app.Me.Name = "Momo"; app.Me.AnimalId = "hedgehog"; app.Me.Done = true; app.SetLanguage(id); Look("启动", bad); void See(Page p) { app.Show(p); Look(p.GetType().Name, bad); }
            See(new NamePage()); foreach (var a in AnimalCatalog.All) { app.Me.AnimalId = a.Id; See(new MenuPage()); See(new ProfilePage()); } Click("Dress"); See(new RolePage(new RolePage.Role { Animal = "capybara", Look = new AnimalLook(), Name = "Momo" }, Lang.T("就选它"), _ => { }));
            for (int tab = 0; tab < 4; tab++) See(new MakeoverPage("frog", new AnimalLook(), "Momo", Lang.T("完成"), (_, n) => { }, () => { }, tab)); See(new CardsPage(() => { })); See(new HelpPage(() => { })); See(new RulesPage(() => { })); See(new TwentyPage(() => { })); See(new SettingsPage(() => { })); See(new VoicePage(() => { })); See(new ResultPage(new TableResult { Played = 13, Hidden = 12, Remaining = 2, Smokes = 4, EmptyActs = 11, CaughtRight = 2, CaughtWrong = 11, Seconds = 843 })); See(new ResultPage(new TableResult { Winner = "Momo", Won = true, Counted = true, Net = 12300 })); See(new ResultPage(new TableResult { Winner = "Momo", Counted = true, Net = -700 })); See(new ResultPage(new TableResult { Winner = "Kiki" }));
            See(new CreatePage()); Click("Btn_" + Lang.T("仅限邀请")); Look("仅限邀请", bad);
            foreach (string code in new[] { "", "FULL66", "BUSY44", "MATE55", "NULL99", "PAW", "PAWS2!" }) { app.JoinText = code; app.Show(new JoinPage()); Click("Join"); Look("加入中", bad); Run(1.5f); Look("加入 " + code, bad); }
            app.Rooms.Create("Momo", "fox", 6, RoomAccess.Code, _ => { }); Run(.6f); app.AttachHall(); See(new GamePage()); See(new HallMenuPage()); foreach (var g in GameCatalog.All) See(new GamePage(g.Id)); app.Show(new DeskPage()); for (int i = 0; i < 28; i++) { Run(1); Look("前台", bad); } var rich = app.Rooms.Room; Click("Give" + rich.Players.First(p => !p.IsLocal).Seat); Look("送筹码", bad); app.Escape(); foreach (var p in rich.Players) { p.Chips += 123400; p.Debt = 2000; } app.Show(new DeskPage()); Look("前台 欠账", bad); app.Home(); app.Tick(.01f); Look("积分板", bad); foreach (HallDo d in new[] { HallDo.Chips }) { app.Use(d, ""); Look("筹码柜台 欠账", bad); app.Escape(); } foreach (var p in rich.Players) p.Debt = 0; See(new GamePage()); Click("Bots"); Look("选游戏 不补位", bad); Click("Bots"); foreach (var p in PlaceCatalog.Choices) { app.Show(new GamePage(GameCatalog.Paws, p.Id)); Click("Go"); Run(.5f); Look("倒计时 " + p.Id, bad); See(new GamePage()); app.Hold(); Run(.2f); }
            See(new ProfilePage(true)); app.Home(); foreach (HallDo d in System.Enum.GetValues(typeof(HallDo))) if (d != HallDo.Game && d != HallDo.Place && d != HallDo.Mirror) { app.Use(d, ""); Look("大堂 " + d, bad); app.Escape(); app.Home(); } app.Rooms.Leave(); app.Show(new LoadingPage(PawsScenes.Hall)); Look("进大堂", bad);
            app.AttachTable(() => new TableResult(), _ => { }); app.OpenTableMenu(); Look("牌桌菜单", bad); Click("Leave"); Look("离开牌桌", bad); CollectionAssert.IsEmpty(bad.Distinct());
        }
    }
}
