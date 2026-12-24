using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Shared;

namespace Paws.Flow
{
    /// <summary>换场景时盖住画面。</summary>
    public sealed class LoadingPage : Page
    {
        public override void Build() { Scene(FlowStyle.NightDeep, 800, 230, 0, 1.2f, 720); Ui.Title(Root, Lang.T("收拾桌子…"), 400, 420, 800, 110, 72, FlowStyle.Cream, TextAnchor.MiddleCenter, 7); }
    }

    /// <summary>牌桌上的暂停菜单。不再接收你的操作，抓人的时间停住；陪练照样做动作。</summary>
    public sealed class TableMenuPage : Page
    {
        public override void Build()
        {
            var game = TableSession.Current; bool online = game != null && game.Online, guest = online && game.Follows;
            var veil = Ui.Fill(App.BackLayer, "Veil").gameObject.AddComponent<Image>(); veil.color = new Color(.05f, .04f, .08f, .66f);
            var c = Ui.Card(Root, 540, 88, 520, 712, FlowStyle.NightDeep, "Menu"); Ui.Title(c, Lang.T("歇一会儿"), 36, 20, 340, 76, 48, FlowStyle.Cream); Ui.Seal(c, Lang.T("暂歇"), 420, 20, 42); Ui.Label(c, online ? Lang.T("先不收你的操作，牌局照常往下走。") : Lang.T("先不收你的操作，抓人也先停着。"), 38, 98, 420, 36, 21, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false);
            First = Ui.Button(c, Lang.T("继续"), 38, 148, 420, 88, Look.Lamp, App.CloseTableMenu, 34); Ui.Button(c, Lang.T("怎么操作"), 38, 254, 420, 74, Look.Cream, () => App.Show(new HelpPage(() => App.Show(new TableMenuPage()))), 28); Ui.Button(c, Lang.T("设置"), 38, 344, 420, 74, Look.Cream, () => App.Show(new SettingsPage(() => App.Show(new TableMenuPage()))), 28);
            if (guest) { Ui.Button(c, Lang.T("离开牌桌"), 38, 434, 420, 74, Look.Brick, Ask, 28, "Leave"); Ui.Para(c, Lang.T("你走了，这个座位由电脑接着打。\n这一局什么时候收，由房主决定。"), 38, 526, 420, 80, 21, FlowStyle.CreamDim, TextAnchor.MiddleCenter); Ui.Label(c, Lang.T("按 Esc 也能继续"), 38, 618, 420, 36, 20, FlowStyle.CreamDim, TextAnchor.MiddleCenter, false); return; }
            Ui.Button(c, Lang.T("结束这一局"), 38, 434, 420, 74, Look.Night, App.EndTable, 28, "End"); Ui.Button(c, Lang.T("离开牌桌"), 38, 524, 420, 74, Look.Brick, Ask, 28, "Leave"); Ui.Label(c, Lang.T("按 Esc 也能继续"), 38, 618, 420, 36, 20, FlowStyle.CreamDim, TextAnchor.MiddleCenter, false);
        }
        void Ask() => App.Ask(Lang.T("真的要离开？"), App.Rooms.IsOnline && App.Rooms.Room != null ? App.Rooms.Room.IAmHost ? Lang.T("你是房主，你走了这桌就散了，大家都会回到主菜单。") : Lang.T("会退出这个房间，你的座位由电脑接着打。") : App.Rooms.Room != null ? Lang.T("会退出这个房间，回到主菜单。这一局的练习数据不会留下。") : Lang.T("会回到主菜单，这一局的练习数据不会留下。"), (Lang.T("离开"), Look.Brick, App.LeaveTable), (Lang.T("留下"), Look.Night, null));
        public override void GoBack() => App.CloseTableMenu();
    }

    /// <summary>怎么操作。牌桌菜单和练习弹窗都能打开。左手只管拿牌，按键全归右手。</summary>
    public sealed class HelpPage : Page
    {
        readonly Action back; public HelpPage(Action onBack) { back = onBack; }
        public override void Build()
        {
            Scene(FlowStyle.Green, 800, 104, 10, .95f, 806); Header(Lang.T("怎么操作"), Lang.T("手法")); Ui.Button(Root, Lang.T("出牌规则"), 1230, 40, 230, 60, Look.Lamp, () => App.Show(new RulesPage(back)), 26, "Rules");
            var c = Ui.Card(Root, 60, 142, 730, 380, FlowStyle.NightDeep, "Keys"); Ui.Label(c, Lang.T("右手做动作"), 30, 12, 220, 50, 31, FlowStyle.LampLight); Ui.Label(c, Lang.T("左手一直拿着牌，不用管"), 256, 20, 330, 36, 21, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false); Ui.Paw(c, 634, 8, 60, FlowStyle.Lamp, 3);
            Cap(c, 0, 0, "W", Lang.T("抽烟"), Lang.T("空手，做样子")); Cap(c, 1, 0, "A", Lang.T("摸下巴"), Lang.T("空手，做样子")); Cap(c, 0, 1, "S", Lang.T("抽烟藏牌"), Lang.T("夹着一张牌")); Cap(c, 1, 1, "D", Lang.T("摸下巴藏牌"), Lang.T("夹着一张牌"));
            var s = Ui.Card(Root, 810, 142, 730, 380, FlowStyle.BrickDeep, "Hide"); Ui.Label(s, Lang.T("怎么藏牌"), 30, 12, 400, 50, 31, FlowStyle.LampLight);
            Step(s, 0, Lang.T("点一张牌"), Lang.T("点了才知道\n你要藏哪张")); Step(s, 1, Lang.T("按住 S 或 D"), Lang.T("手里露出一截，\n别人看得见")); Step(s, 2, Lang.T("1.5 秒脱手"), Lang.T("再过半秒\n掉到桌下就藏好")); Ui.Para(s, Lang.T("1.5 秒以前松开，牌就拿回来。警长在牌藏好以前吹哨，都算抓到。\n警长自己不能藏牌。最后一张也不能藏，只能打出。"), 30, 262, 670, Lang.Latin ? 86 : 100, 23, FlowStyle.Cream);
            Say(60, Lang.T("揍人"), FlowStyle.Wood, "Punch", Lang.T("鼠标对着一位玩家按右键，\n你的右手就伸过去揍他一拳。\n他脸上青一块，3 秒后消失。\n只是好玩，不影响输赢。"));
            Say(560, Lang.T("警长抓人"), FlowStyle.Green, "Catch", Lang.T("看到有人藏牌，马上按 F 吹哨。\n哨声一响，大家的手都收回来。\n再点那只动物，或按它的数字键。\n指对了，牌收回他手里，警徽给他。\n指错罚摸 1 张。"));
            var rest = Ui.Card(Root, 1060, 538, 480, 244, FlowStyle.NightDeep, "Rest"); Tip(rest, 0, Lang.T("点击"), Lang.T("选牌")); Tip(rest, 1, Lang.T("上拖"), Lang.T("出牌")); Tip(rest, 2, Lang.T("空格"), Lang.T("响铃时抢拍")); Tip(rest, 3, "Esc", Lang.T("菜单")); Tip(rest, 4, "E", Lang.T("摸牌")); if (App.AtTable && TableSession.Current != null && TableSession.Current.Online) Tip(rest, 5, "1–5", Lang.T("指人")); else Tip(rest, 5, "F2", Lang.T("要回警徽")); Tip(rest, 6, "M", Lang.T("麦克风开关")); Tip(rest, 7, "T", Lang.T("按住说话"));
        }
        void Say(float x, string title, Color color, string name, string text) { var c = Ui.Card(Root, x, 538, 480, 244, color, name); Ui.Label(c, title, 26, 8, 400, 46, 30, FlowStyle.LampLight); Ui.Para(c, text, 26, 58, 420, 156, 24, FlowStyle.Cream); }
        static void Cap(Transform p, int col, int row, string key, string act, string note)
        {
            const float w = 325, h = 138; bool hide = row == 1; var cap = Ui.Rect(p, 32 + col * (w + 16), 74 + row * (h + 12), w, h, hide ? FlowStyle.Lamp : FlowStyle.Cream, 5, 10, "Key" + key); cap.Shadow = new Color(.04f, .03f, .06f, .8f);
            Ui.Label(cap.transform, key, 14, 0, 80, h, 60, FlowStyle.Ink, TextAnchor.MiddleCenter); Ui.Label(cap.transform, act, 100, 26, w - 110, 46, 30, FlowStyle.Ink, TextAnchor.MiddleLeft); Ui.Label(cap.transform, note, 100, 72, w - 110, 34, 21, FlowStyle.BrickDeep, TextAnchor.MiddleLeft);
        }
        static void Step(Transform p, int i, string title, string text)
        {
            var b = Ui.Rect(p, 28 + i * 228, 74, 216, 172, FlowStyle.Cream, 4, 10, "Step" + i); Ui.Label(b.transform, title, 8, 12, 200, 46, 28, FlowStyle.Ink, TextAnchor.MiddleCenter); Ui.Para(b.transform, text, 10, 66, 196, 90, 22, FlowStyle.BrickDeep, TextAnchor.MiddleCenter);
        }
        static void Tip(Transform p, int i, string key, string what)
        {
            float x = i < 4 ? 20 : 226, y = 18 + i % 4 * 50, w = 68; var k = Ui.Rect(p, x, y, w, 40, FlowStyle.Cream, 3, 6); Ui.Label(k.transform, key, 4, 0, w - 8, 40, 21, FlowStyle.Ink, TextAnchor.MiddleCenter); Ui.Label(p, what, x + w + 12, y, i < 4 ? 118 : 142, 40, 22, FlowStyle.Cream, TextAnchor.MiddleLeft, false);
        }
        public override void GoBack() => back();
    }

    /// <summary>怎么玩：抽身份、轮流出牌、摸牌、输赢。从“怎么操作”进来。</summary>
    public sealed class RulesPage : Page
    {
        readonly Action back; public RulesPage(Action onBack) { back = onBack; }
        public override void Build()
        {
            Scene(FlowStyle.Night, 800, 104, -8, .95f, 806); Header(Lang.T("出牌规则"), Lang.T("规矩")); First = Ui.Button(Root, Lang.T("怎么操作"), 1230, 40, 230, 60, Look.Lamp, () => App.Show(new HelpPage(back)), 26, "Hands");
            Say(0, 0, Lang.T("一　先抽身份"), FlowStyle.NightDeep, Lang.T("几个人就有几张身份牌，\n1 张警长，其余都是平民。\n一人抽一张，一起翻开。\n抽到警长的先出牌。"));
            Say(1, 0, Lang.T("二　轮流出牌"), FlowStyle.BrickDeep, Lang.T("出完轮到左手边那位。\n数字要和桌上那张挨着，\n1 和 5 也算挨着。")); var row = Ui.Box(Root, "Row", X(1) + 22, 350, 330, 80); Card(row, 0, "2"); Ui.Label(row, Lang.T("后接"), 62, 10, 70, 56, 23, FlowStyle.Cream, TextAnchor.MiddleCenter); Card(row, 134, "1"); Ui.Label(row, Lang.T("或"), 196, 10, 40, 56, 23, FlowStyle.Cream, TextAnchor.MiddleCenter); Card(row, 238, "3");
            Say(2, 0, Lang.T("三　没有能接的"), FlowStyle.Green, Lang.T("点牌堆，或按 E，摸 1 张，\n然后轮到下一位。\n刚摸的要等下次才能打。\n每次最多想 18 秒，\n到时间自动出。"));
            Say(3, 0, Lang.T("四　怎么赢"), FlowStyle.Plum, Lang.T("第一个把手里的牌弄没。\n可以轮到自己时打出去，\n也可以趁警长没看见，\n偷偷藏起来。\n最后一张只能打，不能藏，\n头顶也会标红。"));
            var wide = Ui.Card(Root, X(0), 468, W * 3 + Gap * 2, 312, FlowStyle.Wood, "Special"); Ui.Label(wide, Lang.T("五　五种特殊牌"), 26, 8, 420, 50, 30, FlowStyle.LampLight);
            Kind(wide, 0, CardKind.Bell, Lang.T("听到“叮”，\n大家马上按\n空格。最慢\n的多摸 1 张。")); Kind(wide, 1, CardKind.Extra, Lang.T("除了出牌的\n那位，其他\n每人都要摸\n1 张。")); Kind(wide, 2, CardKind.Draw, Lang.T("选一个人，\n让他从你手\n里抽走 1 张，\n他看不到\n牌面。")); Kind(wide, 3, CardKind.Stick, Lang.T("谁有同数字\n的，马上能\n再贴 1 张，\n自己也行。\n从贴的人的\n下家接着出。")); Kind(wide, 4, CardKind.Ledger, Lang.T("只有警长能\n打。别人只\n能藏掉它。\n只剩它时，\n摸 1 张盖章，\n以后就能打。"));
            Say(3, 1, Lang.T("六　警长抓人"), FlowStyle.Dusk, Lang.T("看见谁藏牌，按 F 吹哨，再指\n他。指对了，牌收回他手里，\n警徽别到他胸口上；指错了，\n警长罚摸 1 张。\n头顶有光环的就是警长，\n他的头朝着谁，就在盯谁。"));
        }
        const float W = 364, Gap = 14; static float X(int col) => 50 + col * (W + Gap);
        /// <summary>一种特殊牌：左边牌面，右边一句话。</summary>
        static void Kind(Transform p, int i, CardKind k, string text)
        {
            const float w = 78, h = w * 740 / 510; float x = 20 + i * 217; var art = CardArt.Front(new CardFace(k, CardCatalog.Numbers(k).First())); var o = Ui.Rect(p, x, 74, w, h, FlowStyle.Cream, 3, 8, "Card_" + k); if (art != null) { var img = Ui.Box(o.transform, "Art", 0, 0, w, h).gameObject.AddComponent<UnityEngine.UI.RawImage>(); img.texture = art; img.raycastTarget = false; }
            Ui.Label(p, CardCatalog.KindName(k), x, 74 + h + 6, w, 38, 25, FlowStyle.LampLight, TextAnchor.MiddleCenter); Ui.Para(p, text, x + w + 9, 72, Lang.Latin ? 118 : 126, Lang.Latin ? 196 : 210, 20, FlowStyle.Cream);
        }
        static void Card(Transform p, float x, string n) { Ui.Badge(p, n, x, 6, 62, true, 35); }
        void Say(int col, int line, string title, Color color, string text) { var c = Ui.Card(Root, X(col), 142 + line * 326, W, 312, color, title); Ui.Label(c, title, 24, 8, W - 48, 50, 30, FlowStyle.LampLight); Ui.Para(c, text, 24, 68, Lang.Latin ? W - 64 : W - 40, Lang.Latin ? 206 : 220, 23, FlowStyle.Cream); }
        public override void GoBack() => back();
    }

    /// <summary>结算：谁赢了，和自己这一局的数。</summary>
    public sealed class ResultPage : Page
    {
        readonly TableResult data; public ResultPage(TableResult r) { data = r ?? new TableResult(); }
        public override void Build()
        {
            Scene(FlowStyle.BrickDeep, 1090, 140, -16, 1.15f, 770); Ui.Title(Root, data.Won ? Lang.T("你赢了！") : Lang.T("这一局收了"), 110, 60, 700, 120, 82, FlowStyle.Cream, TextAnchor.MiddleLeft, 7);
            var a = AnimalCatalog.Find(App.Me.AnimalId); var me = Ui.Card(Root, 120, 214, 420, 526, FlowStyle.Night, "Me"); Preview = new AnimalPreview(me, 3, 3, 390, 404, FlowStyle.Night); Preview.Show(a, App.Me.Look); Ui.Rect(me, 0, 404, 396, 98, FlowStyle.Wood, 5, 6); Ui.Label(me, string.IsNullOrEmpty(App.Me.Name) ? Lang.T("我") : App.Me.Name, 20, 410, 356, 84, 36, FlowStyle.Cream, TextAnchor.MiddleCenter);
            // 一张点菜小票
            var bill = Ui.Rect(Root, 640, 190, 460, 590, FlowStyle.Cream, 5, 6, "Bill"); bill.rectTransform.localRotation = Quaternion.Euler(0, 0, -1.6f); bill.Shadow = new Color(.04f, .03f, .06f, .75f); bill.ShadowOffset = new Vector2(8, -10); var b = bill.transform;
            Ui.Label(b, Lang.T("结账小票"), 34, 18, 300, 60, 38, FlowStyle.Ink); Ui.Seal(b, Lang.T("打烊"), 376, 20, 44, 5); var cut = Ui.Box(b, "Lines", 0, 0, 460, 590).gameObject.AddComponent<Strokes>(); cut.raycastTarget = false;
            void Row(int i, string k, string v) { float y = 108 + i * 55; Ui.Label(b, k, 36, y, 230, 50, 27, FlowStyle.Ink, TextAnchor.MiddleLeft, false); Ui.Label(b, v, 216, y, 208, 50, 32, FlowStyle.Ink, TextAnchor.MiddleRight); for (int d = 0; d < 26; d++) cut.Add(new Vector2(-196 + d * 15, 295 - y - 52), new Vector2(-186 + d * 15, 295 - y - 52), 2.5f, FlowStyle.CreamDim); }
            Row(0, Lang.T("打出"), Lang.F("{0} 张", data.Played)); Row(1, Lang.T("藏起来"), Lang.F("{0} 张", data.Hidden)); Row(2, Lang.T("手里还剩"), Lang.F("{0} 张", data.Remaining)); Row(3, Lang.T("抽烟"), Lang.F("{0} 次", data.Smokes)); Row(4, Lang.T("空手假动作"), Lang.F("{0} 次", data.EmptyActs)); Row(5, Lang.T("当警长抓人"), data.CaughtRight + data.CaughtWrong == 0 ? Lang.T("没抓过") : Lang.F("对 {0}　错 {1}", data.CaughtRight, data.CaughtWrong)); int s = Mathf.Max(0, Mathf.RoundToInt(data.Seconds)); Row(6, Lang.T("坐了"), s >= 60 ? Lang.F("{0} 分 {1} 秒", s / 60, s % 60) : Lang.F("{0} 秒", s));
            Ui.Para(b, data.Won ? Lang.T("你第一个把牌出完，\n这一局你赢了！") : data.Winner != "" ? Lang.F("{0}\n第一个把牌出完，赢了。", data.Winner) : Lang.T("没打完就收了，\n这一局不算胜负。"), 36, 502, 388, 76, 23, FlowStyle.BrickDeep, TextAnchor.MiddleLeft);
            First = Ui.Button(Root, Lang.T("再来一局"), 1180, 420, 330, 104, Look.Lamp, App.PlayAgain, 40); Ui.Button(Root, Lang.T("回主菜单"), 1180, 546, 330, 76, Look.Night, App.BackToMenu, 29);
            var room = App.Rooms.Room; Ui.Rect(Root, 1180, 640, 330, 88, new Color(.08f, .07f, .11f, .82f), 0, 6); Ui.Para(Root, room != null ? Lang.T("房间还留着，\n回去后大家要重新准备。") : Lang.T("练习会直接重新开桌。"), 1194, 642, 302, 84, 21, FlowStyle.Cream, TextAnchor.MiddleCenter);
        }
        public override void GoBack() => App.BackToMenu();
    }

    /// <summary>设置。真正生效的当场生效，还没接上的明说。</summary>
    public sealed class SettingsPage : Page
    {
        readonly Action back; public SettingsPage(Action onBack) { back = onBack; }
        GameSettings S => GameSettings.Current; bool dirty;
        static string Later(string field, string text = null) => GameSettings.IsConnected(field) ? null : text ?? Lang.T("稍后接入");
        public override void Build()
        {
            bool pending = false; foreach (string f in new[] { nameof(GameSettings.LookSpeed), nameof(GameSettings.FieldOfView), nameof(GameSettings.ReduceShake), nameof(GameSettings.Smoke) }) pending |= !GameSettings.IsConnected(f);
            Scene(FlowStyle.Dusk, 1380, 110, -20, .95f, 806); Header(Lang.T("设置"), Lang.T("调灯")); if (App.AtTable) Ui.Label(Root, Lang.T("语言回到主菜单再改"), 760, 46, 430, 48, 21, FlowStyle.CreamDim, TextAnchor.MiddleRight, false); else Ui.Languages(App, 1190 - Ui.LanguagesWide, 46); Ui.Button(Root, Lang.T("语音聊天"), 1216, 40, 240, 60, Look.Lamp, () => App.Show(new VoicePage(() => App.Show(new SettingsPage(back)))), 26, "Voice");
            var l = Ui.Card(Root, 60, 142, 730, 640, FlowStyle.NightDeep, "Left"); var r = Ui.Card(Root, 810, 142, 730, 640, FlowStyle.NightDeep, "Right"); Ui.Label(l, Lang.T("画面"), 34, 14, 400, 50, 31, FlowStyle.LampLight); Ui.Label(r, Lang.T("手感"), 34, 14, 400, 50, 31, FlowStyle.LampLight);
            Choice(l, 0, Lang.T("画质"), null, new[] { Lang.T("低"), Lang.T("中"), Lang.T("高") }, S.Quality, i => S.Quality = i); Choice(l, 1, Lang.T("窗口"), null, new[] { Lang.T("窗口"), Lang.T("全屏") }, S.Fullscreen ? 1 : 0, i => S.Fullscreen = i == 1);
            var sizes = FlowRunner.Resolutions(); int at = sizes.FindIndex(v => v.x == S.Width && v.y == S.Height); Name(l, 2, Lang.T("分辨率"), null); Ui.Button(l, "◀", 246, 296, 70, 60, Look.Cream, () => Res(sizes, at - 1), 24, "ResPrev").interactable = at > 0; Ui.Rect(l, 328, 296, 254, 60, FlowStyle.Dusk, 4, 7); Ui.Label(l, S.Width + " × " + S.Height, 332, 298, 246, 56, 26, FlowStyle.Cream, TextAnchor.MiddleCenter); Ui.Button(l, "▶", 594, 296, 70, 60, Look.Cream, () => Res(sizes, at + 1), 24, "ResNext").interactable = at < sizes.Count - 1;
            Choice(l, 3, Lang.T("文字大小"), null, new[] { Lang.T("小"), Lang.T("标准"), Lang.T("大") }, S.TextSize, i => { S.TextSize = i; App.Redraw(); }); Range(l, 4, Lang.T("烟雾浓度"), Later(nameof(GameSettings.Smoke)), 0, 1, S.Smoke, v => S.Smoke = v, v => Mathf.RoundToInt(v * 100) + "%");
            Range(r, 0, Lang.T("转头快慢"), Later(nameof(GameSettings.LookSpeed)), GameSettings.LookMin, GameSettings.LookMax, S.LookSpeed, v => S.LookSpeed = v, v => Lang.F("{0} 倍", v.ToString("0.0"))); Range(r, 1, Lang.T("视野角"), Later(nameof(GameSettings.FieldOfView)), GameSettings.FovMin, GameSettings.FovMax, S.FieldOfView, v => S.FieldOfView = Mathf.Round(v), v => Mathf.RoundToInt(v) + "°"); Choice(r, 2, Lang.T("减少晃动"), Later(nameof(GameSettings.ReduceShake), Lang.T("牌桌上稍后接入")), new[] { Lang.T("关"), Lang.T("开") }, S.ReduceShake ? 1 : 0, i => S.ReduceShake = i == 1);
            Range(r, 3, Lang.T("音效"), null, 0, 1, S.Volume, v => S.Volume = v, v => v <= 0 ? Lang.T("静音") : Mathf.RoundToInt(v * 100) + "%"); Range(r, 4, Lang.T("音乐"), null, 0, 1, S.Music, v => S.Music = v, v => v <= 0 ? Lang.T("关") : Mathf.RoundToInt(v * 100) + "%");
            Ui.Rect(Root, 572, 810, pending ? 760 : Lang.Latin ? 540 : 412, 44, new Color(.08f, .07f, .11f, .8f), 0, 7, "Note"); Ui.Label(Root, pending ? Lang.T("标着“稍后接入”的，等牌桌那边接上才有效果。") : Lang.T("改动马上保存。在牌桌上按 Esc 也能改。"), 584, 804, 800, 56, 21, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false);
            Ui.Button(Root, Lang.T("恢复默认"), 320, 804, 240, 56, Look.Night, () => App.Ask(Lang.T("恢复默认设置？"), Lang.T("名字、动物和语言不受影响。"), (Lang.T("恢复"), Look.Brick, () => { GameSettings.Current = new GameSettings { Language = Lang.Now }; Commit(); App.Redraw(); }), (Lang.T("算了"), Look.Night, null)), 23);
        }
        void Commit() { App.SaveSettings(); App.ApplyScreen(S); }
        void Name(Transform p, int row, string name, string note) { float y = 78 + row * 104; Ui.Label(p, name, 34, y + 18, 200, 44, 27, FlowStyle.Cream); if (note != null) Ui.Label(p, note, 34, y + 60, 210, 30, 18, FlowStyle.Lamp, TextAnchor.MiddleLeft, false); }
        void Choice(Transform p, int row, string name, string note, string[] opts, int cur, Action<int> set)
        {
            Name(p, row, name, note); float y = 78 + row * 104, w = (418 - (opts.Length - 1) * 12) / opts.Length; var made = new PawsButton[opts.Length];
            for (int i = 0; i < opts.Length; i++) { int k = i; made[i] = Ui.Button(p, opts[i], 246 + i * (w + 12), y + 10, w, 60, Look.Night, () => { set(k); foreach (var b in made) if (b != null) b.Chosen = b == made[k]; Commit(); }, 25, name + i); made[i].Chosen = i == cur; if (row == 0 && i == cur && First == null) First = made[i]; }
        }
        void Range(Transform p, int row, string name, string note, float lo, float hi, float cur, Action<float> set, Func<float, string> show)
        {
            Name(p, row, name, note); float y = 78 + row * 104; var t = Ui.Label(p, show(cur), 566, y + 10, 100, 60, 24, FlowStyle.Cream, TextAnchor.MiddleRight); Ui.Slide(p, 258, y + 18, 290, 44, lo, hi, cur, v => { set(v); t.text = show(v); dirty = true; });
        }
        void Res(System.Collections.Generic.List<Vector2Int> all, int i) { if (i < 0 || i >= all.Count) return; S.Width = all[i].x; S.Height = all[i].y; Commit(); App.Redraw(); }
        // 拖滑条时先不写硬盘，松手或离开这一页再写
        public override void Tick(float dt) { if (dirty && (UnityEngine.InputSystem.Mouse.current == null || !UnityEngine.InputSystem.Mouse.current.leftButton.isPressed)) { dirty = false; Commit(); } }
        public override void Closed() { if (dirty) { dirty = false; Commit(); } }
        public override void GoBack() => back();
    }
}
