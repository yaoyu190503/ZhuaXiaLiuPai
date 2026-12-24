using UnityEngine;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>桌上的牌堆：一叠背面朝上的牌，摸走一张就矮一点。放在桌铃旁边的空位。</summary>
    public sealed class DrawPileView : MonoBehaviour
    {
        // ---- 可调 ----
        /// <summary>斜着放多少度。位置在 SeatMetrics.DrawPile。</summary>
        const float Turn = 14f;
        /// <summary>每张看上去多厚；几张算一沓，沓和沓之间稍微错开。</summary>
        const float PerCard = .0006f; const int Bunch = 9;

        DrawPile pile; Transform stack; int shown = -1;
        /// <summary>最上面那张牌的位置，摸牌从这里飞出去。</summary>
        public Transform Top { get; private set; }

        public static DrawPileView Create(Transform table, DrawPile p)
        {
            var g = Prim.Node("DrawPile", table, SeatMetrics.DrawPile, Quaternion.Euler(0, Turn, 0)); var v = g.gameObject.AddComponent<DrawPileView>(); v.pile = p; v.stack = Prim.Node("Stack", g); v.Top = Prim.Node("Top", g); v.Refresh(); return v;
        }

        void LateUpdate() => Refresh();
        public void Refresh()
        {
            if (shown == pile.Count) return; shown = pile.Count; Top.localPosition = Vector3.up * (PerCard * (shown + 1));
            for (int i = 0; i * Bunch < Mathf.Max(shown, stack.childCount * Bunch); i++)
            {
                int n = Mathf.Clamp(shown - i * Bunch, 0, Bunch); var t = i < stack.childCount ? stack.GetChild(i) : CardLook.Make(null, false, stack); t.gameObject.SetActive(n > 0); if (n == 0) continue; float h = n * PerCard;
                t.localPosition = new Vector3((i * 5 % 7 - 3) * .0004f, i * Bunch * PerCard + h / 2, (i * 3 % 7 - 3) * .0004f); t.localRotation = Quaternion.Euler(0, (i * 4 % 7 - 3) * .7f, 0) * Quaternion.LookRotation(Vector3.up, Vector3.forward); t.localScale = new Vector3(1, 1, h / SeatMetrics.CardThickness);
            }
        }
    }
}
