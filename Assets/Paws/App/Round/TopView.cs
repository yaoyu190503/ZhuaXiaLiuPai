using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 右上角的小画面：一台镜头从正上方往下拍桌子中央，看清最上面打出的是哪张牌，下面写着牌名和后面能接几。
    /// 谁打的牌都会转正，不用歪着头看。只在有新牌落下的两秒里拍，平时画面不动，不多费电脑。
    /// </summary>
    public sealed class TopView
    {
        // ---- 可调 ----
        /// <summary>小画面多大（设计像素），下面写字的地方多高。</summary>
        const float Width = 200, Height = 246, Caption = 62;
        /// <summary>镜头离桌面多高，竖着拍多大一块。米。飞过来的牌和手太高就拍不到，不会挡住。</summary>
        const float Above = .20f, Tall = .152f;
        /// <summary>新牌落下以后拍多久，多久转正。秒。</summary>
        const float Shooting = 2f, Turning = .22f;

        readonly Camera cam; readonly RenderTexture film; readonly RectTransform box; readonly Text name, next; readonly Transform pile; readonly RoundGame game; readonly float home; CardItem seen; float left, yaw; Vector3 off;
        /// <summary>现在拍着的是哪张，检查用。</summary>
        public CardItem Card => seen;
        public bool Shown => box.gameObject.activeInHierarchy;
        public RenderTexture Film => film;
        public Camera Lens => cam;
        /// <summary>这一帧在不在拍。</summary>
        public bool Filming { get; private set; }

        public TopView(RoundGame g, ITableView table, Transform seat, RectTransform canvas)
        {
            game = g; pile = table.PlayPile; home = yaw = seat.eulerAngles.y;
            film = new RenderTexture((int)(Width * 2), (int)(Height * 2), 16) { name = "TopView", antiAliasing = 4 };
            cam = new GameObject("TopCamera").AddComponent<Camera>(); cam.transform.SetParent(table.Root, false); cam.orthographic = true; cam.orthographicSize = Tall / 2; cam.nearClipPlane = .01f; cam.farClipPlane = Above + .05f; cam.targetTexture = film; cam.aspect = Width / Height; cam.depth = -20; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = FlowStyle.NightDeep; cam.enabled = false; Place();

            // 4 人桌右边那位的头正好在角落里，往左让开；5、6 人桌角落是空的
            var frame = Ui.Rect(canvas, 0, 0, Width + 16, Height + Caption + 16, FlowStyle.Cream, 0, 12, "TopView"); frame.Shadow = new Color(.04f, .03f, .06f, .7f); frame.ShadowOffset = new Vector2(5, -7); box = frame.rectTransform; box.anchorMin = box.anchorMax = box.pivot = Vector2.one; box.anchoredPosition = new Vector2(table.SeatCount <= 4 ? -236 : -20, -112);
            var pic = Ui.Box(box, "Film", 8, 8, Width, Height).gameObject.AddComponent<RawImage>(); pic.texture = film; pic.raycastTarget = false;
            name = Ui.Label(box, "", 8, Height + 8, Width, 36, 26, FlowStyle.Ink, TextAnchor.MiddleCenter); next = Ui.Label(box, "", 8, Height + 41, Width, 26, 18, FlowStyle.BrickDeep, TextAnchor.MiddleCenter); Refresh(0);
        }

        void Place() => cam.transform.SetPositionAndRotation(pile.position + off + Vector3.up * Above, Quaternion.Euler(90, yaw, 0));
        /// <summary>最上面那张牌落得偏了多少，镜头跟过去对正。还在半空飞的不追。</summary>
        Vector3 Aside() { if (pile.childCount == 0) return Vector3.zero; var v = pile.GetChild(pile.childCount - 1).position - pile.position; v.y = 0; return v.magnitude < .04f ? v : off; }
        /// <summary>最上面那张牌的顶边朝哪边。</summary>
        float Upright() { if (pile.childCount == 0) return home; var up = pile.GetChild(pile.childCount - 1).up; up.y = 0; return up.sqrMagnitude < .01f ? yaw : Quaternion.LookRotation(up).eulerAngles.y; }

        /// <summary>hide：警长正在抓人，先收起来，别挡住要指的那位。</summary>
        public void Refresh(float dt, bool hide = false)
        {
            var top = game.Table.Count > 0 ? game.Table[game.Table.Count - 1] : null; bool on = top != null && game.Phase >= RoundPhase.Play && !hide; if (box.gameObject.activeSelf != on) box.gameObject.SetActive(on);
            if (top != seen) { seen = top; left = Shooting; }
            if (on)
            {
                string say = top.Face.DisplayName, then = game.Phase == RoundPhase.Over ? "这一局打完了" : game.Bell.On ? "抢铃！按 空格" : game.Wanted; if (name.text != say) name.text = say; if (next.text != then) next.text = then;
                if (!film.IsCreated()) left = Shooting;   // 切换全屏时显卡会丢掉画面，重拍
            }
            // 收起来的时候不算拍过，再出来接着拍完，不会停在牌还没落好的那一下
            bool shoot = on && left > 0; Filming = shoot; if (on) left -= dt; if (shoot) { yaw = Mathf.LerpAngle(yaw, Upright(), 1 - Mathf.Exp(-dt * 3 / Turning)); off = Vector3.Lerp(off, Aside(), 1 - Mathf.Exp(-dt * 3 / Turning)); Place(); }
            if (Application.isPlaying && cam.enabled != shoot) cam.enabled = shoot;
        }
        /// <summary>截图时手动拍一张。</summary>
        public void Shoot() { yaw = Upright(); off = Aside(); Place(); cam.Render(); }
        public void Dispose() { if (cam != null) cam.targetTexture = null; film.Release(); if (Application.isPlaying) Object.Destroy(film); else Object.DestroyImmediate(film); }
    }
}
