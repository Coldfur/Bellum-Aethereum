using System.Collections;
using Eldoria.CameraControl;
using Eldoria.Gameplay;
using Eldoria.Terrain;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Eldoria.Tests
{
    /// <summary>The battlefield camera zooms from the full battlefield down to a soldier's eye level and tilts.</summary>
    public class CameraPlayTests
    {
        [TearDown]
        public void TearDown() => ArmySelection.Clear();

        private static IEnumerator LoadMap()
        {
            ArmySelection.Clear();
            TestArmies.LoadScene(Battlefields.EnglishCountryside.Scene);
            yield return null;
            yield return null;
        }

        private static float GroundAt(Vector3 p) =>
            Physics.Raycast(new Vector3(p.x, 200f, p.z), Vector3.down, out var hit, 400f, TerrainLayers.TerrainMask, QueryTriggerInteraction.Ignore)
                ? hit.point.y : 0f;

        [UnityTest]
        public IEnumerator ZoomingRightInAndTiltingUpLooksSoldiersInTheEye()
        {
            yield return LoadMap();
            var rig = Object.FindFirstObjectByType<TacticalCameraController>();
            var cam = Camera.main;
            Assert.That(rig, Is.Not.Null);

            // Zoomed right in and tilted up until level: the camera is at head height, looking straight ahead.
            rig.SetZoomAndTilt(0f, -TacticalCameraController.EyeLevelPitch);
            yield return null;
            Assert.That(rig.Distance, Is.EqualTo(TacticalCameraController.EyeLevelDistance), "zoom stops at eye level");
            Assert.That(rig.Pitch, Is.EqualTo(0f).Within(0.5f), "level");
            float heightAboveGround = cam.transform.position.y - GroundAt(cam.transform.position);
            Assert.That(heightAboveGround, Is.InRange(1.2f, 2.1f), "at a soldier's eye height");
            Assert.That(Mathf.Abs(cam.transform.forward.y), Is.LessThan(0.1f), "looking straight ahead, not down");

            // Tilted further up: looking up (at a dragon, say), and still above the ground.
            rig.SetZoomAndTilt(0f, -100f);
            yield return null;
            Assert.That(rig.Pitch, Is.EqualTo(TacticalCameraController.LowestPitch).Within(0.01f));
            Assert.That(cam.transform.forward.y, Is.GreaterThan(0.2f), "looking up");
            Assert.That(cam.transform.position.y, Is.GreaterThan(GroundAt(cam.transform.position)), "never below the ground");
        }

        [UnityTest]
        public IEnumerator ZoomedOutTheOverheadViewIsUnchanged()
        {
            yield return LoadMap();
            var rig = Object.FindFirstObjectByType<TacticalCameraController>();
            var cam = Camera.main;

            // Far out, with no tilt, the angle follows the zoom as it always has: steep, looking down at the ground.
            rig.SetZoomAndTilt(40f, 0f);
            yield return null;
            Assert.That(rig.Pitch, Is.InRange(35f, 70f));
            Assert.That(cam.transform.position.y - GroundAt(rig.transform.position), Is.GreaterThan(20f), "high above the battlefield");

            // Tilted all the way down: straight down at the battlefield.
            rig.SetZoomAndTilt(40f, 90f);
            yield return null;
            Assert.That(rig.Pitch, Is.EqualTo(TacticalCameraController.HighestPitch).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator TheCameraNeverGoesBelowTheGround()
        {
            yield return LoadMap();
            var rig = Object.FindFirstObjectByType<TacticalCameraController>();
            var cam = Camera.main;
            // Low and level, all round the map's hills and ditches.
            for (float x = -40f; x <= 40f; x += 10f)
                for (float z = -40f; z <= 40f; z += 10f)
                    for (float yaw = 0f; yaw < 360f; yaw += 90f)
                    {
                        rig.SetView(new Vector3(x, 0f, z), yaw);
                        rig.SetZoomAndTilt(6f, -40f);
                        Vector3 c = cam.transform.position;
                        Assert.That(c.y, Is.GreaterThanOrEqualTo(GroundAt(c) + TacticalCameraController.Clearance - 0.01f), $"at ({x}, {z}) facing {yaw}");
                    }
            yield return null;
        }
    }
}
