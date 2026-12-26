using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>
    /// 左上角的积分板：房间里每个人现在还有多少筹码，多的在上面。大堂、二十一点、爪下留牌和接进来的小游戏都看得到，数一变马上跟着变，
    /// 那一行亮几秒，写着加了多少、少了多少。推上桌的注还没输，也算在里面，分出输赢才变。
    /// 电脑的输赢由酒店出，不列。有页面打开时让开。
    /// </summary>
    public sealed class ScoreBoard
    {
        // ---- 可调 ----
        const float W = 268, Top = 34, Row = 40, Pad = 6, DeltaSeconds = 5, Fade = .6f;
        sealed class Purse { public int Chips, Delta; public float Left; public CanvasGroup Tag; }

        readonly FlowApp app; readonly Shape card; readonly RectTransform box; readonly Dictionary<int, Purse> purses = new Dictionary<int, Purse>(); string shown;
        public bool Showing => box.gameObject.activeSelf;
        /// <summary>从上到下每一行：谁、多少，检查用。</summary>
        public readonly List<(int Peer, int Chips, int Delta)> Rows = new List<(int, int, int)>();

        public ScoreBoard(FlowApp a)
        {
            app = a; card = Ui.Rect(a.TopLayer, 0, 0, W, Top, new Color(.08f, .07f, .11f, .86f), 0, 7, "ScoreBoard"); box = card.rectTransform; box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, 1); box.anchoredPosition = new Vector2(20, -56); box.gameObject.SetActive(false);
        }

        public void Tick(float dt)
        {
            var r = app.Rooms.Room; if (r == null) purses.Clear(); else Watch(r, dt); bool on = r != null && app.Inside && app.Page == null; if (Showing != on) box.gameObject.SetActive(on); if (!on) { shown = null; return; }
            string key = Lang.Now + GameSettings.Current.TextSize; foreach (var p in r.Players) key += "|" + p.Peer + r.DisplayName(p) + p.AnimalId + p.Look.Key + purses[p.Peer].Chips + "," + p.Debt + "," + purses[p.Peer].Delta; if (key != shown) { shown = key; Draw(r); }
            foreach (var p in purses.Values) if (p.Tag != null) p.Tag.alpha = Mathf.Clamp01(p.Left / Fade);
        }

        /// <summary>记下每个人的数，变了就亮一会儿变了多少。看不见的时候也记着，免得关上页面才一起跳。</summary>
        void Watch(RoomState r, float dt)
        {
            foreach (int gone in purses.Keys.Where(k => r.Players.All(p => p.Peer != k)).ToList()) purses.Remove(gone);
            foreach (var p in r.Players)
            {
                int has = p.Chips + (app.Rooms.Twenty?.OnTable(p.Peer) ?? 0) + (app.Rooms.Party?.OnTable(p.Peer) ?? 0); if (!purses.TryGetValue(p.Peer, out var u)) { purses[p.Peer] = new Purse { Chips = has }; continue; }
                if (u.Chips != has) { u.Delta = has - u.Chips; u.Chips = has; u.Left = DeltaSeconds; } else if (u.Left > 0 && (u.Left -= dt) <= 0) { u.Left = 0; u.Delta = 0; }
            }
        }

        void Draw(RoomState r)
        {
            Ui.Clear(box); Rows.Clear(); var l = r.Players.OrderByDescending(p => purses[p.Peer].Chips).ThenBy(p => p.Seat).ToList(); box.sizeDelta = new Vector2(W, Top + l.Count * Row + Pad); card.SetVerticesDirty();
            Ui.Label(box, Lang.T("积分板"), 12, 2, 130, 30, 18, FlowStyle.LampLight); Ui.Label(box, Lang.T("筹码"), 120, 2, W - 132, 30, 16, FlowStyle.CreamDim, TextAnchor.MiddleRight, false);
            for (int i = 0; i < l.Count; i++)
            {
                var p = l[i]; var u = purses[p.Peer]; float y = Top + i * Row; bool owes = p.Debt > 0, moved = u.Delta != 0; Rows.Add((p.Peer, u.Chips, u.Delta)); if (p.IsLocal) Ui.Rect(box, 4, y + 1, W - 8, Row - 2, FlowStyle.LampDeep, 0, 6, "Mine"); var ink = p.IsLocal ? FlowStyle.Ink : FlowStyle.Cream;
                Write(box, r, p, u.Chips, y, owes, 0, ink, p.IsLocal ? FlowStyle.Ink : FlowStyle.LampLight); u.Tag = null; if (!moved) continue;
                var t = Ui.Rect(box, 4, y + 1, W - 8, Row - 2, u.Delta > 0 ? FlowStyle.Green : FlowStyle.BrickDeep, p.IsLocal ? 3 : 0, 6, "Delta"); t.Line = FlowStyle.Lamp; u.Tag = t.gameObject.AddComponent<CanvasGroup>(); u.Tag.blocksRaycasts = false; Write(t.transform, r, p, u.Chips, -1, owes, u.Delta, FlowStyle.Cream, FlowStyle.LampLight, -4);   // 盖在这一行上面，过几秒淡掉
            }
        }
        /// <summary>一行：脸、名字、欠多少、还有多少、刚变了多少。</summary>
        static void Write(Transform on, RoomState r, SeatPlayer p, int has, float y, bool owes, int delta, Color ink, Color money, float x = 0)
        {
            var face = Ui.Box(on, "Face", x + 9, y + 4, 32, 32); face.gameObject.AddComponent<RectMask2D>(); AnimalPortrait.Draw(face, AnimalCatalog.Find(p.AnimalId), 0, 0, 32, false, p.Look);
            Ui.Label(on, r.DisplayName(p), x + 48, y + (owes ? 1 : 4), 122, owes ? 23 : 32, 19, ink); if (owes) Ui.Label(on, Lang.F("欠 {0}", Chips.Say(p.Debt)), x + 48, y + 20, 122, 18, 14, ink, TextAnchor.MiddleLeft, false);
            Ui.Label(on, Chips.Say(has), x + 172, y + (delta != 0 ? 0 : 3), W - 184, delta != 0 ? 24 : 34, delta != 0 ? 20 : 23, money, TextAnchor.MiddleRight); if (delta != 0) Ui.Label(on, Chips.Net(delta), x + 152, y + 20, W - 164, 19, 17, FlowStyle.Cream, TextAnchor.MiddleRight);
        }
    }
}
