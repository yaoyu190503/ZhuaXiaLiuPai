using UnityEngine;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>启动页。</summary>
    public sealed class SplashPage : Page
    {
        public override void Build()
        {
            Scene(FlowStyle.Night, 800, 196, 0, 1.45f, 700);
            Ui.Title(Root, "爪下留牌", 300, 262, 1000, 210, 178, FlowStyle.Cream, TextAnchor.MiddleCenter, 11); Ui.Seal(Root, "打烊", 1262, 236, 62, -7);
            Ui.Label(Root, "餐馆打烊了，还有一桌没散。", 400, 486, 800, 44, 30, FlowStyle.Ink, TextAnchor.MiddleCenter);
            Hand(Root, 250, 556, 1.1f, FlowStyle.Ink, new Color(.55f, .56f, .62f), -10); Hand(Root, 1130, 556, 1.1f, new Color(.93f, .56f, .20f), new Color(.93f, .56f, .20f), 10);
            First = Ui.Button(Root, "进店", 640, 640, 320, 92, Look.Lamp, App.EnterFromSplash, 38); Ui.Button(Root, "退出", 720, 756, 160, 56, Look.Night, App.Quit, 25);
            Ui.Label(Root, "0.1 白模版", 1330, 856, 240, 30, 19, FlowStyle.CreamDim, TextAnchor.MiddleRight, false);
        }

        /// <summary>一只握着三张牌背的爪子，从桌边伸上来。</summary>
        public static void Hand(Transform p, float x, float y, float s, Color paw, Color arm, float tilt)
        {
            var o = Ui.Box(p, "Hand", x, y, 220, 300); o.localScale = Vector3.one * s; o.localRotation = Quaternion.Euler(0, 0, tilt);
            Ui.CardBack(o, -18, 6, 112, 24); Ui.CardBack(o, 52, -14, 112, 0); Ui.CardBack(o, 122, 6, 112, -24);
            Ui.Poly(o, 48, 190, 124, 220, arm, 6, .1f, 1, .9f, 1, 1, 0, 0, 0); bool dark = paw.grayscale < .3f; Color pad = dark ? new Color(.80f, .62f, .60f) : new Color(.97f, .68f, .66f);
            Ui.Oval(o, 34, 112, 152, 132, paw, 6); float[] t = { 24, 92, 64, 66, 110, 66, 150, 92 };
            for (int i = 0; i < 4; i++) { Ui.Oval(o, t[i * 2], t[i * 2 + 1], 48, 62, paw, 6); Ui.Oval(o, t[i * 2] + 12, t[i * 2 + 1] + 14, 24, 32, pad, 0); }
            Ui.Oval(o, 44, 118, 132, 110, paw, 0); Ui.Oval(o, 74, 148, 74, 58, pad, 0);
        }
    }

    /// <summary>昵称输入框，带字数和提示。启动时和个人资料页共用。</summary>
    public sealed class NameField
    {
        public readonly InputField Field; readonly Text count, hint;
        public NicknameCheck Check => Nickname.Check(Field.text);
        public NameField(Transform parent, string value, float x, float y, float w, System.Action enter)
        {
            Field = Ui.Input(parent, value, Nickname.Default, x, y, w, 78, 36, _ => Refresh(), enter);
            count = Ui.Label(parent, "", x + w - 170, y + 86, 170, 34, 22, FlowStyle.Cream, TextAnchor.MiddleRight); hint = Ui.Label(parent, "", x, y + 86, w - 180, 34, 22, FlowStyle.Cream); Refresh();
        }
        void Refresh()
        {
            var c = Check; bool bad = !c.Ok; count.text = c.Count + " / " + Nickname.Max; count.color = bad ? FlowStyle.LampLight : FlowStyle.CreamDim;
            hint.text = c.Message != "" ? c.Message : Drawable(c.Name) ? "这个名字可以用。" : "可以用，不过 emoji 在这一版里还显示不出来。"; hint.color = bad ? FlowStyle.LampLight : FlowStyle.CreamDim;
        }
        /// <summary>现在的字体没有 emoji，提前告诉玩家，免得以为没输进去。</summary>
        static bool Drawable(string s) { foreach (char c in s) if (char.IsSurrogate(c) || !Paws.Shared.PawsFont.Bold.HasCharacter(c)) return false; return true; }
        /// <summary>名字合格就返回清理后的名字，否则返回 null，并把提示改成警示色。</summary>
        public string Accept() { var c = Check; Refresh(); return c.Ok ? c.Name : null; }
    }

    /// <summary>第一次启动：起名字。</summary>
    public sealed class NamePage : Page
    {
        NameField name;
        public override void Build()
        {
            Scene(FlowStyle.Dusk, 960, 150, -12, 1.1f, 740); Header("怎么称呼你？", "常客");
            var card = Ui.Card(Root, 370, 236, 860, 424, FlowStyle.NightDeep, "NameCard"); Ui.Label(card, "第一次来，先留个名字，坐下后大家都看得到。", 44, 30, 750, 44, 26, FlowStyle.Cream, TextAnchor.MiddleLeft, false);
            name = new NameField(card, App.Me.Name, 44, 98, 748, Next); First = name.Field;
            Ui.Button(card, "下一步，挑只动物", 44, 252, 748, 78, Look.Lamp, Next, 30, "Next");
            Ui.Label(card, "2 到 12 个字，emoji 也算一个。以后在“个人资料”里随时能改。", 44, 344, 748, 40, 21, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false);
        }
        void Next()
        {
            string n = name.Accept(); if (n == null) { App.Toast(name.Check.Message); return; }
            App.Me.Name = n; Pick();
        }
        void Pick()
        {
            App.Show(new AnimalPage(AnimalCatalog.All, App.Me.AnimalId, "就选它", id => { if (App.Me.AnimalId != id) App.Me.Look = ProfilePage.Moved(App.Me.Look); App.Me.AnimalId = id; Dress(App); }, () => App.Show(new NamePage())));
        }
        /// <summary>选完动物接着打扮。不想打扮直接点“完成”。</summary>
        static void Dress(FlowApp app) => app.Show(new MakeoverPage(app.Me.AnimalId, app.Me.Look, app.Me.Name, "完成", (l, n) => { app.Me.Look = l; app.Me.Name = n; app.SaveProfile(); app.Show(new MenuPage()); }, () => { var n = new NamePage { App = app }; n.Pick(); }));
        public override void GoBack() => App.Show(new SplashPage());
    }

    /// <summary>主菜单。</summary>
    public sealed class MenuPage : Page
    {
        Text trait, count, number; CardTurn cards; readonly System.Collections.Generic.Dictionary<string, PawsButton> faces = new System.Collections.Generic.Dictionary<string, PawsButton>();
        const float Mid = 848;   // 大牌的正中
        public override void Build()
        {
            Scene(FlowStyle.Night, Mid + 28, 150, -9, 1.3f, 760);
            Ui.Title(Root, "爪下留牌", 96, 40, 640, 140, 104, FlowStyle.Cream, TextAnchor.MiddleLeft, 8); Ui.Seal(Root, "打烊", 560, 58, 46, -7);
            float y = 206; PawsButton B(string t, Look k, System.Action a, float h = 78) { var b = Ui.Button(Root, t, 100, y, 420, h, k, a, 30); y += h + 16; return b; }
            First = B("创建房间", Look.Lamp, () => App.Show(new CreatePage()), 92); B("输入房间码", Look.Cream, () => App.Show(new JoinPage())); B("练习", Look.Night, AskPractice); B("个人资料", Look.Night, () => App.Show(new ProfilePage())); B("设置", Look.Night, () => App.Show(new SettingsPage(() => App.Show(new MenuPage())))); B("退出", Look.Night, GoBack, 60);

            // 中间像一张牌：这就是你坐下后的样子。背后两张牌背，换动物时翻过来
            var top = Ui.Rect(Root, Mid - 152, 146, 304, 46, new Color(.08f, .07f, .11f, .86f), 0, 7, "Pick"); count = Ui.Label(top.transform, "", 8, 1, 288, 44, 24, FlowStyle.LampLight, TextAnchor.MiddleCenter);
            var hold = Ui.Box(Root, "Cards", 0, 0, FlowStyle.W, FlowStyle.H); var left = Ui.CardBack(hold, Mid - 177 - 112, 338, 224, 13); var right = Ui.CardBack(hold, Mid + 177 - 112, 338, 224, -13);
            var card = Ui.Card(hold, Mid - 170, 208, 340, 520, FlowStyle.Green, "Me"); Preview = new AnimalPreview(card, 3, 3, 310, 336, FlowStyle.Green); number = Ui.Badge(card, "", 14, 12, 60, true, 27);
            Ui.Rect(card, 0, 338, 316, 158, FlowStyle.Wood, 5, 6); Ui.Seal(card, "常客", 16, 364, 38, -3); Ui.Label(card, App.Me.Name, 72, 352, 234, 60, 33, FlowStyle.Cream); trait = Ui.Para(card, "", 72, 414, 234, 58, 20, FlowStyle.CreamDim); cards = new CardTurn((RectTransform)card.parent, left, right);
            Ui.Button(Root, "◀", Mid - 256, 420, 72, 98, Look.Lamp, () => Turn(-1), 32, "AnimalPrev"); Ui.Button(Root, "▶", Mid + 184, 420, 72, 98, Look.Lamp, () => Turn(1), 32, "AnimalNext");
            Ui.Button(Root, "随机一只", Mid - 218, 774, 208, 64, Look.Lamp, Random, 26, "AnimalRandom");
            Ui.Button(Root, "自定义角色", Mid + 10, 774, 208, 64, Look.Cream, () => App.Show(new MakeoverPage(App.Me.AnimalId, App.Me.Look, App.Me.Name, "完成", (l, n) => { App.Me.Look = l; App.Me.Name = n; App.SaveProfile(); App.Show(new MenuPage()); }, () => App.Show(new MenuPage()))), 26);

            // 右边：二十只都摆出来，点哪只就是哪只
            const float w = 88, h = 108, gap = 9; float x0 = 1190, y0 = 146; Ui.Label(Root, "点哪只，就是哪只", x0, y0, 380, 46, 24, FlowStyle.Cream); faces.Clear(); var all = AnimalCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i]; var b = Ui.Button(Root, null, x0 + i % 4 * (w + gap), y0 + 54 + i / 4 * (h + gap), w, h, Look.Card, () => Pick(a.Id), 18, "Face_" + a.Id); faces[a.Id] = b; b.interactable = a.ModelReady;
                Ui.Rect(b.Body, 6, 6, w - 12, 70, a.ModelReady ? Tint(i) : FlowStyle.NightDeep, 3, 5); AnimalPortrait.Draw(b.Body, a, 15, 11, 58, !a.ModelReady); Ui.Label(b.Body, a.DisplayName, 2, 77, w - 4, 28, 18, FlowStyle.Ink, TextAnchor.MiddleCenter);
            }
            Refresh();
        }
        public override void Tick(float dt) => cards.Tick(dt);
        public override void Closed() => cards?.Finish();
        /// <summary>翻牌动画，截图用。</summary>
        public CardTurn Cards => cards;
        static Color Tint(int k) { switch (k % 3) { case 0: return FlowStyle.Night; case 1: return FlowStyle.Green; default: return FlowStyle.Dusk; } }
        /// <summary>换成这只动物，马上存好。帽子和衣服留着，毛色和五官回到新动物自己的。</summary>
        void Become(string id) { if (App.Me.AnimalId == id) return; App.Me.Look = ProfilePage.Moved(App.Me.Look); App.Me.AnimalId = id; App.SaveProfile(); }
        /// <summary>左右箭头：翻到上一只、下一只做好的动物。</summary>
        void Turn(int step) { var all = Ready(); int at = all.FindIndex(x => x.Id == App.Me.AnimalId); Change(all[(at + step + all.Count) % all.Count].Id, step); }
        void Pick(string id) { var all = Ready(); Change(id, all.FindIndex(x => x.Id == id) - all.FindIndex(x => x.Id == App.Me.AnimalId)); }
        void Random() { var all = Ready(); all.RemoveAll(x => x.Id == App.Me.AnimalId); if (all.Count > 0) Pick(all[UnityEngine.Random.Range(0, all.Count)].Id); }
        void Change(string id, int way) { if (id == App.Me.AnimalId) return; cards.Begin(way, Preview); UiSounds.Flip(); Become(id); Refresh(); }
        static System.Collections.Generic.List<AnimalRecord> Ready() { var l = new System.Collections.Generic.List<AnimalRecord>(); foreach (var x in AnimalCatalog.All) if (x.ModelReady) l.Add(x); return l; }
        void Refresh() { var a = AnimalCatalog.Find(App.Me.AnimalId); var all = Ready(); int at = all.FindIndex(x => x.Id == a.Id); count.text = "选你的动物　" + (at + 1) + " / " + all.Count; number.text = a.Number.ToString(); trait.text = Ui.Glue(a.DisplayName + "，" + a.Trait); foreach (var b in faces) if (b.Value.Chosen != (b.Key == a.Id)) b.Value.Chosen = b.Key == a.Id; Preview.Show(a, App.Me.Look);
            // 趁空把别的动物备好：先左右两边的，再往外
            var next = new System.Collections.Generic.List<(string, AnimalLook)> { (a.Id, App.Me.Look) }; var wear = ProfilePage.Moved(App.Me.Look); for (int i = 1; i <= all.Count / 2; i++) { next.Add((all[(at + i) % all.Count].Id, wear)); next.Add((all[(at - i + all.Count) % all.Count].Id, wear)); } Shared.PawsFactories.Characters.Ahead(next);
        }
        void AskPractice() => App.Ask("练习", "直接坐下，不用等人。开局先抽身份，抽到警长的先出牌，也能吹哨抓人：抓对了，警徽交给被抓的那位；抓错了，罚摸 1 张牌。有人打出响铃牌，大家抢按 空格，最慢的多摸 1 张。陪练会随机抽烟、藏牌、做假动作。要几个人的桌子？", ("4 人桌", Look.Lamp, () => App.Practice(4)), ("5 人桌", Look.Lamp, () => App.Practice(5)), ("6 人桌", Look.Lamp, () => App.Practice(6)), ("怎么操作", Look.Cream, () => App.Show(new HelpPage(() => { App.Show(new MenuPage()); AskPracticeAgain(); }))), ("算了", Look.Night, null));
        void AskPracticeAgain() => ((MenuPage)App.Page).AskPractice();
        public override void GoBack() => App.Ask("要走了吗？", "名字、动物、打扮和设置都已经存好了。", ("退出游戏", Look.Brick, App.Quit), ("再坐会儿", Look.Night, null));
    }
}
