using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;

namespace Paws.Party
{
    /// <summary>牌子的样子：普通、该他动了、赢了、输了、写数目。</summary>
    public enum TagLook { Plain, Active, Win, Lose, Money }

    /// <summary>贴在桌上某一处的小字牌：押了多少、几点、谁赢了。一直朝着镜头，远了自己变小。</summary>
    public sealed class PartyTags
    {
        /// <summary>多远时是原来的大小（米）。</summary>
        const float Near = 1.05f; static readonly Color back = new Color(.08f, .07f, .11f, .88f);
        sealed class Tag { public RectTransform Box; public Shape Back; public Text Name; public Vector3 At; public string Text; public TagLook Look = (TagLook)(-1); public float Size; public bool Kept; }
        readonly RectTransform root; readonly Camera cam; readonly Dictionary<string, Tag> tags = new Dictionary<string, Tag>(); readonly List<string> gone = new List<string>();
        internal PartyTags(RectTransform on, Camera c) { root = Ui.Fill(on, "Tags"); root.SetAsFirstSibling(); cam = c; }
        /// <summary>现在写着什么，检查用。</summary>
        public string Say(string id) => tags.TryGetValue(id, out var t) ? t.Text : null; public int Count => tags.Count;

        internal void Begin() { foreach (var t in tags.Values) t.Kept = false; }
        internal void Put(string id, string text, Vector3 at, TagLook look, float size)
        {
            if (string.IsNullOrEmpty(text)) return; if (!tags.TryGetValue(id, out var t))
            {
                var b = Ui.Rect(root, 0, 0, 100, 36, back, 0, 7, "Tag_" + id); t = tags[id] = new Tag { Box = b.rectTransform, Back = b, Name = Ui.Label(b.transform, "", 0, 0, 100, 36, 24, FlowStyle.Cream, TextAnchor.MiddleCenter) }; t.Name.resizeTextForBestFit = false; t.Name.horizontalOverflow = HorizontalWrapMode.Overflow; t.Name.verticalOverflow = VerticalWrapMode.Overflow; t.Box.anchorMin = t.Box.anchorMax = t.Box.pivot = new Vector2(.5f, .5f);
                var r = t.Name.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            }
            t.Kept = true; t.At = at; t.Size = size; if (t.Text == text && t.Look == look) return; t.Text = text; t.Look = look; t.Name.text = text; t.Box.sizeDelta = new Vector2(Mathf.Max(t.Name.preferredWidth + 22, 45), 36); bool lit = look == TagLook.Active || look == TagLook.Win;
            t.Back.Paint(lit ? FlowStyle.Lamp : look == TagLook.Lose ? new Color(.42f, .14f, .12f, .92f) : back, FlowStyle.Ink); t.Back.SetVerticesDirty(); t.Name.color = lit ? FlowStyle.Ink : look == TagLook.Money ? FlowStyle.LampLight : FlowStyle.Cream;
        }
        internal void End() { gone.Clear(); foreach (var t in tags) if (!t.Value.Kept) gone.Add(t.Key); foreach (string id in gone) { Ui.Remove(tags[id].Box.gameObject); tags.Remove(id); } }
        internal void Step()
        {
            foreach (var t in tags.Values) { var v = cam.WorldToViewportPoint(t.At); bool on = v.z > .15f && v.x > -.1f && v.x < 1.1f && v.y > -.1f && v.y < 1.1f; if (t.Box.gameObject.activeSelf != on) t.Box.gameObject.SetActive(on); if (!on) continue; t.Box.anchorMin = t.Box.anchorMax = new Vector2(v.x, v.y); t.Box.anchoredPosition = Vector2.zero; t.Box.localScale = Vector3.one * (Mathf.Clamp(Near / v.z, .5f, 1.15f) * t.Size); }
        }
    }
}
