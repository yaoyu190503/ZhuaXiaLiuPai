using UnityEngine;
using UnityEngine.InputSystem;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>转头的角度计算，和输入分开，方便测试。俯仰正数是低头。</summary>
    public sealed class LookAngles
    {
        public float Yaw { get; private set; }
        public float Pitch { get; private set; } = WorldTuning.RestPitch;
        bool homing; float vy, vp;

        /// <summary>drag 是拖动的像素，按屏幕高度折算，窗口大小不影响手感。</summary>
        public void Drag(Vector2 drag, float screenHeight)
        {
            homing = false; vy = vp = 0; float k = WorldTuning.DegreesPerScreen / Mathf.Max(1f, screenHeight);
            Yaw = Mathf.Clamp(Yaw + drag.x * k, -WorldTuning.YawMax, WorldTuning.YawMax); Pitch = Mathf.Clamp(Pitch - drag.y * k, WorldTuning.PitchMin, WorldTuning.PitchMax);
        }
        public void Home() => homing = true;
        public void Snap() { homing = false; vy = vp = 0; Yaw = 0; Pitch = WorldTuning.RestPitch; }
        public void Tick(float dt)
        {
            if (!homing || dt <= 0) return; float s = WorldTuning.RecenterSeconds * .5f;
            Yaw = Mathf.SmoothDamp(Yaw, 0, ref vy, s, Mathf.Infinity, dt); Pitch = Mathf.SmoothDamp(Pitch, WorldTuning.RestPitch, ref vp, s, Mathf.Infinity, dt);
            if (Mathf.Abs(Yaw) < .05f && Mathf.Abs(Pitch - WorldTuning.RestPitch) < .05f) Snap();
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
        public LookAngles Look { get; } = new LookAngles();
        ICharacterRig rig;

        public static ISeatCamera Create(ICharacterRig rig)
        {
            var go = new GameObject("Seat Camera") { tag = "MainCamera" }; var v = go.AddComponent<SeatCameraView>(); var c = v.Camera = go.AddComponent<Camera>(); go.AddComponent<AudioListener>();
            c.fieldOfView = WorldTuning.Fov; c.nearClipPlane = .03f; c.farClipPlane = 30f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = WorldTuning.Ink;
            PendantLamp.Point("ReadingLight", go.transform, new Vector3(0, .10f, -.02f), WorldTuning.ReadingRange, WorldTuning.ReadingPower, WorldTuning.ReadingColor);
            v.SitAt(rig); return v;
        }

        public void SitAt(ICharacterRig r) { rig = r; transform.SetParent(r.Root, false); Look.Snap(); Place(); foreach (var t in FindObjectsByType<TurnToViewer>(FindObjectsSortMode.None)) t.Face(r.Root.position); }
        public void Recenter() => Look.Home();

        void LateUpdate() { if (rig != null) Step(Mouse.current, Keyboard.current, Time.unscaledDeltaTime); }
        /// <summary>读一帧输入。单独拿出来，测试可以喂假的鼠标和键盘。</summary>
        public void Step(Mouse m, Keyboard k, float dt)
        {
            if (!InputBlocked)
            {
                if (m != null && m.rightButton.isPressed) { var d = m.delta.ReadValue(); if (d != Vector2.zero) Look.Drag(d, Screen.height); }
                if (k != null && k.cKey.isPressed) Recenter();
            }
            Look.Tick(dt); Place();
        }
        void Place() => transform.SetPositionAndRotation(rig.Anchor(RigAnchor.Eye).position, rig.Root.rotation * Look.Rotation);
    }
}
