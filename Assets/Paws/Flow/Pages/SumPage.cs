using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>
    /// 算题赚筹码：十以内的加减法，一题接一题，答对一题赚一点，答错不扣。从大堂的筹码柜台进来。
    /// 直接按键盘上的数字就算答了，不用按回车；也可以点底下的数字。
    /// </summary>
    public sealed class SumPage : Page
    {
        // ---- 可调，秒 ----
        /// <summary>答对了停多久换下一题；答错了把正确答案亮多久；答案是 10 时，按了 1 以后等 0 等多久。</summary>
        const float RightFor = .45f, WrongFor = 1.7f, TenFor = 1.5f;
        static readonly Color dark = new Color(.08f, .07f, .11f, .75f);

        readonly System.Random rng = new System.Random(); readonly List<PawsButton> keys = new List<PawsButton>(); Sum now; Text ask, say, have, won; float wait, ten; int earned, shown = -1, pick = -1;
        /// <summary>现在这一题；这次一共赚了多少；正在亮对错，先不收答案。检查用。</summary>
        public Sum Now => now; public int Earned => earned; public bool Showing => wait > 0;
        public SumPage() { now = Sum.Next(rng, default); }

        public override void Build()
        {
            Veil(); keys.Clear(); shown = -1; var c = Ui.Card(Root, 230, 104, 1140, 692, FlowStyle.NightDeep, "Sums"); Ui.Title(c, Lang.T("算题赚筹码"), 36, 14, 640, 80, 50, FlowStyle.Cream); Ui.Seal(c, Lang.T("算账"), 1040, 20, 42);
            Ui.Label(c, Lang.F("十以内的加减法，答对一题赚 {0} 个筹码，答错不扣。", SumPay.Each), 40, 98, 1040, 44, 25, FlowStyle.LampLight, TextAnchor.MiddleLeft, false);
            Ui.Rect(c, 36, 156, 1060, 214, dark, 0, 10, "Board"); ask = Ui.Title(c, "", 36, 160, 1060, 200, 118, FlowStyle.Cream, TextAnchor.MiddleCenter, 7);
            const float w = 88, gap = 9.2f; for (int i = 0; i <= Sum.Most; i++) { int n = i; keys.Add(Ui.Button(c, n.ToString(), 36 + i * (w + gap), 392, w, 96, Look.Cream, () => Answer(n), 42, "Num" + n)); }
            Ui.Button(c, Lang.T("← 回大堂"), 780, 26, 230, 56, Look.Night, GoBack, 24, "Back");   // 放在数字后面：按方向键先选到数字，不是先选到“回大堂”
            say = Ui.Label(c, "", 36, 500, 1060, 56, 28, FlowStyle.CreamDim, TextAnchor.MiddleCenter);
            Ui.Rect(c, 36, 570, 522, 76, dark, 0, 8, "Have"); have = Ui.Label(c, "", 60, 572, 480, 72, 30, FlowStyle.Cream); Ui.Rect(c, 574, 570, 522, 76, dark, 0, 8, "Won"); won = Ui.Label(c, "", 598, 572, 480, 72, 30, FlowStyle.LampLight); Draw();
        }
        void Draw()
        {
            bool right = pick == now.Answer, done = wait > 0; ask.text = now + " = " + (done ? now.Answer.ToString() : ten > 0 ? "1" : "?"); ask.color = done ? right ? FlowStyle.LampLight : FlowStyle.Lamp : FlowStyle.Cream;
            say.text = !done ? Lang.T("直接按键盘上的数字，也可以点上面的") : right ? Lang.F("对了，{0}", Chips.Net(SumPay.Each)) : Lang.F("不对，{0} = {1}", now, now.Answer); say.color = !done ? FlowStyle.CreamDim : right ? FlowStyle.LampLight : FlowStyle.Cream;
            for (int i = 0; i < keys.Count; i++) { keys[i].Chosen = done && i == now.Answer; keys[i].Repaint(); } won.text = Lang.F("这次赚了 {0}", Chips.Say(earned)); Count();
        }
        void Count() { int n = App.Rooms.Room?.Me?.Chips ?? 0; if (n == shown) return; shown = n; have.text = Lang.F("手里的筹码 {0}", Chips.Say(n)); }

        /// <summary>答这一题。</summary>
        public void Answer(int n)
        {
            if (wait > 0) return; ten = 0; pick = n; bool right = n == now.Answer; if (right && App.Rooms.Solve(now, n)) earned += SumPay.Each; if (right) UiSounds.Coin(); else UiSounds.Flip(); wait = right ? RightFor : WrongFor; Draw();
        }
        /// <summary>回车留给答题：按完数字顺手敲一下不会点到别的按钮。用方向键选中了数字时照样能按。</summary>
        public override bool OwnEnter => true;
        /// <summary>键盘按了一个数字。答案是 10 的时候，1 要等一下后面的 0，或者一个回车。</summary>
        public void Type(int digit)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); if (wait > 0) return; if (ten > 0) { Answer(digit == 0 ? 10 : 1); return; } if (digit == 1 && now.Answer == 10) { ten = TenFor; Draw(); return; } Answer(digit);
        }
        public override void Tick(float dt)
        {
            Count(); if (wait > 0 && (wait -= dt) <= 0) { now = Sum.Next(rng, now); pick = -1; Draw(); } if (ten > 0 && (ten -= dt) <= 0) Answer(1);
            var k = Keyboard.current; if (k == null || App.DialogOpen) return; if (ten > 0 && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) { Answer(1); return; } for (int i = 0; i < 10; i++) if (k[Key.Digit1 + (i + 9) % 10].wasPressedThisFrame || k[Key.Numpad0 + i].wasPressedThisFrame) { Type(i); return; }
        }
        public override void GoBack() => App.Home();
    }
}
