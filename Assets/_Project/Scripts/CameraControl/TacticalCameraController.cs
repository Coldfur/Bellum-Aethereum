using UnityEngine;
using UnityEngine.InputSystem;

namespace Eldoria.CameraControl
{
    /// <summary>
    /// XCOM-style tactical camera. Put this on a "rig" object at ground level;
    /// the Camera should be a child of it.
    ///   WASD / arrows  - pan
    ///   Q / E          - rotate 90° steps (smoothed)
    ///   Right mouse    - free orbit (drag)
    ///   Scroll wheel   - zoom
    ///   Middle mouse   - drag pan
    /// </summary>
    public class TacticalCameraController : MonoBehaviour
    {
        [SerializeField] private Camera cam;

        [Header("Pan")]
        [SerializeField] private float panSpeed = 20f;
        [SerializeField] private float dragPanSpeed = 0.05f;
        [SerializeField] private Vector2 boundsMin = new Vector2(-32f, -24f);
        [SerializeField] private Vector2 boundsMax = new Vector2(32f, 24f);

        [Header("Rotate")]
        [SerializeField] private float rotateStep = 90f;
        [SerializeField] private float orbitSpeed = 0.2f;
        [SerializeField] private float rotateSmoothing = 10f;

        [Header("Zoom")]
        [SerializeField] private float minDistance = 8f;
        [SerializeField] private float maxDistance = 70f;
        [SerializeField] private float zoomSpeed = 0.02f;
        [SerializeField] private float minPitch = 35f;
        [SerializeField] private float maxPitch = 70f;

        private float targetYaw;
        private float yaw;
        private float targetDistance = 40f;
        private float distance = 40f;

        // Smoothly pan to a point (e.g. the AI unit acting); any manual pan cancels it.
        private Vector3? focus;
        [SerializeField] private float focusSpeed = 4f;

        /// <summary>Which way the camera faces (degrees around the vertical).</summary>
        public float Yaw => yaw;

        /// <summary>Puts the camera at <paramref name="position"/>, facing <paramref name="yawDegrees"/> (no glide).</summary>
        public void SetView(Vector3 position, float yawDegrees)
        {
            focus = null;
            transform.position = new Vector3(position.x, transform.position.y, position.z);
            yaw = targetYaw = yawDegrees;
            ApplyCameraTransform();
        }

        /// <summary>Glide the camera over to look at <paramref name="point"/>.</summary>
        public void FocusOn(Vector3 point) => focus = new Vector3(point.x, 0f, point.z);

        /// <summary>How fast the triggers zoom (per second, as a factor of e at full pull).</summary>
        public const float GamepadZoomRate = 1.6f;

        private void Awake()
        {
            if (cam == null) cam = GetComponentInChildren<Camera>();
            yaw = targetYaw = transform.eulerAngles.y;
            ApplyCameraTransform();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            float dt = Time.unscaledDeltaTime;

            // --- Pan ---
            Vector2 move = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1;

                if (kb.qKey.wasPressedThisFrame) targetYaw += rotateStep;
                if (kb.eKey.wasPressedThisFrame) targetYaw -= rotateStep;
            }

            // Gamepad: the right stick pans, LB / RB turn (as Q / E), LT / RT zoom out / in.
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.rightStick.ReadValue();
                if (stick.magnitude > 0.2f) move += stick;
                if (pad.leftShoulder.wasPressedThisFrame) targetYaw += rotateStep;
                if (pad.rightShoulder.wasPressedThisFrame) targetYaw -= rotateStep;
                float zoom = pad.leftTrigger.ReadValue() - pad.rightTrigger.ReadValue();
                if (Mathf.Abs(zoom) > 0.1f)
                    targetDistance = Mathf.Clamp(targetDistance * Mathf.Exp(zoom * GamepadZoomRate * dt), minDistance, maxDistance);
            }

            Quaternion flatRot = Quaternion.Euler(0f, yaw, 0f);
            float zoomFactor = Mathf.Lerp(0.5f, 1.5f, Mathf.InverseLerp(minDistance, maxDistance, distance));
            Vector3 delta = flatRot * new Vector3(move.x, 0f, move.y) * (panSpeed * zoomFactor * dt);

            if (mouse != null)
            {
                if (mouse.middleButton.isPressed)
                {
                    Vector2 md = mouse.delta.ReadValue();
                    delta += flatRot * new Vector3(-md.x, 0f, -md.y) * (dragPanSpeed * zoomFactor * distance * 0.05f);
                }

                if (mouse.rightButton.isPressed)
                {
                    targetYaw += mouse.delta.ReadValue().x * orbitSpeed;
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    targetDistance = Mathf.Clamp(targetDistance - scroll * zoomSpeed * targetDistance, minDistance, maxDistance);
                }
            }

            Vector3 pos = transform.position + delta;
            if (focus.HasValue)
            {
                if (delta.sqrMagnitude > 0.000001f) focus = null;
                else
                {
                    pos = Vector3.Lerp(pos, new Vector3(focus.Value.x, pos.y, focus.Value.z), 1f - Mathf.Exp(-focusSpeed * dt));
                    if ((pos - new Vector3(focus.Value.x, pos.y, focus.Value.z)).sqrMagnitude < 0.01f) focus = null;
                }
            }
            pos.x = Mathf.Clamp(pos.x, boundsMin.x, boundsMax.x);
            pos.z = Mathf.Clamp(pos.z, boundsMin.y, boundsMax.y);
            transform.position = pos;

            // --- Smooth rotate / zoom ---
            float t = 1f - Mathf.Exp(-rotateSmoothing * dt);
            yaw = Mathf.LerpAngle(yaw, targetYaw, t);
            distance = Mathf.Lerp(distance, targetDistance, t);

            ApplyCameraTransform();
        }

        private void ApplyCameraTransform()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cam == null) return;

            float pitch = Mathf.Lerp(minPitch, maxPitch, Mathf.InverseLerp(minDistance, maxDistance, distance));
            Quaternion camRot = Quaternion.Euler(pitch, 0f, 0f);
            cam.transform.localRotation = camRot;
            cam.transform.localPosition = camRot * new Vector3(0f, 0f, -distance);
        }
    }
}
