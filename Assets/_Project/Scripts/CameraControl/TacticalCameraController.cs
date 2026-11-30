using Eldoria.Terrain;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Eldoria.CameraControl
{
    /// <summary>
    /// XCOM-style tactical camera. Put this on a "rig" object at ground level;
    /// the Camera should be a child of it.
    ///   WASD / arrows  - pan
    ///   Q / E          - rotate 90° steps (smoothed)
    ///   Right mouse    - free orbit (drag sideways) and tilt (drag up / down)
    ///   Z / X          - tilt up towards the horizon / down towards the ground (hold)
    ///   Scroll wheel   - zoom, from the full battlefield down to eye level with the soldiers
    ///   Middle mouse   - drag pan
    ///   Gamepad        - right stick pans; click it (R3) to switch it to turning and tilting instead, and back
    /// The angle follows the zoom (high and steep far out, lower close in) and the player's tilt is added on top of it, so
    /// zooming right in and tilting up puts the camera at a soldier's eye level, looking them in the face. Close in, the
    /// point the camera looks at rises from the ground to head height and follows the ground's height (hills, high
    /// ground), and the camera never goes below the ground or through a wall.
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
        [Tooltip("Closest zoom of the overhead view; zooming in further goes on down to eye level (EyeLevelDistance).")]
        [SerializeField] private float minDistance = 8f;
        [SerializeField] private float maxDistance = 70f;
        [SerializeField] private float zoomSpeed = 0.02f;
        [Tooltip("The angle (degrees below the horizon) at minDistance, before the player's tilt.")]
        [SerializeField] private float minPitch = 35f;
        [Tooltip("The angle at maxDistance, before the player's tilt.")]
        [SerializeField] private float maxPitch = 70f;

        /// <summary>The closest the camera comes to the point it looks at: close enough to look a soldier in the eye.</summary>
        public const float EyeLevelDistance = 1.5f;
        /// <summary>The angle at the closest zoom, before the player's tilt.</summary>
        public const float EyeLevelPitch = 15f;
        /// <summary>How high above the ground the camera looks at its closest zoom: a human soldier's eye height.</summary>
        public const float EyeHeight = 1.6f;
        /// <summary>The camera looks at the ground beyond this distance, rising to EyeHeight as it zooms in to EyeLevelDistance.</summary>
        public const float LookRiseDistance = 12f;
        /// <summary>Lowest and highest angle the player can tilt to (degrees below the horizon; negative looks up).</summary>
        public const float LowestPitch = -25f, HighestPitch = 88f;
        /// <summary>How close the camera may come to the ground or a wall.</summary>
        public const float Clearance = 0.3f;
        /// <summary>Degrees of tilt per second for Z / X and the gamepad's right stick.</summary>
        public const float TiltRate = 60f;

        private float targetYaw;
        private float yaw;
        private float targetDistance = 40f;
        private float distance = 40f;
        private float targetTilt;
        private float tilt;
        private float groundHeight;
        private bool groundKnown;
        private bool padLook;

        // Smoothly pan to a point (e.g. the AI unit acting); any manual pan cancels it.
        private Vector3? focus;
        [SerializeField] private float focusSpeed = 4f;

        /// <summary>Which way the camera faces (degrees around the vertical).</summary>
        public float Yaw => yaw;

        /// <summary>How far the camera is from the point it looks at, in metres.</summary>
        public float Distance => distance;

        /// <summary>The camera's angle below the horizon, in degrees (zoom angle plus the player's tilt; negative looks up).</summary>
        public float Pitch => Mathf.Clamp(BasePitch(distance) + tilt, LowestPitch, HighestPitch);

        /// <summary>True while the gamepad's right stick turns and tilts the camera instead of panning (R3 switches).</summary>
        public bool GamepadLookMode => padLook;

        /// <summary>Puts the camera at <paramref name="position"/>, facing <paramref name="yawDegrees"/> (no glide).</summary>
        public void SetView(Vector3 position, float yawDegrees)
        {
            focus = null;
            transform.position = new Vector3(position.x, transform.position.y, position.z);
            yaw = targetYaw = yawDegrees;
            groundKnown = false;
            ApplyCameraTransform();
        }

        /// <summary>
        /// Sets the zoom and tilt at once (no glide): <paramref name="newDistance"/> metres from the point looked at (clamped
        /// to EyeLevelDistance..maxDistance), and <paramref name="newTilt"/> degrees added to the zoom's own angle.
        /// </summary>
        public void SetZoomAndTilt(float newDistance, float newTilt)
        {
            distance = targetDistance = Mathf.Clamp(newDistance, EyeLevelDistance, maxDistance);
            tilt = targetTilt = newTilt;
            ApplyCameraTransform();
        }

        /// <summary>Glide the camera over to look at <paramref name="point"/>.</summary>
        public void FocusOn(Vector3 point) => focus = new Vector3(point.x, 0f, point.z);

        /// <summary>How fast the triggers zoom (per second, as a factor of e at full pull).</summary>
        public const float GamepadZoomRate = 1.6f;

        /// <summary>
        /// The zoom's own angle below the horizon: maxPitch far out, minPitch at minDistance, falling on to EyeLevelPitch at
        /// the closest zoom.
        /// </summary>
        public float BasePitch(float atDistance) => atDistance >= minDistance
            ? Mathf.Lerp(minPitch, maxPitch, Mathf.InverseLerp(minDistance, maxDistance, atDistance))
            : Mathf.Lerp(EyeLevelPitch, minPitch, Mathf.InverseLerp(EyeLevelDistance, minDistance, atDistance));

        /// <summary>How high above the ground the camera looks: 0 from LookRiseDistance out, EyeHeight at the closest zoom.</summary>
        public static float LookHeight(float atDistance) =>
            Mathf.Lerp(EyeHeight, 0f, Mathf.InverseLerp(EyeLevelDistance, LookRiseDistance, atDistance));

        private void Awake()
        {
            if (cam == null) cam = GetComponentInChildren<Camera>();
            if (cam != null) cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.05f);   // so faces aren't clipped up close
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

                if (kb.zKey.isPressed) targetTilt -= TiltRate * dt;
                if (kb.xKey.isPressed) targetTilt += TiltRate * dt;
            }

            // Gamepad: the right stick pans (or, after clicking it, turns and tilts), LB / RB turn (as Q / E), LT / RT zoom
            // out / in.
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (pad != null)
            {
                if (pad.rightStickButton.wasPressedThisFrame) padLook = !padLook;
                Vector2 stick = pad.rightStick.ReadValue();
                if (stick.magnitude > 0.2f)
                {
                    if (padLook)
                    {
                        targetYaw -= stick.x * 90f * dt;
                        targetTilt -= stick.y * TiltRate * dt;
                    }
                    else move += stick;
                }
                if (pad.leftShoulder.wasPressedThisFrame) targetYaw += rotateStep;
                if (pad.rightShoulder.wasPressedThisFrame) targetYaw -= rotateStep;
                float zoom = pad.leftTrigger.ReadValue() - pad.rightTrigger.ReadValue();
                if (Mathf.Abs(zoom) > 0.1f)
                    targetDistance = Mathf.Clamp(targetDistance * Mathf.Exp(zoom * GamepadZoomRate * dt), EyeLevelDistance, maxDistance);
            }

            Quaternion flatRot = Quaternion.Euler(0f, yaw, 0f);
            // Pan slower up close: at eye level a few metres a second, not a sprint.
            float zoomFactor = distance >= minDistance
                ? Mathf.Lerp(0.5f, 1.5f, Mathf.InverseLerp(minDistance, maxDistance, distance))
                : Mathf.Lerp(0.2f, 0.5f, Mathf.InverseLerp(EyeLevelDistance, minDistance, distance));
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
                    Vector2 md = mouse.delta.ReadValue();
                    targetYaw += md.x * orbitSpeed;
                    targetTilt -= md.y * orbitSpeed;   // drag up: tilt up towards the horizon
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    targetDistance = Mathf.Clamp(targetDistance - scroll * zoomSpeed * targetDistance, EyeLevelDistance, maxDistance);
                }
            }

            // The tilt can't push the angle past the limits (so it doesn't build up unseen while pinned at one).
            float baseTarget = BasePitch(targetDistance);
            targetTilt = Mathf.Clamp(targetTilt, LowestPitch - baseTarget, HighestPitch - baseTarget);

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

            // --- Smooth rotate / zoom / tilt, and follow the ground's height ---
            float t = 1f - Mathf.Exp(-rotateSmoothing * dt);
            yaw = Mathf.LerpAngle(yaw, targetYaw, t);
            distance = Mathf.Lerp(distance, targetDistance, t);
            tilt = Mathf.Lerp(tilt, targetTilt, t);
            if (FollowHeight(pos, distance, out float ground))
                groundHeight = groundKnown ? Mathf.Lerp(groundHeight, ground, 1f - Mathf.Exp(-6f * dt)) : ground;
            groundKnown = true;

            ApplyCameraTransform();
        }

        /// <summary>
        /// Never through a wall. Close in (<paramref name="closeIn"/>: zoomed to minDistance or nearer, where the view is over
        /// a soldier's shoulder), the camera stops short of anything between the point looked at and it, so a wall never
        /// hides the soldier. Further out, in the overhead view, it only keeps out of anything it would be inside: a wall, a
        /// wreck or a thicket next to the point looked at used to pull the whole view down to it as the camera panned past
        /// (diving in and popping back out), when from high above it only hides a little ground. The check starts a
        /// little above the point looked at, which far out lies on the ground itself.
        /// </summary>
        public static Vector3 KeepOutOfWalls(Vector3 lookWorld, Vector3 camWorld, bool closeIn)
        {
            const float radius = Clearance * 0.5f;
            Vector3 castFrom = lookWorld + Vector3.up * Clearance;
            Vector3 toCam = camWorld - castFrom;
            float reach = toCam.magnitude;
            if (reach < 0.01f) return camWorld;
            Vector3 dir = toCam / reach;
            float stop = float.PositiveInfinity;
            if (closeIn)
            {
                if (Physics.SphereCast(castFrom, radius, dir, out var wall, reach, TerrainLayers.TerrainMask, QueryTriggerInteraction.Ignore)
                    && wall.distance > 0f)
                    stop = wall.distance;
            }
            else
            {
                var inside = Physics.OverlapSphere(camWorld, radius, TerrainLayers.TerrainMask, QueryTriggerInteraction.Ignore);
                if (inside.Length > 0)
                    foreach (var hit in Physics.SphereCastAll(castFrom, radius, dir, reach, TerrainLayers.TerrainMask, QueryTriggerInteraction.Ignore))
                        if (hit.distance > 0f && System.Array.IndexOf(inside, hit.collider) >= 0) stop = Mathf.Min(stop, hit.distance);
            }
            return float.IsPositiveInfinity(stop) ? camWorld : castFrom + dir * Mathf.Max(0.2f, stop - radius);
        }

        /// <summary>The widest circle the followed height is taken over (metres), reached about 23 m out.</summary>
        public const float FollowRadiusFar = 6f;

        /// <summary>How wide the circle the followed height is taken over is, <paramref name="atDistance"/> metres out.</summary>
        public static float FollowRadius(float atDistance) => Mathf.Clamp((atDistance - 3f) * 0.3f, 0f, FollowRadiusFar);

        /// <summary>
        /// The height the camera follows with the rig at <paramref name="p"/>. Right up close (3 m or nearer) it's the exact
        /// height straight below, so the camera looks a soldier on a wall walk in the eye. Further out it's taken from 17
        /// heights (the centre and two rings, on a circle that widens with the zoom): the highest and lowest quarter are left
        /// out and the middle half averaged. So panning over something narrow (a wall, a rock, a thicket, a wreck) doesn't
        /// bob the whole view up and down by its height, and ground that fills more of the circle (a hill, high ground, a
        /// big building, a dense thicket) raises it gradually rather than in a step.
        /// </summary>
        public static bool FollowHeight(Vector3 p, float atDistance, out float height)
        {
            float radius = FollowRadius(atDistance);
            if (!GroundBelow(p, out height)) return false;
            if (radius < 0.5f) return true;
            var heights = new System.Collections.Generic.List<float>(17) { height };
            for (int ring = 1; ring <= 2; ring++)
                for (int i = 0; i < 8; i++)
                {
                    float a = (i + (ring == 1 ? 0.5f : 0f)) * Mathf.PI / 4f;
                    if (GroundBelow(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius * ring * 0.5f), out float h)) heights.Add(h);
                }
            heights.Sort();
            int drop = heights.Count / 4;
            float sum = 0f;
            for (int i = drop; i < heights.Count - drop; i++) sum += heights[i];
            height = sum / (heights.Count - 2 * drop);
            return true;
        }

        /// <summary>The height of the ground (terrain or the top of a structure) straight below <paramref name="p"/>.</summary>
        private static bool GroundBelow(Vector3 p, out float height)
        {
            height = 0f;
            if (!Physics.Raycast(new Vector3(p.x, 200f, p.z), Vector3.down, out var hit, 400f, TerrainLayers.TerrainMask,
                    QueryTriggerInteraction.Ignore))
                return false;
            height = hit.point.y;
            return true;
        }

        private void ApplyCameraTransform()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cam == null) return;
            if (!groundKnown && FollowHeight(transform.position, distance, out float g)) { groundHeight = g; groundKnown = true; }

            // The point looked at: the ground below the rig far out, rising to eye height close in. (The rig only turns
            // about the vertical, so its local up is world up.)
            float lookY = groundHeight + LookHeight(distance);
            Vector3 lookLocal = Vector3.up * (lookY - transform.position.y);
            Vector3 lookWorld = transform.position + Vector3.up * (lookY - transform.position.y);

            Quaternion camRot = Quaternion.Euler(Pitch, 0f, 0f);
            Vector3 offset = camRot * new Vector3(0f, 0f, -distance);
            Vector3 camWorld = transform.TransformPoint(lookLocal + offset);

            camWorld = KeepOutOfWalls(lookWorld, camWorld, distance <= minDistance);

            // Never below the ground: lift the camera, still looking at the same point.
            bool lifted = false;
            if (GroundBelow(camWorld, out float groundAtCam) && camWorld.y < groundAtCam + Clearance)
            {
                camWorld.y = groundAtCam + Clearance;
                lifted = true;
            }

            cam.transform.position = camWorld;
            if (lifted && (lookWorld - camWorld).sqrMagnitude > 0.0001f)
                cam.transform.rotation = Quaternion.LookRotation(lookWorld - camWorld, Vector3.up);
            else
                cam.transform.localRotation = camRot;
        }
    }
}
