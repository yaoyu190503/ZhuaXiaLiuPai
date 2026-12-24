using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Paws.Flow
{
    public enum Look { Lamp, Night, Brick, Cream, Card }

    /// <summary>统一的按钮。悬停抬起变亮，按下沉下去，禁用发灰，键盘选中时套一圈亮边。</summary>
    public sealed class PawsButton : Button
    {
        public RectTransform Body; public Shape Face, Ring; public Text Label; public InkOutline Weight; public Look Style; bool chosen;
        /// <summary>单选项用：当前选中的那个。</summary>
        public bool Chosen { get => chosen; set { chosen = value; Repaint(); } }
        /// <summary>最近一次操作来自键盘时才显示焦点框。</summary>
        public static bool KeyboardMode { get; private set; }
        static readonly List<PawsButton> live = new List<PawsButton>();
        SelectionState last;

        public static void SetKeyboardMode(bool on) { if (KeyboardMode == on) return; KeyboardMode = on; foreach (var b in live) b.Repaint(); }
        protected override void OnEnable() { live.Add(this); base.OnEnable(); }
        protected override void OnDisable() { live.Remove(this); base.OnDisable(); }
        protected override void DoStateTransition(SelectionState state, bool instant) { last = state; Repaint(); }
        /// <summary>鼠标滑进来“啵”一声。换页时按钮自己出现在鼠标底下不算，按不了的也不响。</summary>
        public override void OnPointerEnter(PointerEventData e) { base.OnPointerEnter(e); if (e.delta.sqrMagnitude > 0 && IsInteractable()) UiSounds.Pop(); }
        // 鼠标点过之后不留焦点框，也不让空格误触上一次点的按钮
        public override void OnPointerClick(PointerEventData e) { base.OnPointerClick(e); if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject) EventSystem.current.SetSelectedGameObject(null); }

        public static void Colors(Look look, bool on, out Color fill, out Color line, out Color ink)
        {
            line = FlowStyle.Ink; ink = FlowStyle.Ink;
            switch (look)
            {
                case Look.Lamp: fill = FlowStyle.Lamp; break;
                case Look.Brick: fill = FlowStyle.Brick; ink = FlowStyle.Cream; break;
                case Look.Cream: fill = on ? FlowStyle.Lamp : FlowStyle.Cream; break;
                case Look.Card: fill = on ? FlowStyle.LampLight : FlowStyle.Cream; break;
                default: fill = on ? FlowStyle.Lamp : FlowStyle.NightDeep; ink = on ? FlowStyle.Ink : FlowStyle.Cream; break;
            }
        }

        public void Repaint()
        {
            if (Face == null || Body == null) return;
            // 弹窗打开时整页会失效，那种情况不变灰，只有自己被禁用才变灰
            bool off = !interactable; Colors(Style, chosen, out var fill, out var line, out var ink); float y = 0;
            if (off) { fill = FlowStyle.Mix(FlowStyle.Mix(fill, FlowStyle.Grey, .72f), FlowStyle.NightDeep, .35f); ink = FlowStyle.Mix(fill, FlowStyle.Cream, .55f); }
            else if (last == SelectionState.Pressed) { fill = FlowStyle.Mix(fill, FlowStyle.Ink, .16f); y = -FlowStyle.PressDrop; }
            else if (last == SelectionState.Highlighted) { fill = FlowStyle.Mix(fill, Style == Look.Night && !chosen ? FlowStyle.SkyBlue : Color.white, .28f); y = FlowStyle.HoverLift; }
            Face.Shadow = off || last == SelectionState.Pressed ? FlowStyle.None : new Color(0.05f, 0.04f, 0.07f, .85f); Face.Paint(fill, line); Face.SetVerticesDirty();
            // 深色字在亮底上显得细，用同色描一圈补粗
            if (Label != null) { Label.color = ink; if (Weight != null) { Weight.Ink = ink; Weight.enabled = ink == FlowStyle.Ink; } }
            Body.anchoredPosition = new Vector2(0, y);
            if (Ring != null) Ring.enabled = KeyboardMode && last == SelectionState.Selected && !off;
        }
    }
}
