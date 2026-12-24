using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Paws.Core;
using Paws.Shared;

namespace Paws.Flow
{
    /// <summary>
    /// 动物的 3D 预览：在远处搭一个小摄影棚，用单独的层和相机拍到贴图上，再贴进界面。
    /// 会慢慢转身、看看四周，也可以拖着转。换动物或打扮时先在后台算，算好再换，画面不卡。用完必须 Dispose，相机、灯、模型和贴图一起收走；挂在 Page.Preview 上会自动收。
    /// 头形还没做好的动物，画 2D 头像并标“还在做”。
    /// </summary>
    public sealed class AnimalPreview
    {
        // ---- 可调的数值 ----
        const int Layer = 30;                                             // 只有预览相机看得见的层
        static readonly Vector3 Studio = new Vector3(0, -400, 0);         // 离牌桌远远的，灯光互不影响
        const float CamDistance = 2.3f, CamHeight = 1.18f, Fov = 20.5f;     // 镜头，单位米和度
        const float LookHeight = 1.095f;                                  // 镜头对准的高度，大约在下巴
        const float NearFov = 14.4f, NearHeight = 1.27f, NearLook = 1.212f, ZoomSeconds = .35f; // 凑近看脸时的镜头，帽子和领结都在画面里
        static readonly Vector3 HandRest = new Vector3(.115f, .775f, .27f); // 右手搭着的位置，左手对称；界面上的木条正好当桌沿
        const float CoverAfter = .10f;                                    // 换动物时，等这么久还没备好就先摆 2D 头像
        const float SwingAngle = 26f, SwingSeconds = 9f;                  // 自动转身：左右最多多少度，一个来回多少秒
        const float DragDegrees = 0.45f, HoldSeconds = 2.2f, EaseSeconds = 0.9f; // 拖 1 像素转多少度；松手停多久；多久转回正面

        readonly RectTransform slot; readonly Color back; readonly RawImage image; GameObject stage; Transform seat; Camera cam; RenderTexture rt; ICharacterRig rig;
        float yaw, vel, clock, hold, zoom; bool dragging, close;
        public string AnimalId { get; private set; }
        public float Yaw => yaw;

        public AnimalPreview(Transform parent, float x, float y, float w, float h, Color background)
        {
            back = background; slot = Ui.Box(parent, "PreviewSlot", x, y, w, h); image = Ui.Fill(slot, "Image").gameObject.AddComponent<RawImage>(); image.raycastTarget = false;
            var pad = Ui.Fill(slot, "DragPad").gameObject; pad.AddComponent<HitArea>(); pad.AddComponent<DragPad>().Owner = this;
        }

        ITalker mouth; bool talks;
        /// <summary>自己对着麦克风说话时，预览里的嘴跟着动。语音关着就没有反应，也不会去开麦克风。</summary>
        public bool Talks { get => talks; set { talks = value; PawsFactories.Voice?.Want(this, value); } }

        AnimalRecord want, making; AnimalLook wantLook, makingLook; Task job;
        /// <summary>正在后台算新的样子。</summary>
        public bool Working => job != null;
        /// <summary>look 是自定义的打扮，不填就是动物本来的样子。</summary>
        public void Show(AnimalRecord a, AnimalLook look = null)
        {
            bool turn = AnimalId != a.Id; AnimalId = a.Id; look = AnimalLook.Clean(look); Uncover(); image.enabled = a.ModelReady;
            if (!a.ModelReady)
            {
                ClearRig(); want = null;
                float w = slot.sizeDelta.x, h = slot.sizeDelta.y, s = Mathf.Min(w, h) * .86f; var flat = Ui.Fill(slot, "Flat"); AnimalPortrait.Draw(flat, a, (w - s) / 2, h - s * 1.12f + 4, s, true);
                var tag = Ui.Rect(flat, w - 132, 14, 116, 40, FlowStyle.Ink, 0, 6); Ui.Label(tag.transform, Lang.T("还在做"), 0, 0, 116, 40, 22, FlowStyle.Cream, TextAnchor.MiddleCenter); return;
            }
            if (stage == null) BuildStage(); if (turn) { yaw = -SwingAngle * .7f; vel = 0; clock = SwingSeconds * .62f; hold = 0; }
            want = a; wantLook = look; if (Application.isPlaying) { if (turn) waited = 0; if (job == null) Brew(); } else Swap(a, look);
        }
        // 一次只算一个：算好就换上，这时如果又选了别的，再接着算最新的那个
        void Brew()
        {
            making = want; makingLook = wantLook; want = null; job = PawsFactories.Characters.Warm(making.Id, makingLook); if (job.IsCompleted) Ready();
        }
        void Ready() { job = null; if (making.Id == AnimalId) Swap(making, makingLook); if (want != null) Brew(); }
        float waited = 9; RectTransform cover;
        /// <summary>还没备好的动物，先把它的 2D 头像摆上来，点了马上有反应。</summary>
        void Cover() { cover = Ui.Rect(slot, 0, 0, slot.sizeDelta.x, slot.sizeDelta.y, back, 0, 0, "Cover").rectTransform; float s = Mathf.Min(slot.sizeDelta.x, slot.sizeDelta.y) * .86f; AnimalPortrait.Draw(cover, want ?? making, (slot.sizeDelta.x - s) / 2, slot.sizeDelta.y - s * 1.12f + 4, s, false, want != null ? wantLook : makingLook); }
        void Uncover() { if (cover != null) Ui.Remove(cover.gameObject); cover = null; var old = slot.Find("Flat"); if (old != null) Ui.Remove(old.gameObject); }
        void Swap(AnimalRecord a, AnimalLook look)
        {
            waited = 9; Uncover(); ClearRig(); rig = PawsFactories.Characters.Create(a.Id, seat, 0, look); rig.SetFirstPerson(false); var gaze = rig.Root.GetComponentInChildren<IGaze>(true); if (gaze != null) gaze.Watch = cam.transform; mouth = rig.Root.GetComponentInChildren<ITalker>(true); foreach (var t in rig.Root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer; Rest(HandSide.Left); Rest(HandSide.Right); Pose(0);
        }

        /// <summary>把现在的样子拍一张，换掉以后还留得住。用完自己放掉。</summary>
        public Texture Photo() { if (rt == null) return null; if (!Application.isPlaying) cam.Render(); var p = new RenderTexture(rt.width, rt.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "AnimalPhoto", hideFlags = HideFlags.DontSave }; Graphics.Blit(rt, p); return p; }

        /// <summary>凑近看头，或者退回去看半身。</summary>
        public void Focus(bool head) { close = head; if (!Application.isPlaying || rig == null) { zoom = head ? 1 : 0; Aim(); if (!Application.isPlaying && cam != null) cam.Render(); } }
        void Aim()
        {
            if (cam == null) return; float t = Mathf.SmoothStep(0, 1, zoom), h = Mathf.Lerp(CamHeight, NearHeight, t); cam.fieldOfView = Mathf.Lerp(Fov, NearFov, t); cam.transform.localPosition = new Vector3(0, h, CamDistance); cam.transform.localRotation = Quaternion.LookRotation(new Vector3(0, Mathf.Lerp(LookHeight, NearLook, t) - h, -CamDistance));
        }

        void BuildStage()
        {
            stage = new GameObject("AnimalPreviewStage"); stage.transform.position = Studio; if (Application.isPlaying) Object.DontDestroyOnLoad(stage); // 换场景时由页面来收，不跟着场景消失
            seat = Prim.Node("Seat", stage.transform);
            float k = slot.GetComponentInParent<Canvas>() != null ? Mathf.Clamp(slot.GetComponentInParent<Canvas>().rootCanvas.scaleFactor * 1.25f, 1, 2.5f) : 1.25f;
            rt = new RenderTexture(Mathf.RoundToInt(slot.sizeDelta.x * k), Mathf.RoundToInt(slot.sizeDelta.y * k), 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "AnimalPreview", hideFlags = HideFlags.DontSave }; image.texture = rt;
            cam = Prim.Node("Camera", stage.transform, new Vector3(0, CamHeight, CamDistance)).gameObject.AddComponent<Camera>(); cam.transform.localRotation = Quaternion.LookRotation(new Vector3(0, LookHeight - CamHeight, -CamDistance));
            cam.fieldOfView = Fov; cam.nearClipPlane = .3f; cam.farClipPlane = 6; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = back; cam.targetTexture = rt; cam.enabled = Application.isPlaying; Aim();
            // 和牌面一样：头顶偏前一盏暖黄吊灯，侧面一点雨夜的冷光，背后勾个亮边
            Lamp(new Vector3(.55f, 2.25f, 1.35f), new Color(1f, .84f, .60f), 6.4f, true); Lamp(new Vector3(-1.6f, 1.25f, 1.3f), new Color(.62f, .74f, 1f), 3.0f, false); Lamp(new Vector3(-.5f, 2.2f, -1.5f), new Color(1f, .72f, .38f), 8f, false);
        }
        void Lamp(Vector3 at, Color c, float power, bool shadow)
        {
            var l = Prim.Node("Light", stage.transform, at).gameObject.AddComponent<Light>(); l.type = LightType.Spot; l.transform.localRotation = Quaternion.LookRotation(new Vector3(0, 1.05f, 0) - at); l.color = c; l.intensity = power; l.range = 6; l.spotAngle = 62; l.innerSpotAngle = 40;
            l.cullingMask = 1 << Layer; l.shadows = shadow ? LightShadows.Soft : LightShadows.None; l.shadowBias = .03f; l.shadowNormalBias = .4f;
        }

        /// <summary>两只手搭在面前的桌沿上。上臂和前臂长度不变，按三角形算出手肘的位置。</summary>
        void Rest(HandSide side)
        {
            var a = rig.Arm(side); float m = side == HandSide.Right ? 1 : -1; Vector3 sh = SeatMetrics.For(SeatMetrics.Shoulder, side), wrist = SeatMetrics.For(HandRest, side), d = wrist - sh; float len = d.magnitude;
            float x = (len * len + a.UpperLength * a.UpperLength - a.ForeLength * a.ForeLength) / (2 * len), h = Mathf.Sqrt(Mathf.Max(0, a.UpperLength * a.UpperLength - x * x)); var elbow = sh + d / len * x + Vector3.ProjectOnPlane(new Vector3(m * .75f, -.6f, -.35f), d).normalized * h;
            Quaternion W(Vector3 f) => rig.Root.rotation * Quaternion.LookRotation(f, Vector3.up); a.Shoulder.rotation = W(elbow - sh); a.Elbow.rotation = W(wrist - elbow); a.Wrist.rotation = W(new Vector3(-m * .35f, -.10f, 1));
            foreach (var f in a.Fingers) f.localRotation = Quaternion.Euler(16, 0, 0);
        }

        public void Turn(float pixels) { dragging = true; vel = 0; yaw -= pixels * DragDegrees; }
        public void LetGo() { dragging = false; hold = HoldSeconds; }

        public void Tick(float dt)
        {
            if (job != null && job.IsCompleted) Ready(); if (job != null && waited < 9 && (waited += dt) > CoverAfter && cover == null) Cover(); var v = PawsFactories.Voice; if (talks && v != null && v.Talking && rig != null) mouth?.Say(v.Loud, v.Bright);
            float goal = close ? 1 : 0; if (zoom != goal) { zoom = GameSettings.Current.ReduceShake ? goal : Mathf.MoveTowards(zoom, goal, dt / ZoomSeconds); Aim(); }
            if (rig == null) return; if (dragging) { Pose(0); return; } bool still = GameSettings.Current.ReduceShake; if (hold > 0) { hold -= dt; if (hold <= 0) yaw = Mathf.DeltaAngle(0, yaw); Pose(still ? 0 : dt); return; }
            float want = still ? -12 : Mathf.Sin((clock += dt) / SwingSeconds * Mathf.PI * 2) * SwingAngle; yaw = Mathf.SmoothDamp(yaw, want, ref vel, EaseSeconds * .5f, Mathf.Infinity, dt); Pose(still ? 0 : dt);
        }

        float idle;
        /// <summary>身体朝向加一点小动作：头朝转身的反方向多留一会儿，像在盯着你，再慢慢点一点。</summary>
        void Pose(float dt)
        {
            idle += dt; seat.localRotation = Quaternion.Euler(0, yaw, 0); float watch = Mathf.Clamp(-Mathf.DeltaAngle(0, yaw) * .55f, -24, 24);
            rig.Head.localRotation = Quaternion.Euler(Mathf.Sin(idle * 1.1f) * 2.2f, watch + Mathf.Sin(idle * .7f) * 3f, Mathf.Sin(idle * .53f) * 2.6f); if (!Application.isPlaying) cam.Render();
        }

        void ClearRig() { if (rig != null && rig.Root != null) Ui.Remove(rig.Root.gameObject); rig = null; }
        public void Dispose()
        {
            if (talks) Talks = false; job = null; want = null; ClearRig(); if (cam != null) cam.targetTexture = null; if (stage != null) Ui.Remove(stage); stage = null; if (image != null) image.texture = null;
            if (rt != null) { rt.Release(); if (Application.isPlaying) Object.Destroy(rt); else Object.DestroyImmediate(rt); rt = null; }
        }
    }

    /// <summary>接住拖动，转给预览。</summary>
    public sealed class DragPad : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public AnimalPreview Owner;
        public void OnBeginDrag(PointerEventData e) => Owner.Turn(0);
        public void OnDrag(PointerEventData e) { var c = GetComponentInParent<Canvas>(); Owner.Turn(e.delta.x / Mathf.Max(.1f, c != null ? c.rootCanvas.scaleFactor : 1)); }
        public void OnEndDrag(PointerEventData e) => Owner.LetGo();
        void OnDisable() { if (Owner != null) Owner.LetGo(); }
    }
}
