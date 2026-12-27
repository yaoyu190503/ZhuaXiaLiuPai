using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Shared;

namespace Paws.Flow.Editor
{
    /// <summary>流程组的截图。flow_ 是 1280×720，flow_w_ 是同一页的 16:10，用来查截断和重叠。</summary>
    static class FlowShots
    {
        static FlowApp app;
        // ---- 联机的几页：真的开房，只在这台电脑里连自己，网络是编的 ----
        static readonly System.Collections.Generic.List<NetRoomService> nets = new System.Collections.Generic.List<NetRoomService>();
        static NetRoomService Net() { NetRoomService.OnlyThisPc = true; var s = new NetRoomService(); nets.Add(s); return s; }
        static Camera Online(Action<FlowApp> go, float scale = .8f, string name = "狐狸不吃葱", string animal = "fox") { foreach (var s in nets) s.Leave(); nets.Clear(); return Make(go, scale, name, animal, Net()); }
        static void Spin(Func<bool> done, double most = 3) { double end = NetPipe.Clock + most; while (!done() && NetPipe.Clock < end) { foreach (var s in nets.ToArray()) if (s != app.Rooms) s.Tick(.005f); app.Tick(.005f); System.Threading.Thread.Sleep(2); } }
        static void Doors(FlowApp a, bool near, bool far) { var d = a.Rooms.Room.Doors; d.Clear(); if (near) d.Add(new RoomDoor { Address = "192.168.1.23", Code = RoomDoor.Encode(System.Net.IPAddress.Parse("192.168.1.23"), RoomDoor.BasePort) }); if (far) d.Add(new RoomDoor { Far = true, Address = "26.84.112.7", Code = RoomDoor.Encode(System.Net.IPAddress.Parse("26.84.112.7"), RoomDoor.BasePort) }); }
        static void HostRoom(FlowApp a, int friends, bool near = true, bool far = true, int seats = 5)
        {
            a.Rooms.Create(a.Me.Name, a.Me.AnimalId, seats, RoomAccess.Code, _ => { }); string code = a.Rooms.Room.Doors[0].Code; Doors(a, near, far); a.Show(new DeskPage()); string[] who = { "阿珍", "老周", "小满" }, animal = { "cat", "otter", "panda" };
            for (int i = 0; i < friends; i++) { var g = Net(); g.Join(code, who[i], animal[i], _ => { }); int n = i + 2; Spin(() => a.Rooms.Room.Players.Count == n && g.Room != null); }
        }
        static void GuestRoom(FlowApp a) { var h = Net(); h.Create("老周", "otter", 4, RoomAccess.Code, _ => { }); bool ok = false; a.Rooms.Join(h.Room.Code, a.Me.Name, a.Me.AnimalId, r => ok = true); Spin(() => ok); a.Show(new DeskPage()); }
        static void Unreachable(FlowApp a) { a.JoinText = RoomDoor.Encode(System.Net.IPAddress.Loopback, RoomDoor.BasePort + 7); a.Show(new JoinPage()); Click("Join"); Spin(() => !a.Rooms.Busy, 6); }
        [PawsShot("net_01_create")] static Camera N01() => Online(a => a.Show(new CreatePage()));
        [PawsShot("net_02_join")] static Camera N02() => Online(a => a.Show(new JoinPage()));
        [PawsShot("net_03_unreachable")] static Camera N03() => Online(Unreachable);
        [PawsShot("net_04_desk_host")] static Camera N04() => Online(a => HostRoom(a, 2));
        [PawsShot("net_04_desk_host_alone")] static Camera N05() => Online(a => HostRoom(a, 0, true, false, 6));
        [PawsShot("net_07_games")] static Camera N10() => Online(a => { HostRoom(a, 2, true, true, 6); a.Show(new GamePage()); });
        [PawsShot("net_07_games_no_bots")] static Camera N11() => Online(a => { HostRoom(a, 2, true, true, 6); GameSettings.Current.Bots = false; a.Show(new GamePage(GameCatalog.Paws, "terrace")); });
        [PawsShot("net_07_call")] static Camera N12() => Online(a => { HostRoom(a, 2, true, true, 6); nets[1].Call(GameCatalog.Paws, "train", 5, true); Spin(() => a.Counting); a.Tick(.6f); });
        [PawsShot("net_04_desk_host_bigtext")] static Camera N06() => Online(a => { GameSettings.Current.TextSize = 2; HostRoom(a, 1, false, false, 4); });
        [PawsShot("net_05_desk_guest")] static Camera N07() => Online(GuestRoom);
        [PawsShot("net_06_lost")] static Camera N08() => Online(a => { a.Show(new MenuPage()); a.Ask(Lang.T("房主走了，这桌散了"), Lang.T("已经回到主菜单。可以再输入一次房间码，或者自己开一桌。"), (Lang.T("知道了"), Look.Lamp, null)); });

        static Camera Make(Action<FlowApp> go, float scale = .8f, string name = "狐狸不吃葱", string animal = "fox", IRoomService rooms = null)
        {
            var cam = new GameObject("UICam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = FlowStyle.NightDeep; cam.nearClipPlane = .03f;
            var c = FlowRunner.MakeCanvas(null); c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = .1f; c.scaleFactor = scale;
            GameSettings.Current = new GameSettings { Language = Lang.Now }; app = new FlowApp(c, new FlowStore(Path.Combine(Path.GetTempPath(), "paws_flow_shots")) { FirstLanguage = Lang.Now }, rooms ?? new LocalRoomService(11)); app.Me.Name = name; app.Me.AnimalId = animal; go(app); return cam;
        }
        static void Run(FlowApp a, float seconds) { for (float t = 0; t < seconds; t += .1f) a.Tick(.1f); }
        static void Lobby(FlowApp a, float wait, int seats = 6) { a.Rooms.Create(a.Me.Name, a.Me.AnimalId, seats, RoomAccess.Code, _ => { }, a.Me.Look); Run(a, .5f); a.Show(new DeskPage()); Run(a, wait); }
        static void JoinWith(FlowApp a, string code) { a.JoinText = code; a.Show(new JoinPage()); Click("Join"); Run(a, 1.2f); if (a.Rooms.Room != null) a.Show(new DeskPage()); }
        static void Click(string n) => app.Reachable().OfType<PawsButton>().First(b => b.name == n).onClick.Invoke();

        static void Roles(FlowApp a) => a.Show(new RolePage(new RolePage.Role { Animal = a.Me.AnimalId, Look = a.Me.Look, Name = a.Me.Name }, Lang.T("选好了"), _ => { }));
        /// <summary>假装有几只还没做好，看灰掉的头像。看完改回去。</summary>
        static void SomeLocked(FlowApp a)
        {
            var was = AnimalCatalog.All.Select(x => x.ModelReady).ToArray(); foreach (var x in AnimalCatalog.All) x.ModelReady = x.Number % 4 != 1; Roles(a); for (int i = 0; i < was.Length; i++) AnimalCatalog.All[i].ModelReady = was[i];
        }
        static void Countdown(FlowApp a) { Lobby(a, 24f); a.Rooms.Call(GameCatalog.Paws, "hotel", 6, true); Run(a, 1.6f); }
        static void Result(FlowApp a) { Lobby(a, 1f); a.Show(new ResultPage(new TableResult { Played = 3, Hidden = 2, Remaining = 2, Smokes = 4, EmptyActs = 11, Seconds = 143 })); }
        /// <summary>翻牌翻到几成。</summary>
        static void Turning(FlowApp a, string arrow, float at) { a.Show(new MenuPage()); CardTurn.Always = true; Click(arrow); CardTurn.Always = false; ((MenuPage)a.Page).Cards.Pose(at); }
        [PawsShot("turn_right_1")] static Camera T1() => Make(a => Turning(a, "AnimalNext", .22f));
        [PawsShot("turn_right_2")] static Camera T2() => Make(a => Turning(a, "AnimalNext", .42f));
        [PawsShot("turn_right_3")] static Camera T3() => Make(a => Turning(a, "AnimalNext", .60f));
        [PawsShot("turn_right_4")] static Camera T4() => Make(a => Turning(a, "AnimalNext", .80f));
        [PawsShot("turn_left_2")] static Camera T5() => Make(a => Turning(a, "AnimalPrev", .36f));
        static void SameName(FlowApp a) { Lobby(a, 12f, 4); a.Me.Name = a.Rooms.Room.Players.First(p => !p.IsLocal).Name; a.Rooms.ChangeProfile(a.Me.Name, a.Me.AnimalId); }
        static void BigLobby(FlowApp a) { GameSettings.Current.TextSize = 2; a.Rooms.Create("十二个字的名字也要放得下", "otter", 5, RoomAccess.InviteOnly, _ => { }); Run(a, .5f); a.Show(new DeskPage()); Run(a, 6); }

        /// <summary>按钮的每种状态排成一张表：平时、悬停、按下、键盘选中、禁用、已选。</summary>
        [PawsShot("flow_00_button_states")] static Camera S00() => Make(a =>
        {
            new Backdrop(a.BackLayer, FlowStyle.Night, 800, 90, 0, 1, 760); string[] names = { "平时", "悬停", "按下", "键盘选中", "禁用", "已选" }; var set = typeof(PawsButton).GetMethod("DoStateTransition", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic); int[] state = { 0, 1, 2, 3, 0, 0 };
            PawsButton.SetKeyboardMode(true); for (int c = 0; c < 6; c++) for (int r = 0; r < 4; r++)
            {
                var b = Ui.Button(a.PageLayer, names[c], 70 + c * 250, 200 + r * 130, 210, 84, (Look)r, null, 28); if (c == 4) b.interactable = false; if (c == 5) b.Chosen = true; set.Invoke(b, new object[] { Enum.ToObject(set.GetParameters()[0].ParameterType, state[c]), true });
            }
        });
        /// <summary>二十张 2D 头像，都按上色后的样子画。</summary>
        [PawsShot("flow_00_portraits", Width = 1600, Height = 1000)] static Camera S00B() => Make(a =>
        {
            Ui.Fill(a.BackLayer, "Bg").gameObject.AddComponent<UnityEngine.UI.Image>().color = FlowStyle.Night;
            for (int i = 0; i < AnimalCatalog.All.Count; i++) { float x = 30 + i % 5 * 314, y = 20 + i / 5 * 245; AnimalPortrait.Draw(a.PageLayer, AnimalCatalog.All[i], x + 50, y + 8, 200); Ui.Label(a.PageLayer, AnimalCatalog.All[i].DisplayName + " " + AnimalCatalog.All[i].Marks, x - 20, y, 100, 60, 18, FlowStyle.Cream); }
        }, 1);

        [PawsShot("flow_01_splash")] static Camera S01() => Make(a => a.Show(new SplashPage()));
        [PawsShot("flow_02_name")] static Camera S02() => Make(a => a.Show(new NamePage()));
        [PawsShot("flow_02_name_error")] static Camera S02E() => Make(a => { a.Show(new NamePage()); Click("Next"); }, .8f, "这个名字实在是太长太长太长了🦊");
        [PawsShot("flow_03_role")] static Camera S03() => Make(Roles);
        [PawsShot("flow_03_role_turning")] static Camera S03B() => Make(a => { Roles(a); CardTurn.Always = true; Click("Face_sheep"); CardTurn.Always = false; ((RolePage)a.Page).Cards.Pose(.36f); });
        [PawsShot("flow_03_role_some_locked")] static Camera S03C() => Make(SomeLocked);
        [PawsShot("flow_03_role_bigtext")] static Camera S03D() => Make(a => { GameSettings.Current.TextSize = 2; a.Me.Look = smart; Roles(a); }, .8f, "十二个字的名字也要放得下", "hedgehog");
        [PawsShot("flow_04_menu")] static Camera S04() => Make(a => a.Show(new MenuPage()));
        [PawsShot("flow_04_menu_otter")] static Camera S04C() => Make(a => a.Show(new MenuPage()), .8f, "老周", "otter");
        [PawsShot("flow_05_create")] static Camera S05() => Make(a => a.Show(new CreatePage()));
        [PawsShot("flow_06_join")] static Camera S06() => Make(a => a.Show(new JoinPage()));
        [PawsShot("flow_06_join_busy")] static Camera S06B() => Make(a => { a.JoinText = "PAWS22"; a.Show(new JoinPage()); Click("Join"); Run(a, .4f); });
        [PawsShot("flow_07_join_error_full")] static Camera S07() => Make(a => JoinWith(a, "FULL66"));
        [PawsShot("flow_07_join_error_format")] static Camera S08() => Make(a => JoinWith(a, "PAWS2!"));
        [PawsShot("flow_08_desk")] static Camera S09() => Make(a => Lobby(a, 5.5f));
        [PawsShot("flow_08_desk_guest")] static Camera S09C() => Make(a => { JoinWith(a, "PAWS22"); Run(a, 3); });
        [PawsShot("flow_08_desk_invite_bigtext")] static Camera S09D() => Make(BigLobby);
        [PawsShot("flow_09_countdown")] static Camera S10() => Make(Countdown);
        [PawsShot("flow_17_games")] static Camera S30() => Make(a => { Lobby(a, 0); a.Show(new GamePage()); });
        [PawsShot("flow_17_games_bigtext")] static Camera S32() => Make(a => { GameSettings.Current.TextSize = 2; GameSettings.Current.Bots = false; Lobby(a, 5); a.Show(new GamePage()); });
        [PawsShot("flow_17_hall_menu")] static Camera S33() => Make(a => { Lobby(a, 0); a.Show(new HallMenuPage()); });
        [PawsShot("flow_17_hall_menu_bigtext")] static Camera S34() => Make(a => { GameSettings.Current.TextSize = 2; Lobby(a, 0); a.Show(new HallMenuPage()); });
        [PawsShot("flow_17_soon")] static Camera S35() => Make(a => { Lobby(a, 0); a.Use(HallDo.Shop, ""); });
        [PawsShot("flow_18_sums")] static Camera S36() => Make(a => { Lobby(a, 0); a.Show(new SumPage()); });
        [PawsShot("flow_18_sums_right")] static Camera S37() => Make(a => { Lobby(a, 0); var p = new SumPage(); a.Show(p); for (int i = 0; i < 12; i++) { p.Answer(p.Now.Answer); Run(a, .6f); } p.Answer(p.Now.Answer); });
        [PawsShot("flow_18_sums_wrong")] static Camera S38() => Make(a => { GameSettings.Current.TextSize = 2; Lobby(a, 0); var p = new SumPage(); a.Show(p); p.Answer((p.Now.Answer + 1) % 11); });
        [PawsShot("flow_10_table_menu")] static Camera S11() => OverTable(a => a.OpenTableMenu());
        [PawsShot("flow_10_table_hint")] static Camera S11C() => OverTable(a => { });
        [PawsShot("flow_10_table_leave")] static Camera S11B() => OverTable(a => { a.OpenTableMenu(); Click("Leave"); });
        [PawsShot("flow_11_result")] static Camera S12() => Make(Result);
        [PawsShot("flow_12_settings")] static Camera S13() => Make(a => a.Show(new SettingsPage(() => { })));
        [PawsShot("flow_12_voice")] static Camera S13V() => Make(a => a.Show(new VoicePage(() => { })));
        [PawsShot("flow_12_voice_bigtext")] static Camera S13W() => Make(a => { GameSettings.Current.TextSize = 2; a.Show(new VoicePage(() => { })); });
        [PawsShot("flow_12_settings_bigtext")] static Camera S13B() => Make(a => { GameSettings.Current.TextSize = 2; a.Show(new SettingsPage(() => { })); });
        [PawsShot("flow_13_profile")] static Camera S14() => Make(a => a.Show(new ProfilePage()));
        static readonly AnimalLook smart = new AnimalLook { Hat = "fedora", Glasses = "round", Earring = "hoop", Neck = "bowtie", Outfit = "vest", Trim = "#2F4C7A" };
        static void Makeover(FlowApp a, int tab, AnimalLook l = null, string animal = "fox") => a.Show(new MakeoverPage(animal, l ?? smart, a.Me.Name, Lang.T("完成"), (_, n) => { }, () => { }, tab));
        [PawsShot("flow_16_makeover_wear")] static Camera S20() => Make(a => Makeover(a, 0));
        [PawsShot("flow_16_makeover_face")] static Camera S21() => Make(a => Makeover(a, 1, new AnimalLook { Eyes = 1.25f, Nose = 1.4f, Ears = 1.3f, Hat = "crown" }, "cat"));
        [PawsShot("flow_16_makeover_cloth")] static Camera S22() => Make(a => Makeover(a, 2, new AnimalLook { Outfit = "tux", Hat = "tophat", Trim = "#A23B4E" }, "cat"));
        [PawsShot("flow_16_makeover_fur")] static Camera S23() => Make(a => Makeover(a, 3, new AnimalLook { Fur = "#7FB2D9", Hat = "straw", Glasses = "shades" }, "frog"));
        [PawsShot("flow_16_makeover_bigtext", Width = 1440, Height = 900)] static Camera S24() => Make(a => { GameSettings.Current.TextSize = 2; Makeover(a, 0, null, "capybara"); }, .9f);
        [PawsShot("flow_16_desk_dressed")] static Camera S25() => Make(a => { a.Me.Look = smart; Lobby(a, 5.5f); });
        [PawsShot("flow_16_menu_dressed")] static Camera S26() => Make(a => { a.Me.Look = smart; a.Show(new MenuPage()); });
        /// <summary>2D 头像戴上每一样东西。</summary>
        [PawsShot("flow_16_portraits_dressed", Width = 1600, Height = 1000)] static Camera S27() => Make(a =>
        {
            Ui.Fill(a.BackLayer, "Bg").gameObject.AddComponent<UnityEngine.UI.Image>().color = FlowStyle.Night; string P(System.Collections.Generic.IReadOnlyList<LookItem> l, int i) => l[i % l.Count].Id;
            for (int i = 0; i < 20; i++) AnimalPortrait.Draw(a.PageLayer, AnimalCatalog.All[i], 80 + i % 5 * 314, 40 + i / 5 * 245, 190, false, new AnimalLook { Hat = P(LookCatalog.Hats, i + 1), Glasses = P(LookCatalog.Glasses, i + 1), Earring = P(LookCatalog.Earrings, i), Neck = P(LookCatalog.Necks, i) });
        }, 1);
        /// <summary>2D 头像穿上每一件衣服，脖子跟着衣服配。</summary>
        [PawsShot("flow_16_portraits_clothes", Width = 1600, Height = 1000)] static Camera S28() => Make(a =>
        {
            Ui.Fill(a.BackLayer, "Bg").gameObject.AddComponent<UnityEngine.UI.Image>().color = FlowStyle.Night; for (int i = 0; i < 15; i++) AnimalPortrait.Draw(a.PageLayer, AnimalCatalog.All[i], 60 + i % 5 * 314, 50 + i / 5 * 310, 240, false, new AnimalLook { Outfit = LookCatalog.Outfits[(i + 9) % 15].Id, Hat = i == 1 ? "tophat" : "" });
        }, 1);
        [PawsShot("flow_14_broken_save")] static Camera S15() => Make(a =>
        {
            string dir = Path.Combine(Path.GetTempPath(), "paws_flow_shots"); Directory.CreateDirectory(dir); File.WriteAllText(a.Store.ProfilePath, "{ 坏掉了"); a.BootReady(); Directory.Delete(dir, true);
        });
        [PawsShot("flow_15_cards")] static Camera Cards() => Make(a => a.Show(new CardsPage(() => { })));
        [PawsShot("flow_15_cards_bigtext")] static Camera CardsB() => Make(a => { GameSettings.Current.TextSize = 2; a.Show(new CardsPage(() => { })); });
        [PawsShot("flow_15_rules")] static Camera Rules() => Make(a => a.Show(new RulesPage(() => { })));
        [PawsShot("flow_15_help")] static Camera S16() => Make(a => a.Show(new HelpPage(() => { })));
        [PawsShot("flow_15_help_bigtext")] static Camera S16B() => Make(a => { GameSettings.Current.TextSize = 2; a.Show(new HelpPage(() => { })); });

        [PawsShot("flow_w_01_splash", Width = 1440, Height = 900)] static Camera W01() => Make(a => a.Show(new SplashPage()), .9f);
        [PawsShot("flow_w_02_name", Width = 1440, Height = 900)] static Camera W02() => Make(a => a.Show(new NamePage()), .9f);
        [PawsShot("flow_w_03_role", Width = 1440, Height = 900)] static Camera W03() => Make(Roles, .9f);
        [PawsShot("flow_w_04_menu", Width = 1440, Height = 900)] static Camera W04() => Make(a => a.Show(new MenuPage()), .9f);
        [PawsShot("flow_w_05_create", Width = 1440, Height = 900)] static Camera W05() => Make(a => a.Show(new CreatePage()), .9f);
        [PawsShot("flow_w_07_join_error", Width = 1440, Height = 900)] static Camera W07() => Make(a => JoinWith(a, "FULL66"), .9f);
        [PawsShot("flow_w_08_desk_same_name", Width = 1440, Height = 900)] static Camera W08() => Make(SameName, .9f);
        [PawsShot("flow_w_09_countdown", Width = 1440, Height = 900)] static Camera W09() => Make(Countdown, .9f);
        [PawsShot("flow_w_10_table_menu", Width = 1440, Height = 900)] static Camera W10() => OverTable(a => a.OpenTableMenu(), .9f);
        [PawsShot("flow_w_11_result", Width = 1440, Height = 900)] static Camera W11() => Make(Result, .9f);
        [PawsShot("flow_w_12_settings", Width = 1440, Height = 900)] static Camera W12() => Make(a => a.Show(new SettingsPage(() => { })), .9f);
        [PawsShot("flow_w_13_profile", Width = 1440, Height = 900)] static Camera W13() => Make(a => a.Show(new ProfilePage()), .9f);
        [PawsShot("flow_w_15_help", Width = 1440, Height = 900)] static Camera W15() => Make(a => a.Show(new HelpPage(() => { })), .9f);

        static Camera OverTable(Action<FlowApp> go, float scale = .8f)
        {
            var t = PawsFactories.Table(null, 4); foreach (int i in new[] { 1, 2, 3 }) PawsFactories.Characters.Create(i % 2 == 0 ? "otter" : "fox", t.SeatRoot(i), i);
            var cam = Make(a => { a.AttachTable(() => new TableResult(), _ => { }); go(a); }, scale); cam.transform.position = SeatMetrics.Seat(0, 4).position + SeatMetrics.Eye; cam.transform.rotation = Quaternion.Euler(14, 0, 0); cam.fieldOfView = 62; return cam;
        }
    }
}
