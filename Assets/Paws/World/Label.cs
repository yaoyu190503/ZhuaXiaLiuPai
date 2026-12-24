using UnityEngine;
using UnityEngine.UI;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>贴在物体表面的字。用世界画布，会被前面的手和牌正常挡住；太长的名字自动缩小，再长就分两行。</summary>
    static class Label
    {
        /// <summary>out 是字面朝外的方向，up 是字的上方，都在 parent 的局部空间。</summary>
        public static Text Put(string name, Transform parent, Vector3 pos, Vector3 outward, Vector3 up, float width, float height, Color color, string text, bool bold = true)
        {
            const float Px = 100f; var t = Prim.Node(name, parent, pos, Quaternion.LookRotation(-outward, up)); var c = t.gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.WorldSpace;
            var r = (RectTransform)c.transform; r.localPosition = pos; r.localRotation = Quaternion.LookRotation(-outward, up); r.localScale = Vector3.one * (height / Px); r.sizeDelta = new Vector2(width / height * Px, Px);
            var x = new GameObject("Text").AddComponent<Text>(); var xr = x.rectTransform; xr.SetParent(r, false); xr.anchorMin = Vector2.zero; xr.anchorMax = Vector2.one; xr.offsetMin = xr.offsetMax = Vector2.zero;
            x.font = bold ? PawsFont.Bold : PawsFont.Regular; x.alignment = TextAnchor.MiddleCenter; x.color = color; x.raycastTarget = false; x.supportRichText = false;
            x.horizontalOverflow = HorizontalWrapMode.Overflow; x.verticalOverflow = VerticalWrapMode.Overflow; Write(x, text); return x;
        }
        public static void Write(Text x, string text)
        {
            const int Size = 68, Twin = 42; x.text = text; x.fontSize = Size; x.lineSpacing = .8f; float room = ((RectTransform)x.transform.parent).sizeDelta.x, need = x.preferredWidth; if (need <= room) return;
            if (need > room * 1.35f && text.Length > 3) { int half = (text.Length + 1) / 2; x.text = text.Substring(0, half) + "\n" + text.Substring(half); x.fontSize = Twin; need = x.preferredWidth; if (need > room) x.fontSize = Mathf.FloorToInt(Twin * room / need); }
            else x.fontSize = Mathf.FloorToInt(Size * room / need);
        }
    }
}
