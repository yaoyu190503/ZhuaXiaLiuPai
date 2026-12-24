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
        [PawsShot("flow_03_animals_20")] static Camera S03B() => Make(a => a.Show(new AnimalPage(Twenty(), "cat", "就选它", _ => { }, () => { })));
        [PawsShot("flow_03_animals_20_page2")] static Camera S03C() => Make(a => a.Show(new AnimalPage(Twenty(), "frog", "就选它", _ => { }, () => { })));
        [PawsShot("flow_04_menu")] static Camera S04() => Make(a => a.Show(new MenuPage()));
        [PawsShot("flow_04_practice")] static Camera S04B() => Make(a => { a.Show(new MenuPage()); Click("Btn_练习"); });
        [PawsShot("flow_05_create")] static Camera S05() => Make(a => a.Show(new CreatePage()));
        [PawsShot("flow_06_join")] static Camera S06() => Make(a => a.Show(new JoinPage()));
        [PawsShot("flow_07_join_error_full")] static Camera S07() => Make(a => JoinWith(a, "FULL66"));
        [PawsShot("flow_07_join_error_format")] static Camera S08() => Make(a => JoinWith(a, "PAWS2!"));
        [PawsShot("flow_08_lobby")] static Camera S09() => Make(a => Lobby(a, 5.5f));
        [PawsShot("flow_08_lobby_4seats_guest_name", Width = 1440, Height = 900)] static Camera S09B() => Make(a => { Lobby(a, 12f, 4); a.Me.Name = a.Rooms.Room.Players.First(p => !p.IsLocal).Name; a.Rooms.ChangeProfile(a.Me.Name, a.Me.AnimalId); a.Rooms.SetReady(true); }, .9f);
        [PawsShot("flow_06_join_busy")] static Camera S06B() => Make(a => { a.JoinText = "PAWS22"; a.Show(new JoinPage()); Click("Join"); Run(a, .4f); });
        [PawsShot("flow_08_lobby_guest")] static Camera S09C() => Make(a => { JoinWith(a, "PAWS22"); Run(a, 3); });
        [PawsShot("flow_08_lobby_invite_bigtext")] static Camera S09D() => Make(a => { GameSettings.Current.TextSize = 2; a.Rooms.Create("十二个字的名字也要放得下", "otter", 5, RoomAccess.InviteOnly, _ => { }); Run(a, .5f); a.Show(new LobbyPage()); Run(a, 6); });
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

        /// <summary>动物组还没合进来时，先用他们 9:30 的资料检查分页和头像。合并后 AnimalCatalog 满 20 条，就直接用正式的。</summary>
        static IReadOnlyList<AnimalRecord> Twenty()
        {
            if (AnimalCatalog.All.Count >= 20) return AnimalCatalog.All;
            return draft.Select((r, i) => { var c = r.Split('|'); return new AnimalRecord { Number = i + 1, Id = c[0], DisplayName = c[1], Trait = c[2], Head = c[3], Ears = c[4], Muzzle = c[5], Fur = c[6], FurLight = c[7], Accent = c[8], Paw = c[9], Cloth = c[10], Scarf = c[11], ModelReady = i != 12 }; }).ToList();
        }
        static readonly string[] draft =
        {
            "otter|水獭|圆耳、短胡须|wide|round|short|#7A5238|#E2C6A2|#2E1D18|#5A3A28|#2F4C7A|#D9A441",
            "fox|赤狐|尖耳、长口鼻|wedge|pointed|long|#DD6B2F|#FBE9D2|#2B2430|#2B2430|#38746A|#A73535",
            "raccoon|浣熊|黑眼圈|wedge|cat|medium|#9AA0AA|#E9E6E0|#35313D|#3E3A47|#7A3E6E|#E0B13C",
            "cat|橘猫|断眉|round|cat|button|#F2A23A|#FFF0D8|#B2521A|#F2A23A|#3D4F8F|#4FA36B",
            "badger|獾|额头白纹|wedge|small|medium|#4A4248|#F1E6D0|#1F1B22|#2E272B|#8A5A2E|#5FA3B5",
            "shiba|柴犬|卷眉|broad|cat|medium|#D9A05B|#FFF3DF|#6B3E1E|#FFF3DF|#233F5C|#E0483A",
            "beaver|河狸|大门牙|broad|small|short|#8C4A2E|#D9B48A|#3A2017|#4F3325|#C98A2B|#EFE2C0",
            "rabbit|兔子|折耳|round|folded|button|#F4EEE2|#FFFFFF|#8E7F86|#F4EEE2|#C4607A|#5B7FC4",
            "capybara|水豚|方鼻|block|small|block|#A8835A|#C9A97E|#4B3626|#6B4E38|#5C7A3E|#E88F3A",
            "hedgehog|刺猬|刺冠|round|small|medium|#E6CBA3|#F7E8CF|#5B463C|#D9B48C|#6C4A8C|#8FC7A0",
            "bear|棕熊|小圆耳|broad|small|short|#A2632F|#D9A871|#4A2B1C|#7E4A22|#2E5E3E|#E9D8B0",
            "wolf|狼|斜眉|wedge|pointed|long|#6F7A8C|#D9DDE3|#2A2F3A|#4A5261|#43333A|#C8452F",
            "goat|山羊|短角|slim|side|medium|#D3C6AE|#F8F2E4|#6B5A48|#5C4A3C|#4C6E8F|#B8862E",
            "pig|猪|圆鼻|broad|folded|snout|#F2A9A6|#FAD0C8|#A8504F|#D98482|#E5BE46|#3F7F7A",
            "ferret|雪貂|细长脸|slim|small|button|#EAD9B5|#FFF8E8|#4A3428|#4A3428|#A23B4E|#6FB0D0",
            "panda|熊猫|黑耳、黑眼圈|broad|round|short|#F5F2EC|#FFFFFF|#24212B|#2C2833|#3F8F5F|#E07A3A",
            "lynx|猞猁|耳尖一簇毛|wedge|tufted|button|#BFA383|#F3E9DA|#3A2E2A|#D8C4A6|#2B5F78|#8E4FA0",
            "sloth|树懒|垂眼|round|none|button|#8F8A6A|#E3D8B8|#4E4030|#6F6A50|#D77A4A|#3E6E8E",
            "sheep|绵羊|一头卷毛|slim|side|medium|#4A3F48|#EFE6D6|#2B232B|#3B3340|#6E9AC8|#C95A86",
            "frog|蛙|凸眼、大嘴|flat|none|wide|#6FAE4A|#DDE8A0|#2F5A2A|#5C9A3E|#B5793A|#D94F6A",
        };
    }
}
