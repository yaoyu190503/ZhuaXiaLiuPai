using UnityEngine;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>
    /// 主菜单换动物时的翻牌：前面一张是你，背后左右各一张牌背。
    /// 往右换：右后那张翻过来到前面，变成新动物；原来那张翻成牌背，退到左后；左后那张从底下滑到右后，一直是三张。往左换就反过来。
    /// </summary>
    public sealed class CardTurn
    {
        // ---- 可调 ----
        const float Seconds = .46f;                       // 翻一次多久
        const float Aside = 78;                           // 翻的时候两张牌往两边让开多少，像从侧面绕过去
        /// <summary>截图时打开：不在运行也摆出翻到一半的样子。</summary>
        public static bool Always;

        readonly RectTransform front, left, right, back; readonly Vector2 small; RectTransform ghost, ghostBack; Texture photo; float t = 1; int dir; Vector2 home, leftAt, rightAt; float leftTilt, rightTilt;
        public bool Turning => ghost != null;

        /// <summary>三张牌要放在同一个父物体下，front 是最外面那层牌框。</summary>
        public CardTurn(RectTransform frontCard, RectTransform leftBack, RectTransform rightBack)
        {
            front = frontCard; left = leftBack; right = rightBack; home = front.anchoredPosition; leftAt = left.anchoredPosition; rightAt = right.anchoredPosition; leftTilt = Mathf.DeltaAngle(0, left.localEulerAngles.z); rightTilt = Mathf.DeltaAngle(0, right.localEulerAngles.z);
            small = new Vector2(left.sizeDelta.x / front.sizeDelta.x, left.sizeDelta.y / front.sizeDelta.y); back = Cover(front); back.gameObject.SetActive(false);
        }
        static RectTransform Cover(RectTransform card)
        {
            float w = card.sizeDelta.x, h = card.sizeDelta.y, own = w * 740f / 510f; var b = Ui.CardBack(card, 0, (h - own) / 2, w, 0); b.localScale = new Vector3(1, h / own, 1); b.name = "Turned"; return b;
        }

        /// <summary>在换成新动物之前叫：先给现在这张拍个照，好让它翻走。step 大于 0 是往右换。</summary>
        public void Begin(int step, AnimalPreview now)
        {
            Finish(); if (!Always && (!Application.isPlaying || GameSettings.Current.ReduceShake)) return; dir = step > 0 ? 1 : -1; t = 0;
            ghost = Object.Instantiate(front, front.parent); ghost.name = "Leaving"; foreach (var d in ghost.GetComponentsInChildren<DragPad>(true)) Ui.Remove(d.gameObject); photo = now.Photo(); foreach (var r in ghost.GetComponentsInChildren<RawImage>(true)) if (r.name == "Image") r.texture = photo;
            ghostBack = (RectTransform)ghost.Find("Turned"); Pose(0);
        }
        public void Tick(float dt) { if (ghost == null) return; t += dt / Seconds; if (t >= 1) Finish(); else Pose(t); }
        /// <summary>马上翻完。</summary>
        public void Finish()
        {
            if (ghost == null) return; Ui.Remove(ghost.gameObject); ghost = ghostBack = null; if (photo is RenderTexture r) { r.Release(); if (Application.isPlaying) Object.Destroy(r); else Object.DestroyImmediate(r); } photo = null; t = 1; back.gameObject.SetActive(false);
            Put(front, home, 0, Vector2.one); Put(left, leftAt, leftTilt, Vector2.one); Put(right, rightAt, rightTilt, Vector2.one); left.gameObject.SetActive(true); right.gameObject.SetActive(true); right.SetAsFirstSibling(); left.SetAsFirstSibling(); front.SetAsLastSibling();
        }

        static void Put(RectTransform r, Vector2 at, float tilt, Vector2 scale) { r.anchoredPosition = at; r.localRotation = Quaternion.Euler(0, 0, tilt); r.localScale = new Vector3(scale.x, scale.y, 1); }
        /// <summary>翻到几成，0 到 1。</summary>
        public void Pose(float at)
        {
            if (ghost == null) return; float u = at * at * (3 - 2 * at), side = Mathf.Sin(u * Mathf.PI) * Aside, thin = Mathf.Max(.02f, Mathf.Abs(Mathf.Cos(u * Mathf.PI))); bool half = u > .5f;
            var from = dir > 0 ? right : left; var to = dir > 0 ? left : right; Vector2 fromAt = dir > 0 ? rightAt : leftAt, toAt = dir > 0 ? leftAt : rightAt; float fromTilt = dir > 0 ? rightTilt : leftTilt, toTilt = dir > 0 ? leftTilt : rightTilt;
            from.gameObject.SetActive(false); Put(to, Vector2.Lerp(toAt, fromAt, u), Mathf.Lerp(toTilt, fromTilt, u), Vector2.one);   // 底下那张滑过去补位
            Vector2 come = Vector2.Lerp(small, Vector2.one, u), go = Vector2.Lerp(Vector2.one, small, u); come.x *= thin; go.x *= thin;
            Put(front, Vector2.Lerp(fromAt, home, u) + Vector2.right * (dir * side), Mathf.Lerp(fromTilt, 0, u), come); back.gameObject.SetActive(!half);
            Put(ghost, Vector2.Lerp(home, toAt, u) - Vector2.right * (dir * side), Mathf.Lerp(0, toTilt, u), go); ghostBack.gameObject.SetActive(half);
            to.SetAsLastSibling(); if (half) { ghost.SetAsLastSibling(); front.SetAsLastSibling(); } else { front.SetAsLastSibling(); ghost.SetAsLastSibling(); }
        }
    }
}
