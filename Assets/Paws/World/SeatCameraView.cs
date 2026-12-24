using UnityEngine;
using UnityEngine.InputSystem;
using Paws.Core;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>
    /// 头往哪转，和输入分开，方便测试。鼠标在画面哪一边，头就往哪边转，离中间越远转得越多。俯仰正数是低头。
    /// </summary>
    public sealed class LookAngles
    {
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        /// <summary>鼠标在正中间时低头多少度，跟着视野角变。</summary>
        public float Rest { get; private set; }
        public LookAngles(float rest) { Rest = Pitch = rest; }
        Vector2 want; float vy, vp;
        float WantYaw => want.x * WorldTuning.YawMax;
        float WantPitch => Rest - (want.y > 0 ? want.y * WorldTuning.LookUp : want.y * WorldTuning.LookDown);

        /// <summary>改视野角时换新的低头角度，手牌在画面里的位置马上跟着对。</summary>
        public void SetRest(float rest) { Pitch += rest - Rest; Rest = rest; }
        /// <summary>at 是鼠标在画面里的位置：正中间是 0，左右和上下的边是 -1 到 1。speed 是设置里的倍数。calm 是“减少晃动”。</summary>
        public void Aim(Vector2 at, float speed = 1f, bool calm = false)
        {
            float still = calm ? WorldTuning.LookStillCalm : WorldTuning.LookStill;
            float Turn(float v) { float t = Mathf.Clamp01((Mathf.Min(1, Mathf.Abs(v)) - still) / (1 - still) * speed); return Mathf.Sign(v) * (WorldTuning.LookEven * t + (1 - WorldTuning.LookEven) * t * t); }
            want = new Vector2(Turn(at.x), Turn(at.y));
        }
        public void Snap() { Yaw = WantYaw; Pitch = WantPitch; vy = vp = 0; }
        public void Tick(float dt)
        {
            if (dt <= 0) return; Yaw = Mathf.SmoothDamp(Yaw, WantYaw, ref vy, WorldTuning.LookSeconds, Mathf.Infinity, dt); Pitch = Mathf.SmoothDamp(Pitch, WantPitch, ref vp, WorldTuning.LookSeconds, Mathf.Infinity, dt);
        }
        public Quaternion Rotation => Quaternion.Euler(Pitch, Yaw, 0);
    }

    /// <summary>
    /// 本人的第一人称镜头：视角跟着鼠标转，不用按键。
    /// 本人的整个身体绕着眼睛跟镜头一起转，所以手和牌在画面里的位置一直不变，转头时照样点得到牌。
    /// 这只发生在自己的画面里；别人看到的身体一直正对桌子（见 HandsController.ShowPublic），不会因为你转头而露牌。
    /// 眼睛的位置不动，头骨在做动作时画面也不会跟着晃。
    /// </summary>
    public sealed class SeatCameraView : MonoBehaviour, ISeatCamera, IKnock
    {
        public Camera Camera { get; private set; }
        public bool InputBlocked { get; set; }
        public LookAngles Look { get; } = new LookAngles(WorldTuning.RestPitch(GameSettings.Current.FieldOfView));
        /// <summary>正看着哪个方向，座位坐标系，度：x 往右手边，y 往下。看的是鼠标指着的地方，不是画面正中间，所以鼠标移到谁脸上，就是在看谁。</summary>
        public Vector2 Gaze
        {
            get { float t = Mathf.Tan(Camera.fieldOfView * .5f * Mathf.Deg2Rad); var d = Look.Rotation * new Vector3(at.x * t * Camera.aspect, at.y * t, 1); return new Vector2(Mathf.Atan2(d.x, d.z), -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude)) * Mathf.Rad2Deg; }
        }
        ICharacterRig rig; Light reading; Vector3 eye; Vector2 at;
        /// <summary>挨了一拳，镜头歪一下再晃回来。只动镜头，手牌和身体不动。“减少晃动”打开时只剩一点点。</summary>
        public void Knock(Vector2 degrees) { knock = degrees * (GameSettings.Current.ReduceShake ? .2f : 1); knocked = 0; }
        Vector2 knock; float knocked = 9;

        public static ISeatCamera Create(ICharacterRig rig)
        {
            var go = new GameObject("Seat Camera") { tag = "MainCamera" }; var v = go.AddComponent<SeatCameraView>(); var c = v.Camera = go.AddComponent<Camera>(); go.AddComponent<AudioListener>();
            c.nearClipPlane = .03f; c.farClipPlane = 30f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = WorldTuning.Ink;
            v.UseSettings(); v.SitAt(rig); return v;
        }

        void OnEnable() => GameSettings.Changed += UseSettings;
        void OnDisable() => GameSettings.Changed -= UseSettings;
        /// <summary>读设置里的视野角。镜头速度和减少晃动是用到时直接读的。</summary>
        public void UseSettings() { if (Camera == null) return; Camera.fieldOfView = GameSettings.Current.FieldOfView; Look.SetRest(WorldTuning.RestPitch(Camera.fieldOfView)); if (rig != null) Place(); }

        public void SitAt(ICharacterRig r)
        {
            if (rig != null && rig.Root != null) rig.Root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            rig = r; eye = r.Root.InverseTransformPoint(r.Anchor(RigAnchor.Eye).position); transform.SetParent(r.Seat(), false); Look.Aim(Vector2.zero); Look.Snap(); Place();
            if (reading == null) reading = PendantLamp.Spot("ReadingLight", r.Root, WorldTuning.ReadingFrom, SeatMetrics.Fan - WorldTuning.ReadingFrom, WorldTuning.ReadingInner, WorldTuning.ReadingOuter, WorldTuning.ReadingRange, WorldTuning.ReadingPower, WorldTuning.ReadingColor);
            else reading.transform.SetParent(r.Root, false);   // 灯跟着身体，一直照着手牌
            foreach (var t in FindObjectsByType<TurnToViewer>(FindObjectsSortMode.None)) t.Face(r.Anchor(RigAnchor.Eye).position);
        }

        void LateUpdate() { if (rig != null) Step(Mouse.current, Time.unscaledDeltaTime); }
        /// <summary>读一帧输入。单独拿出来，测试可以喂假的鼠标。菜单打开时停在原处。</summary>
        public void Step(Mouse m, float dt)
        {
            if (!InputBlocked && m != null && Screen.width > 0 && Screen.height > 0)
            {
                var p = m.position.ReadValue(); if (p != Vector2.zero) Look.Aim(at = new Vector2(Mathf.Clamp(p.x / Screen.width * 2 - 1, -1, 1), Mathf.Clamp(p.y / Screen.height * 2 - 1, -1, 1)), GameSettings.Current.LookSpeed, GameSettings.Current.ReduceShake);   // 正好是零表示鼠标还没动过
            }
            knocked += dt; Look.Tick(dt); Place();
        }
        /// <summary>马上看向鼠标在这个位置时该看的地方，不做缓动。截图和测试用。</summary>
        public void LookNow(float x, float y) { Look.Aim(at = new Vector2(x, y)); Look.Snap(); Place(); }
        void Place()
        {
            var turn = Quaternion.Euler(Look.Pitch - Look.Rest, Look.Yaw, 0); rig.Root.SetLocalPositionAndRotation(eye - turn * eye, turn);
            var seat = rig.Seat(); float k = knocked > 1 ? 0 : Mathf.Clamp01(knocked / .04f) * Mathf.Exp(-knocked * 6.5f) * Mathf.Cos(knocked * 13); transform.SetPositionAndRotation(seat.TransformPoint(eye), seat.rotation * Look.Rotation * Quaternion.Euler(-knock.y * k, knock.x * k, -knock.x * k * .5f));
        }
    }
}
