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
            Ui.Languages(App, FlowStyle.W - 40 - Ui.LanguagesWide, 34); Ui.Title(Root, Lang.T("爪下留牌"), 350, 262, 900, 210, 178, FlowStyle.Cream, TextAnchor.MiddleCenter, 11); Ui.Seal(Root, Lang.T("打烊"), 1262, 236, 62, -7);
            Ui.Label(Root, Lang.T("餐馆打烊了，还有一桌没散。"), 400, 486, 800, 44, 30, FlowStyle.Ink, TextAnchor.MiddleCenter);
            Hand(Root, 250, 556, 1.1f, FlowStyle.Ink, new Color(.55f, .56f, .62f), -10); Hand(Root, 1130, 556, 1.1f, new Color(.93f, .56f, .20f), new Color(.93f, .56f, .20f), 10);
            First = Ui.Button(Root, Lang.T("进店"), 640, 640, 320, 92, Look.Lamp, App.EnterFromSplash, 38); Ui.Button(Root, Lang.T("退出"), 720, 756, 160, 56, Look.Night, App.Quit, 25);
            Ui.Label(Root, Lang.T("0.1 白模版"), 1330, 856, 240, 30, 19, FlowStyle.CreamDim, TextAnchor.MiddleRight, false);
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
            hint.text = c.Message != "" ? c.Message : Drawable(c.Name) ? Lang.T("这个名字可以用。") : Lang.T("可以用，不过 emoji 在这一版里还显示不出来。"); hint.color = bad ? FlowStyle.LampLight : FlowStyle.CreamDim;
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
            Scene(FlowStyle.Dusk, 960, 150, -12, 1.1f, 740); Header(Lang.T("怎么称呼你？"), Lang.T("常客"));
            var card = Ui.Card(Root, 370, 236, 860, 424, FlowStyle.NightDeep, "NameCard"); Ui.Label(card, Lang.T("第一次来，先留个名字，坐下后大家都看得到。"), 44, 30, 750, 44, 26, FlowStyle.Cream, TextAnchor.MiddleLeft, false);
            name = new NameField(card, App.Me.Name, 44, 98, 748, Next); First = name.Field;
            Ui.Button(card, Lang.T("下一步，选个角色"), 44, 252, 748, 78, Look.Lamp, Next, 30, "Next");
            Ui.Label(card, Lang.T("2 到 12 个字，emoji 也算一个。以后在“个人资料”里随时能改。"), 44, 344, 748, 40, 21, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false);
        }
        void Next()
        {
            string n = name.Accept(); if (n == null) { App.Toast(name.Check.Message); return; }
            App.Me.Name = n; Pick();
        }
        /// <summary>接着选动物，想打扮就在那一页点“自定义角色外观”。选好才算设置完成。</summary>
        void Pick() => App.Show(new RolePage(new RolePage.Role { Animal = App.Me.AnimalId, Look = App.Me.Look, Name = App.Me.Name }, Lang.T("就选它"), r => { App.Me.Take(r); App.SaveProfile(); App.Show(new MenuPage()); }, null, r => { App.Me.Take(r); App.Show(new NamePage()); }));
        public override void GoBack() => App.Show(new SplashPage());
    }

    /// <summary>主菜单。右边只放一只动物，左右翻着换；二十只头像和打扮在“自定义角色”里。</summary>
    public sealed class MenuPage : Page
    {
        AnimalPick pick; const float Mid = 1080, CardWide = 380;   // 大牌的正中和宽
        public override void Build()
        {
            Scene(FlowStyle.Night, Mid + 28, 150, -9, 1.3f, 760); bool latin = Lang.Latin;
            Ui.Title(Root, Lang.T("爪下留牌"), 96, 40, latin ? 500 : 640, 140, 104, FlowStyle.Cream, TextAnchor.MiddleLeft, 8); Ui.Seal(Root, Lang.T("打烊"), latin ? 620 : 560, 58, 46, -7); Ui.Languages(App, FlowStyle.W - 40 - Ui.LanguagesWide, 34);
            float y = 206; PawsButton B(string t, Look k, System.Action a, float h = 68) { var b = Ui.Button(Root, t, 100, y, 420, h, k, a, 29); y += h + 12; return b; }
            First = B(Lang.T("创建房间"), Look.Lamp, () => App.Show(new CreatePage()), 86); B(Lang.T("输入房间码"), Look.Cream, () => App.Show(new JoinPage())); B(Lang.T("练习"), Look.Night, AskPractice); B(Lang.T("玩法介绍"), Look.Cream, () => App.Show(new CardsPage(() => App.Show(new MenuPage())))); B(Lang.T("个人资料"), Look.Night, () => App.Show(new ProfilePage())); B(Lang.T("设置"), Look.Night, () => App.Show(new SettingsPage(() => App.Show(new MenuPage())))); B(Lang.T("退出"), Look.Night, GoBack, 56);

            // 这就是你坐下后的样子。换一只马上存好
            pick = new AnimalPick(Root, Mid, 204, CardWide, 560, App.Me.Name, App.Me.AnimalId, App.Me.Look, (id, look) => { App.Me.AnimalId = id; App.Me.Look = look; App.SaveProfile(); }); Preview = pick.Preview;
            Ui.Button(Root, Lang.T("自定义角色"), Mid - CardWide / 2, 784, CardWide, 78, Look.Lamp, Customize, 31, "Customize");
        }
        /// <summary>选了哪只、改了什么都马上存好，返回和“选好了”一样。</summary>
        void Customize() => App.Show(new RolePage(new RolePage.Role { Animal = App.Me.AnimalId, Look = App.Me.Look, Name = App.Me.Name }, Lang.T("选好了"), _ => App.Show(new MenuPage()), r => { App.Me.Take(r); App.SaveProfile(); }));
        public override void Tick(float dt) => pick.Cards.Tick(dt);
        public override void Closed() => pick?.Cards.Finish();
        /// <summary>翻牌动画，截图用。</summary>
        public CardTurn Cards => pick.Cards;
        void AskPractice() => App.Ask(Lang.T("练习"), Lang.T("直接坐下，不用等人。开局先抽身份，抽到警长的先出牌，也能吹哨抓人：抓对了，警徽交给被抓的那位；抓错了，罚摸 1 张牌。有人打出响铃牌，大家抢按 空格，最慢的多摸 1 张。陪练会随机抽烟、藏牌、做假动作。要几个人的桌子？"), (Lang.T("4 人桌"), Look.Lamp, () => App.Practice(4)), (Lang.T("5 人桌"), Look.Lamp, () => App.Practice(5)), (Lang.T("6 人桌"), Look.Lamp, () => App.Practice(6)), (Lang.T("怎么操作"), Look.Cream, () => App.Show(new HelpPage(() => { App.Show(new MenuPage()); AskPracticeAgain(); }))), (Lang.T("算了"), Look.Night, null));
        void AskPracticeAgain() => ((MenuPage)App.Page).AskPractice();
        public override void GoBack() => App.Ask(Lang.T("要走了吗？"), Lang.T("名字、动物、打扮和设置都已经存好了。"), (Lang.T("退出游戏"), Look.Brick, App.Quit), (Lang.T("再坐会儿"), Look.Night, null));
    }
}
