using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Shared;

namespace Paws.Flow.Editor
{
    static class FlowShots
    {
        static FlowApp app;
        static Camera Make(Action<FlowApp> go, float scale = .8f, string name = "狐狸不吃葱", string animal = "fox")
        {
            var cam = new GameObject("UICam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = FlowStyle.NightDeep; cam.nearClipPlane = .03f;
            var c = FlowRunner.MakeCanvas(null); c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = .1f; c.scaleFactor = scale;
            GameSettings.Current = new GameSettings(); app = new FlowApp(c, new FlowStore(Path.Combine(Path.GetTempPath(), "paws_flow_shots")), new LocalRoomService(11)); app.Me.Name = name; app.Me.AnimalId = animal; go(app); return cam;
        }
        static void Run(FlowApp a, float seconds) { for (float t = 0; t < seconds; t += .1f) a.Tick(.1f); }
        static void Lobby(FlowApp a, float wait, int seats = 6) { a.Rooms.Create(a.Me.Name, a.Me.AnimalId, seats, RoomAccess.Code, _ => { }); Run(a, .5f); a.Show(new LobbyPage()); Run(a, wait); }
        static void JoinWith(FlowApp a, string code) { a.JoinText = code; a.Show(new JoinPage()); Click("Join"); Run(a, 1.2f); }
        static void Click(string n) => app.Reachable().OfType<PawsButton>().First(b => b.name == n).onClick.Invoke();

        /// <summary>按钮的每种状态排成一张表：平时、悬停、按下、键盘选中、禁用、已选。</summary>
        [PawsShot("flow_00_button_states")] static Camera S00() => Make(a =>
        {
            new Backdrop(a.BackLayer, FlowStyle.Night, 800, 90, 0, 1, 760); string[] names = { "平时", "悬停", "按下", "键盘选中", "禁用", "已选" }; var set = typeof(PawsButton).GetMethod("DoStateTransition", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic); int[] state = { 0, 1, 2, 3, 0, 0 };
            PawsButton.SetKeyboardMode(true); for (int c = 0; c < 6; c++) for (int r = 0; r < 4; r++)
            {
                var b = Ui.Button(a.PageLayer, names[c], 70 + c * 250, 200 + r * 130, 210, 84, (Look)r, null, 28); if (c == 4) b.interactable = false; if (c == 5) b.Chosen = true; set.Invoke(b, new object[] { Enum.ToObject(set.GetParameters()[0].ParameterType, state[c]), true });
            }
        });
        [PawsShot("flow_01_splash")] static Camera S01() => Make(a => a.Show(new SplashPage()));
        [PawsShot("flow_02_name")] static Camera S02() => Make(a => a.Show(new NamePage()));
        [PawsShot("flow_02_name_error")] static Camera S02E() => Make(a => { a.Show(new NamePage()); Click("Next"); }, .8f, "这个名字实在是太长太长太长了🦊");
        [PawsShot("flow_03_animals")] static Camera S03() => Make(a => a.Show(new AnimalPage(AnimalCatalog.All, "fox", "就选它", _ => { }, () => { })));
        [PawsShot("flow_03_animals_20")] static Camera S03B() => Make(a => a.Show(new AnimalPage(Twenty(), "a3", "就选它", _ => { }, () => { })));
        [PawsShot("flow_04_menu")] static Camera S04() => Make(a => a.Show(new MenuPage()));
        [PawsShot("flow_04_practice")] static Camera S04B() => Make(a => { a.Show(new MenuPage()); Click("Btn_练习"); });
        [PawsShot("flow_05_create")] static Camera S05() => Make(a => a.Show(new CreatePage()));
        [PawsShot("flow_06_join")] static Camera S06() => Make(a => a.Show(new JoinPage()));
        [PawsShot("flow_07_join_error_full")] static Camera S07() => Make(a => JoinWith(a, "FULL66"));
        [PawsShot("flow_07_join_error_format")] static Camera S08() => Make(a => JoinWith(a, "PAWS2!"));
        [PawsShot("flow_08_lobby")] static Camera S09() => Make(a => Lobby(a, 5.5f));
        [PawsShot("flow_08_lobby_4seats_guest_name", Width = 1440, Height = 900)] static Camera S09B() => Make(a => { Lobby(a, 12f, 4); a.Me.Name = a.Rooms.Room.Players.First(p => !p.IsLocal).Name; a.Rooms.ChangeProfile(a.Me.Name, a.Me.AnimalId); a.Rooms.SetReady(true); }, .9f);
        [PawsShot("flow_09_countdown")] static Camera S10() => Make(a => { Lobby(a, 24f); a.Rooms.SetReady(true); a.Rooms.StartCountdown(); Run(a, .6f); });
        [PawsShot("flow_10_table_menu")] static Camera S11() => OverTable(a => a.OpenTableMenu());
        [PawsShot("flow_10_table_hint")] static Camera S11C() => OverTable(a => { });
        [PawsShot("flow_10_table_leave")] static Camera S11B() => OverTable(a => { a.OpenTableMenu(); Click("Leave"); });
        [PawsShot("flow_11_result")] static Camera S12() => Make(a => { Lobby(a, 1f); a.Show(new ResultPage(new TableResult { Played = 3, Hidden = 2, Remaining = 2, Smokes = 4, EmptyActs = 11, Seconds = 143 })); });
        [PawsShot("flow_12_settings")] static Camera S13() => Make(a => a.Show(new SettingsPage(() => { })));
        [PawsShot("flow_12_settings_bigtext")] static Camera S13B() => Make(a => { GameSettings.Current.TextSize = 2; a.Show(new SettingsPage(() => { })); });
        [PawsShot("flow_13_profile")] static Camera S14() => Make(a => a.Show(new ProfilePage()));
        [PawsShot("flow_14_broken_save")] static Camera S15() => Make(a =>
        {
            string dir = Path.Combine(Path.GetTempPath(), "paws_flow_shots"); Directory.CreateDirectory(dir); File.WriteAllText(a.Store.ProfilePath, "{ 坏掉了"); a.BootReady(); Directory.Delete(dir, true);
        });

        static Camera OverTable(Action<FlowApp> go)
        {
            var t = PawsFactories.Table(null, 4); foreach (int i in new[] { 1, 2, 3 }) PawsFactories.Characters.Create(i % 2 == 0 ? "otter" : "fox", t.SeatRoot(i), i);
            var cam = Make(a => { a.AttachTable(() => new TableResult(), _ => { }); go(a); }); cam.transform.position = SeatMetrics.Seat(0, 4).position + SeatMetrics.Eye; cam.transform.rotation = Quaternion.Euler(14, 0, 0); cam.fieldOfView = 62; return cam;
        }

        /// <summary>动物组还没补满时，用来检查分页版面的假名单。</summary>
        static List<AnimalRecord> Twenty()
        {
            string[] n = { "水獭", "赤狐", "浣熊", "橘猫", "獾", "柴犬", "河狸", "兔子", "水豚", "刺猬", "棕熊", "狼", "山羊", "猪", "雪貂", "熊猫", "猞猁", "树懒", "绵羊", "蛙" }, e = { "round", "pointed", "pointed", "fold", "long up", "horn", "eye" }, m = { "short", "long", "square" }, h = { "round", "wedge", "square" }, c = { "#7A5238", "#DD6B2F", "#8A8794", "#EE9440", "#4B4650", "#D9A05B", "#5B3A28", "#E9DECF" };
            return n.Select((x, i) => new AnimalRecord { Number = i + 1, Id = "a" + i, DisplayName = x, Trait = "特征、特征", Ears = e[i % 7], Muzzle = m[i % 3], Head = h[i % 3], Fur = c[i % 8], FurLight = "#F4E3C8", ModelReady = i < 6 }).ToList();
        }
    }
}
