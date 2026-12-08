#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Eldoria.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Eldoria.Tests
{
    /// <summary>
    /// A soldier with an animated model (an Animator using SoldierBase.controller) plays Standing, Moving and Shooting as
    /// the game sets them, and the loops' animation events (Footstep, ShotFired) reach the soldier.
    /// </summary>
    public class SoldierAnimationPlayTests
    {
        private readonly List<Object> made = new List<Object>();
        private float savedSeconds;

        [SetUp]
        public void Save() => savedSeconds = SoldierAnimation.ShootingSeconds;

        [TearDown]
        public void CleanUp()
        {
            SoldierAnimation.ShootingSeconds = savedSeconds;
            foreach (var o in made) if (o != null) Object.Destroy(o);
            made.Clear();
        }

        private (Soldier soldier, Animator animator) MakeAnimatedSoldier()
        {
            var t = ScriptableObject.CreateInstance<SoldierTemplate>();
            t.health = 5;
            t.animatorController = UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                "Assets/_Project/Animation/SoldierBase.controller");
            made.Add(t);
            var go = new GameObject("Soldier");
            made.Add(go);
            var model = new GameObject("Model");
            model.transform.SetParent(go.transform);
            var animator = model.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var s = go.AddComponent<Soldier>();
            s.Configure(t, false);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // no camera sees it in a test
            return (s, animator);
        }

        private static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        [UnityTest]
        public IEnumerator TheAnimatorPlaysEachPose()
        {
            var (s, animator) = MakeAnimatedSoldier();
            yield return Frames(3);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Standing"));

            s.Animation.SetMoving(true, sprint: true);
            Assert.IsTrue(animator.GetBool(SoldierAnimation.MovingParameter));
            Assert.AreEqual(SoldierAnimation.SprintPlaybackSpeed, animator.GetFloat(SoldierAnimation.MoveSpeedParameter), 1e-4f);
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Moving"));

            s.Animation.SetMoving(false);
            s.Animation.PlayShooting();
            Assert.IsTrue(animator.GetBool(SoldierAnimation.ShootingParameter));
            Assert.IsFalse(animator.GetBool(SoldierAnimation.MovingParameter));
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Shooting"));

            s.Animation.StopShooting();
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Standing"));
        }

        [UnityTest]
        public IEnumerator TheShootingLoopStopsByItself()
        {
            SoldierAnimation.ShootingSeconds = 0.3f;
            var (s, _) = MakeAnimatedSoldier();
            s.Animation.PlayShooting();
            Assert.AreEqual(SoldierPose.Shooting, s.Animation.Pose);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(SoldierPose.Standing, s.Animation.Pose);
        }

        [UnityTest]
        public IEnumerator TheLoopsRaiseFootstepAndShotFired()
        {
            var (s, _) = MakeAnimatedSoldier();
            int steps = 0, shots = 0;
            s.Animation.Footstep += () => steps++;
            s.Animation.ShotFired += () => shots++;

            s.Animation.SetMoving(true);
            yield return new WaitForSeconds(1.3f);   // a one-second loop with a Footstep at 0 and 0.5
            s.Animation.SetMoving(false);
            Assert.GreaterOrEqual(steps, 2, "Footsteps while moving");

            SoldierAnimation.ShootingSeconds = 5f;
            s.Animation.PlayShooting();
            yield return new WaitForSeconds(1.3f);
            Assert.GreaterOrEqual(shots, 1, "ShotFired while shooting");
        }
    }
}
#endif
