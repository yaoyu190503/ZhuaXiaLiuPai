using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.World;

namespace Paws.Party
{
    /// <summary>底下那排按钮里的一个：键盘上哪个键、写什么、按了做什么。</summary>
    public sealed class PartyButton
    {
        /// <summary>1 到 9，或者大写字母。M、T 是语音，G、X 是大堂的，Q 是抽烟，别用。</summary>
        public char Key; public string Text; public int Act, N; public Look Look = Look.Cream; public bool On = true;
        /// <summary>画一枚筹码：第几种颜色，见 ChipPile.Hex。-1 是不画。</summary>
        public int Chip = -1;
        /// <summary>不发给裁判，只在自己这边做的事，例如翻页、调数目。填了它就不看 Act。</summary>
        public Action Do;
        public PartyButton(char key, string text, int act, int n = 0, Look look = Look.Cream) { Key = key; Text = text; Act = act; N = n; Look = look; }
        internal string Id => Key + Text + (int)Look + Chip;
    }

    /// <summary>
    /// 屏幕底下的一条：上面一行字说现在怎么回事、还剩几秒，下面一排按钮，每个按钮左上角写着键盘上的键。
    /// 每次桌面变了，把现在该有的按钮整套给它；和刚才一样就不重画。
    /// </summary>
    public sealed class PartyBar
    {
        const float H = 76, Gap = 12, Most = 1040; static readonly Color back = new Color(.08f, .07f, .11f, .88f);
        readonly RectTransform panel, row; readonly Text status; readonly Action<int, int> send; readonly List<(PartyButton Of, PawsButton View)> shown = new List<(PartyButton, PawsButton)>(); string laid; bool lit;
        /// <summary>正说着的那一行，检查用。</summary>
        public string Status => status.text; public bool Open => panel.gameObject.activeSelf; string said = "";
        /// <summary>菜单开着，按钮和键盘都先不管用。</summary>
        public bool Blocked;
        /// <summary>按了一下，不管是鼠标还是键盘。</summary>
        public event Action Pressed;

        internal PartyBar(RectTransform root, Action<int, int> send)
        {
            this.send = send; panel = Ui.Rect(root, 0, 0, 620, 56, back, 0, 12, "PartyBar").rectTransform; panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, 0); panel.anchoredPosition = new Vector2(0, 12); status = Ui.Label(panel, "", 20, 6, 580, 42, 25, FlowStyle.Cream, TextAnchor.MiddleCenter); row = Ui.Box(panel, "Buttons", 0, 50, 580, 84); panel.gameObject.SetActive(false);
        }
        /// <summary>整套换成这样。text 是空的、又没有按钮，这一条就收起来。lit 是该我动了，字亮起来。</summary>
        public void Set(string text, bool lit, params PartyButton[] buttons)
        {
            said = text ?? ""; this.lit = lit; string key = Lang.Now + GameSettings.Current.TextSize; foreach (var b in buttons) key += "|" + b.Id; if (key != laid) { laid = key; Lay(buttons); }
            for (int i = 0; i < buttons.Length; i++) { shown[i] = (buttons[i], shown[i].View); if (shown[i].View.interactable != buttons[i].On) { shown[i].View.interactable = buttons[i].On; shown[i].View.Repaint(); } } bool open = said != "" || buttons.Length > 0; if (Open != open) panel.gameObject.SetActive(open);
        }
        void Lay(PartyButton[] all)
        {
            Ui.Clear(row); shown.Clear(); float x = 0, w = all.Length == 0 ? 0 : Mathf.Min(220, (Most - Gap * (all.Length - 1)) / all.Length); for (int i = 0; i < all.Length; i++)
            {
                var a = all[i]; int k = i; var b = Ui.Button(row, a.Chip < 0 ? a.Text : null, x, 2, w, H, a.Look, null, 27, "Party_" + a.Key); b.onClick.AddListener(() => Press(k)); bool dark = a.Look == Look.Night || a.Look == Look.Brick; var cap = Ui.Rect(b.Body, 7, 7, 26, 26, dark ? FlowStyle.Cream : FlowStyle.Ink, 0, 5, "Cap"); Ui.Label(cap.transform, a.Key.ToString(), 0, 0, 26, 26, 17, dark ? FlowStyle.Ink : FlowStyle.Cream, TextAnchor.MiddleCenter);
                if (a.Chip >= 0) { Chip(b.Body, w / 2 - 21, 5, 42, a.Chip); Ui.Label(b.Body, a.Text, 4, 45, w - 8, 28, 22, dark ? FlowStyle.Cream : FlowStyle.Ink, TextAnchor.MiddleCenter); } else if (b.Label != null) { b.Label.rectTransform.sizeDelta -= new Vector2(26, 0); b.Label.rectTransform.anchoredPosition += new Vector2(13, 0); } shown.Add((a, b)); x += w + Gap;
            }
            float wide = Mathf.Max(0, x - Gap); row.sizeDelta = new Vector2(wide, 84); row.anchorMin = row.anchorMax = row.pivot = new Vector2(.5f, 1); row.anchoredPosition = new Vector2(0, -50); panel.sizeDelta = new Vector2(Mathf.Max(wide + 48, 620), all.Length > 0 ? 142 : 56); var r = status.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, 1); r.anchoredPosition = new Vector2(0, -7); r.sizeDelta = new Vector2(panel.sizeDelta.x - 40, 42);
        }
        /// <summary>一枚筹码的小图。</summary>
        static void Chip(Transform on, float x, float y, float s, int kind)
        {
            var o = Ui.Oval(on, x, y, s, s, Shared.PawsMat.Hex(ChipPile.Hex[kind]), Mathf.Max(2, s * .06f), "Chip"); for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; Ui.Oval(o.transform, s * (.5f + .39f * Mathf.Cos(a)) - s * .07f, s * (.5f + .39f * Mathf.Sin(a)) - s * .07f, s * .14f, s * .14f, FlowStyle.Cream, 0, "Notch"); } Ui.Oval(o.transform, s * .21f, s * .21f, s * .58f, s * .58f, FlowStyle.Cream, Mathf.Max(1, s * .035f), "Face");
        }
        void Press(int i) { if (Blocked || i >= shown.Count || !shown[i].Of.On) return; var b = shown[i].Of; Pressed?.Invoke(); if (b.Do != null) b.Do(); else send(b.Act, b.N); }
        /// <summary>按了键盘上的一个键。有这个按钮、现在能按，就当点了它。</summary>
        public bool Press(char key) { for (int i = 0; i < shown.Count; i++) if (shown[i].Of.Key == key && shown[i].Of.On && Open && !Blocked) { Press(i); return true; } return false; }
        /// <summary>现在能按的键，检查用。</summary>
        public string Keys { get { string s = ""; if (Open && !Blocked) foreach (var b in shown) if (b.Of.On) s += b.Of.Key; return s; } }

        internal void Step(float left)
        {
            string s = left > 0 ? said + Lang.F("（{0}）", Mathf.CeilToInt(left)) : said; if (status.text != s) status.text = s; var c = lit ? FlowStyle.LampLight : FlowStyle.Cream; if (status.color != c) status.color = c; var k = Keyboard.current; if (k == null || !Open || Blocked) return;
            for (int i = 0; i < shown.Count; i++) if (Hit(k, shown[i].Of.Key)) { Press(i); return; }
        }
        static bool Hit(Keyboard k, char c)
        {
            if (c >= 'A' && c <= 'Z') return k[Key.A + (c - 'A')].wasPressedThisFrame; if (c < '1' || c > '9') return false; int n = c - '1'; return k[Key.Digit1 + n].wasPressedThisFrame || k[Key.Numpad1 + n].wasPressedThisFrame;
        }
    }
}
