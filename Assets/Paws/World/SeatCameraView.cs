using UnityEngine;
using UnityEngine.InputSystem;
using Paws.Core;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>转头的角度计算，和输入分开，方便测试。俯仰正数是低头。</summary>
    public sealed class LookAngles
    {
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        /// <summary>回正后的低头角度，跟着视野角变。</summary>
        public float Rest { get; private set; }
        public LookAngles(float rest) { Rest = Pitch = rest; }
        bool homing; float vy, vp;

        /// <summary>改视野角时换新的默认角度。人已经转开了就不动他的视角。</summary>
        public void SetRest(float rest) { bool resting = !homing && Mathf.Abs(Pitch - Rest) < .05f; Rest = rest; if (resting) Pitch = rest; }
        /// <summary>drag 是拖动的像素，按屏幕高度折算，窗口大小不影响手感。speed 是设置里的倍数。</summary>
        public void Drag(Vector2 drag, float screenHeight, float speed = 1f)
        {
            homing = false; vy = vp = 0; float k = speed * WorldTuning.DegreesPerScreen / Mathf.Max(1f, screenHeight);
            Yaw = Mathf.Clamp(Yaw + drag.x * k, -WorldTuning.YawMax, WorldTuning.YawMax); Pitch = Mathf.Clamp(Pitch - drag.y * k, WorldTuning.PitchMin, WorldTuning.PitchMax);
        }
        public void Home() => homing = true;
        public void Snap() { homing = false; vy = vp = 0; Yaw = 0; Pitch = Rest; }
        public void Tick(float dt)
        {
            if (!homing || dt <= 0) return; float s = WorldTuning.RecenterSeconds * .5f;
            Yaw = Mathf.SmoothDamp(Yaw, 0, ref vy, s, Mathf.Infinity, dt); Pitch = Mathf.SmoothDamp(Pitch, Rest, ref vp, s, Mathf.Infinity, dt);
            if (Mathf.Abs(Yaw) < .05f && Mathf.Abs(Pitch - Rest) < .05f) Snap();
        }
        public Quaternion Rotation => Quaternion.Euler(Pitch, Yaw, 0);
    }

    /// <summary>
    /// 本人的第一人称镜头。鼠标左键留给点牌和拖牌，转头是按住右键拖动，松开后停在原处；C 键回正。
    /// 位置跟着眼睛走，方向以座位为准，所以头骨在做动作时画面不会跟着晃。
    /// </summary>
    public sealed class SeatCameraView : MonoBehaviour, ISeatCamera
    {
        public Camera Camera { get; private set; }
        public bool InputBlocked { get; set; }
        public LookAngles Look { get; } = new LookAngles(WorldTuning.RestPitch(GameSettings.Current.FieldOfView));
        ICharacterRig rig; Light reading;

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
            rig = r; transform.SetParent(r.Root, false); Look.Snap(); Place();
            if (reading == null) reading = PendantLamp.Spot("ReadingLight", r.Root, WorldTuning.ReadingFrom, SeatMetrics.Fan - WorldTuning.ReadingFrom, WorldTuning.ReadingInner, WorldTuning.ReadingOuter, WorldTuning.ReadingRange, WorldTuning.ReadingPower, WorldTuning.ReadingColor);
            else reading.transform.SetParent(r.Root, false);   // 灯跟着座位，不跟着镜头转
            foreach (var t in FindObjectsByType<TurnToViewer>(FindObjectsSortMode.None)) t.Face(r.Anchor(RigAnchor.Eye).position);
        }
        /// <summary>平滑回正；打开“减少晃动”时直接切回去，不做缓动。</summary>
        public void Recenter() { if (GameSettings.Current.ReduceShake) Look.Snap(); else Look.Home(); }

        void LateUpdate() { if (rig != null) Step(Mouse.current, Keyboard.current, Time.unscaledDeltaTime); }
        /// <summary>读一帧输入。单独拿出来，测试可以喂假的鼠标和键盘。</summary>
        public void Step(Mouse m, Keyboard k, float dt)
        {
            if (!InputBlocked)
            {
                if (m != null && m.rightButton.isPressed) { var d = m.delta.ReadValue(); if (d != Vector2.zero) Look.Drag(d, Screen.height, GameSettings.Current.LookSpeed); }
                if (k != null && k.cKey.isPressed) Recenter();
            }
            Look.Tick(dt); Place();
        }
        void Place() => transform.SetPositionAndRotation(rig.Anchor(RigAnchor.Eye).position, rig.Root.rotation * Look.Rotation);
    }
}
