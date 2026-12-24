using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>一位玩家全部牌的位置：牌扇、夹在手里、飞行中、桌上。每张牌从头到尾是同一个物体。</summary>
    public sealed class FanView
    {
        sealed class Item { public CardItem Card; public Transform T; public float Angle, Lift; public bool Placed; public Pose From, Pile; public Vector3 Small; public float Fly = -1, Wait, Come = 1, Dim, Flash = 99; public Renderer Skin; public Material[] Own, Public; public GameObject Label, Seal; }

        readonly HandsModel model; readonly ICharacterRig rig; readonly Transform pile, deck, root; readonly bool local;
        readonly Dictionary<int, Item> items = new Dictionary<int, Item>();
        int generation, revision = -1; readonly Dictionary<int, Pose> coming = new Dictionary<int, Pose>(); Item raised; Vector3 raisedPos;
        /// <summary>鼠标指着的牌，0 表示没有。</summary>
        public int Hover;
        public Transform Root => root;
        /// <summary>牌扇往右（动物自己的右手）靠多少米，负数往左。</summary>
        public float Lean;
        /// <summary>整副牌扇往自己怀里收多少米。</summary>
        public readonly float TuckIn;
        /// <summary>双手都离开时牌扇收拢（0–1）。手回到位以后才重新展开，这样小臂不会扫过外侧的牌。</summary>
        public float Gather;
        /// <summary>轮到本人时，哪些牌能打：能打的抬高一点，不能打的压暗。null 是都照常。</summary>
        public System.Func<CardItem, bool> Fits;
        /// <summary>还没发牌：手牌先留在牌堆上，不画出来。</summary>
        public bool Undealt { get; private set; }
        MaterialPropertyBlock shade; static readonly int baseColor = Shader.PropertyToID("_BaseColor");

        public FanView(HandsModel m, HandsSetup setup, Transform parent)
        {
            model = m; rig = setup.Rig; local = setup.IsLocal; pile = setup.Table.PlayPile; deck = setup.DrawPile != null ? setup.DrawPile : pile; root = Prim.Node("Fan", parent);
            foreach (var c in setup.Cards) Add(c);
            generation = m.Generation; TuckIn = !local && setup.Table.SeatCount >= 6 ? HandsTuning.FanTuckIn : 0;
        }

        Item Add(CardItem c)
        {
            var i = items[c.Id] = new Item { Card = c, T = CardLook.Make(c, local, root) }; i.Skin = i.T.GetComponent<Renderer>(); i.Own = i.Skin.sharedMaterials; i.Public = new[] { i.Own[1], i.Own[1], i.Own[2] }; var label = i.T.Find("Label"); i.Label = label != null ? label.gameObject : null; return i;
        }
        /// <summary>
        /// 这张牌的样子，没有就现做一张。联机时窗口卡一下，“摸到”和“打出”可能在同一帧里一起到，牌扇根本没见过它；
        /// 重洗以后编号会重发，同一个号可能已经是另一张牌了。
        /// </summary>
        Item Of(CardItem c) { if (items.TryGetValue(c.Id, out var i)) { if (i.Card == c) return i; Toss(c.Id); } return Add(c); }
        void Toss(int id) { var t = items[id].T; t.gameObject.SetActive(false); t.SetParent(null, false); Kill(t.gameObject); items.Remove(id); }
        /// <summary>手里多了一张新摸的牌：先停在牌堆上，再飞过来。</summary>
        void Welcome(CardItem c) { var i = Add(c); i.Come = 0; i.Wait = model.Rule != null && !model.Frozen ? HandsTuning.DrawWaitTurn : HandsTuning.DrawWait; i.From = new Pose(deck.position, Quaternion.LookRotation(Vector3.up, deck.forward)); if (coming.TryGetValue(c.Id, out var from)) { coming.Remove(c.Id); i.From = from; i.Wait = HandsTuning.TakeWait; } }
        /// <summary>这张牌在哪里。没见过就当在牌扇中间。</summary>
        public Pose WhereIs(int id) => items.TryGetValue(id, out var i) ? new Pose(i.T.position, i.T.rotation) : new Pose(root.position, root.rotation);
        /// <summary>抽牌：这张从别人手里飞过来，不是从牌堆来。</summary>
        public void Expect(int id, Pose from) { if (items.TryGetValue(id, out var i) && i.Fly < 0 && i.Come < 1) { i.Come = 0; i.From = from; i.Wait = HandsTuning.TakeWait; } else coming[id] = from; }
        /// <summary>被别人抽走的牌，不再归自己。</summary>
        void Part()
        {
            if (revision == model.Revision) return; revision = model.Revision; List<int> gone = null; foreach (var i in items.Values) if (i.Fly < 0 && !model.Has(i.Card)) (gone ??= new List<int>()).Add(i.Card.Id); if (gone != null) foreach (int id in gone) Toss(id);
        }
        /// <summary>盖过章的私账，牌面上看得到章。</summary>
        static void Stamp(Item i) { if (i.Seal == null) { if (i.Card.Stamped) i.Seal = CardLook.Seal(i.T); } else if (i.Seal.activeSelf != i.Card.Stamped) i.Seal.SetActive(i.Card.Stamped); }
        /// <summary>开局先不发牌。</summary>
        public void HoldBack() { Undealt = true; foreach (var i in items.Values) i.Come = 0; }
        /// <summary>发牌：第 n 张等 first + n × each 秒，从牌堆飞过来。</summary>
        public void Deal(float first, float each)
        {
            Undealt = false; int n = 0; foreach (var c in model.Hand) { var i = Of(c); i.Come = 0; i.Wait = first + each * n++; i.From = new Pose(deck.position, Quaternion.LookRotation(Vector3.up, deck.forward)); }
        }

        /// <summary>打出去的牌被收回去重洗了，不再归自己。</summary>
        void Drop()
        {
            bool Mine(CardItem c) { foreach (var x in model.Played) if (x == c) return true; return false; }
            List<int> gone = null; foreach (var i in items.Values) if (i.Fly >= 1 && !Mine(i.Card)) (gone ??= new List<int>()).Add(i.Card.Id);
            if (gone != null) foreach (int id in gone) Toss(id);
        }
        /// <summary>重新发牌后，还给牌堆的那几张不再归自己。</summary>
        void Forget() { var mine = new HashSet<int>(); foreach (var g in new[] { model.Hand, model.Hidden, model.Played }) foreach (var c in g) mine.Add(c.Id); foreach (int id in new List<int>(items.Keys)) if (!mine.Contains(id)) { items[id].T.gameObject.SetActive(false); Kill(items[id].T.gameObject); items.Remove(id); } }

        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        static float To(float x, float y, float step) => Mathf.MoveTowards(x, y, step);

        /// <summary>牌扇整体放好，再排每张牌在扇子里的位置。夹在手里的牌随后由 Attach 改到手上。</summary>
        public void Arrange(float dt)
        {
            if (generation != model.Generation) { generation = model.Generation; foreach (var i in items.Values) { i.T.SetParent(root, false); i.T.localScale = Vector3.one; i.Fly = -1; i.Come = 1; i.Placed = false; } Forget(); }
            foreach (var c in model.Hand) if (items.TryGetValue(c.Id, out var back) && back.Card == c && back.Fly >= 0) { back.T.SetParent(root, false); back.T.localScale = Vector3.one; back.Fly = -1; back.Come = 1; back.Placed = false; }   // 联机：以为打出去了，房主说没打成，牌回到手里
            Drop(); Part(); foreach (var c in model.Hand) if (!items.TryGetValue(c.Id, out var known) || known.Card != c) { if (known != null) Toss(c.Id); Welcome(c); }
            float p = Ease(model.Pocket); Transform fan = rig.Anchor(RigAnchor.Fan), pocket = rig.Anchor(RigAnchor.ChestPocket);
            root.position = Vector3.Lerp(fan.position + rig.Root.right * Lean - rig.Root.forward * TuckIn, pocket.position, p) + rig.Root.TransformDirection(0, -.02f, .05f) * (4 * p * (1 - p)); root.rotation = rig.Root.rotation * Quaternion.Euler(Mathf.Lerp(HandsTuning.FanTilt, 3f, p), 0, 0);
            var hand = model.Hand; float spread = Mathf.Lerp(1, HandsTuning.PocketSpread, Mathf.Max(p, Ease(Gather))), R = HandsTuning.FanRadius, open = Mathf.Min(HandsTuning.FanStep, HandsTuning.FanSpan / Mathf.Max(1, hand.Count - 1)), tight = open / HandsTuning.FanStep;
            foreach (var i in items.Values) i.T.gameObject.SetActive(i.Fly >= 0);
            for (int n = 0; n < hand.Count; n++)
            {
                var i = items[hand[n].Id]; float angle = (n - (hand.Count - 1) / 2f) * open, lift = !local ? 0 : model.Selected == i.Card ? HandsTuning.SelectLift : (Hover == i.Card.Id ? HandsTuning.HoverLift : 0) + (Fits != null && Fits(i.Card) ? HandsTuning.FitLift : 0);
                if (!i.Placed) { i.Angle = angle; i.Lift = lift; i.Placed = true; }
                i.Angle = To(i.Angle, angle, HandsTuning.FanStep * dt / .16f); i.Lift = To(i.Lift, lift, HandsTuning.SelectLift * dt / HandsTuning.LiftSeconds);
                i.T.gameObject.SetActive(!Undealt); if (local) Stamp(i); if (local) Shade(i, Fits != null && !Fits(i.Card) ? 1 : 0, dt); Place(i, (n - (hand.Count - 1) / 2f) * tight * Mathf.Lerp(1, HandsTuning.PocketGap, p), spread, R, i.Lift); if (i.Come < 1 && !Undealt) Fetch(i, dt); if (i.Flash < HandsTuning.FlashSeconds) Rise(i, dt);
                if (model.Selected == i.Card) { raised = i; raisedPos = i.T.localPosition; }
            }
            if (model.Selected == null) raised = null;
            foreach (var c in model.Played) { var i = Of(c); if (i.Fly < 0) Throw(i); }
            foreach (var i in items.Values) if (i.Fly >= 0) Land(i, dt);
        }
        static void Place(Item i, float order, float spread, float R, float lift)
        {
            float a = i.Angle * spread, r = R + lift; i.T.localPosition = new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r - R, -order * HandsTuning.FanGap); i.T.localRotation = Quaternion.Euler(0, 0, -a * Mathf.Rad2Deg);
        }

        /// <summary>不能打的牌压暗。</summary>
        void Shade(Item i, float to, float dt)
        {
            if (i.Dim == to) return; i.Dim = To(i.Dim, to, dt / .15f); shade ??= new MaterialPropertyBlock(); shade.SetColor(baseColor, Color.Lerp(Color.white, HandsTuning.DimColor, i.Dim)); i.Skin.SetPropertyBlock(i.Dim > 0 ? shade : null);
        }

        /// <summary>新摸的牌飞过来：牌背朝天，到了自己跟前才立起来，越过爪尖，再从上往下滑进牌扇。这样别人看不到牌面，也不穿过托牌的手。</summary>
        void Fetch(Item i, float dt)
        {
            if (i.Wait > 0) i.Wait -= dt; else i.Come = Mathf.Min(1, i.Come + dt / HandsTuning.DrawSeconds);
            float t = i.Come, go = Ease(t / HandsTuning.DrawOver), w = Ease((t - HandsTuning.DrawTurnFrom) / (HandsTuning.DrawOver - HandsTuning.DrawTurnFrom)); Vector3 slot = i.T.position, over = slot + i.T.up * HandsTuning.DrawAbove - i.T.forward * HandsTuning.DrawNear, p = Vector3.Lerp(i.From.position, over, go);
            p.y = Mathf.Lerp(i.From.position.y, over.y, 1 - (1 - go) * (1 - go));   // 先升高再过来
            var flat = Quaternion.Slerp(i.From.rotation, rig.Root.rotation * Quaternion.Euler(-90, 0, 0), Ease(t / HandsTuning.DrawTurnFrom));   // 只在水平面里转，牌背一直朝上
            i.T.SetPositionAndRotation(Vector3.Lerp(p, slot, Ease((t - HandsTuning.DrawDrop) / (1 - HandsTuning.DrawDrop))), Quaternion.Slerp(flat, root.rotation, w) * Quaternion.Slerp(Quaternion.identity, i.T.localRotation, w));
        }

        /// <summary>藏牌被抓：那张牌从牌扇里抽出来停一下，再插回去，大家都看得到它回到了手里。别人看到的还是牌背。</summary>
        public void Flash(int id) { if (items.TryGetValue(id, out var i) && i.Fly < 0) i.Flash = -HandsTuning.FlashWait; }
        void Rise(Item i, float dt) { i.Flash += dt; float t = i.Flash; i.T.position += i.T.up * (HandsTuning.FlashLift * Ease(t / .20f) * (1 - Ease((t - HandsTuning.FlashSeconds + .35f) / .35f))); }

        public Pose PoseOf(CardItem c) { var t = Of(c).T; return new Pose(t.position, t.rotation); }
        /// <summary>把一张牌从原来的位置移向 to，w=1 完全到位。</summary>
        public void Attach(CardItem c, Pose to, float w) { var t = Of(c).T; t.SetPositionAndRotation(Vector3.Lerp(t.position, to.position, w), Quaternion.Slerp(t.rotation, to.rotation, w)); }

        /// <summary>打出的牌放在立着的牌架上：每张都正着，放大到架子的大小。没有架子时平放在桌子中央，朝着打牌的人。</summary>
        bool OnStand => pile.localScale.x > 1.01f;
        /// <summary>打出：从现在的位置飞到弃牌堆，落下时翻成正面朝外。</summary>
        void Throw(Item i)
        {
            var c = i.Card; if (!local) { CardLook.Reveal(i.T, c); i.Own = i.Skin.sharedMaterials; }   // 别人的牌打出来才露出牌面
            i.Dim = 0; i.Skin.SetPropertyBlock(null); i.Come = 1; i.T.SetParent(pile, true); i.Small = i.T.localScale; i.T.gameObject.SetActive(true); i.From = new Pose(i.T.position, i.T.rotation); i.Fly = 0;
            var from = OnStand ? pile : rig.Seat(); var fwd = Quaternion.AngleAxis(((c.Id * 37 % 31) - 15) * (OnStand ? .22f : 1), pile.up) * from.forward;
            i.Pile = new Pose(pile.position + from.right * ((c.Id * 13 % 9 - 4) * (OnStand ? .0012f : .004f)), Quaternion.LookRotation(-pile.up, fwd));
        }
        void Land(Item i, float dt)
        {
            Stamp(i);
            i.Fly = Mathf.Min(1, i.Fly + dt / HandsTuning.FlySeconds); float t = Mathf.Pow(i.Fly, HandsTuning.SlamPower), thick = Mathf.Min(HandsTuning.PileStep * pile.localScale.x, HandsTuning.PileMax / Mathf.Max(1, pile.childCount));   // 越落越快，像甩到桌上；弃牌多了就压实一点，不会堆得太高
            i.T.SetPositionAndRotation(Vector3.Lerp(i.From.position, i.Pile.position + pile.up * (thick * (i.T.GetSiblingIndex() + 1)), t) + Vector3.up * (.10f * 4 * t * (1 - t)), Quaternion.Slerp(i.From.rotation, i.Pile.rotation, Ease(i.Fly * 1.15f))); i.T.localScale = Vector3.Lerp(i.Small, Vector3.one, t);
        }

        /// <summary>鼠标射线指着牌扇里的哪张牌。上面的牌优先。</summary>
        public CardItem Hit(Ray ray)
        {
            for (int n = model.Hand.Count - 1; n >= 0; n--)
            {
                if (!items.TryGetValue(model.Hand[n].Id, out var item)) continue;   // 刚摸到，还没摆出来
                var t = item.T; Vector3 o = t.InverseTransformPoint(ray.origin), d = t.InverseTransformDirection(ray.direction); if (Mathf.Abs(d.z) < 1e-5f) continue; float k = -o.z / d.z; if (k <= 0) continue;
                var p = o + d * k; if (Mathf.Abs(p.x) <= SeatMetrics.CardWidth / 2 && Mathf.Abs(p.y) <= SeatMetrics.CardHeight / 2) return model.Hand[n];
            }
            return null;
        }

        /// <summary>
        /// 换成别人眼里的样子：没打出去的牌两面都是牌背，选中的牌也不抬高。
        /// 联机时别人的机器上本来就没有牌面，这里只在“从对座看自己”时临时切换。
        /// </summary>
        public void ShowPublic(bool on)
        {
            foreach (var i in items.Values) { bool cover = on && i.Fly < 0; i.Skin.sharedMaterials = cover ? i.Public : i.Own; if (i.Label != null) i.Label.SetActive(!cover); if (i.Seal != null) i.Seal.SetActive(!cover && i.Card.Stamped); }
            if (raised == null || raised.Fly >= 0 || model.Carrying.HasValue || model.Dragging || model.Flight != null) return;
            raised.T.localPosition = on ? raisedPos - raised.T.localRotation * Vector3.up * raised.Lift : raisedPos;
        }
        /// <summary>还在飞或已经在桌上的牌，换人数或离开时要一起清掉。</summary>
        public void Clear() { foreach (var i in items.Values) if (i.T != null) Kill(i.T.gameObject); }
        public static void Kill(Object o) { if (o == null) return; if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
    }
}
