using System.Collections.Generic;
using System.Linq;
using Eldoria.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Eldoria.Tests
{
    /// <summary>
    /// Soldiers are ready for animated models: each has a <see cref="SoldierAnimation"/> that tracks Standing, Moving and
    /// Shooting (and does nothing for today's placeholder models), and SoldierBase.controller has the three looping states,
    /// the parameters the game sets, and clips carrying the Footstep and ShotFired events.
    /// </summary>
    public class SoldierAnimationTests
    {
        private const string ControllerPath = "Assets/_Project/Animation/SoldierBase.controller";
        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void CleanUp()
        {
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        private Soldier MakeSoldier()
        {
            var t = ScriptableObject.CreateInstance<SoldierTemplate>();
            t.health = 5;
            made.Add(t);
            var go = new GameObject("Soldier");
            made.Add(go);
            var s = go.AddComponent<Soldier>();
            s.Configure(t, false);
            return s;
        }

        [Test]
        public void EverySoldierGetsAnAnimationDriver_PlaceholdersHaveNoAnimator()
        {
            var s = MakeSoldier();
            Assert.IsNotNull(s.GetComponent<SoldierAnimation>());
            Assert.AreSame(s.GetComponent<SoldierAnimation>(), s.Animation);
            Assert.IsNull(s.Animation.Animator);
            Assert.AreEqual(SoldierPose.Standing, s.Animation.Pose);
        }

        [Test]
        public void ThePoseFollowsMovingAndShooting_MovingWins()
        {
            var s = MakeSoldier();
            var changes = new List<(SoldierPose, SoldierPose)>();
            s.Animation.PoseChanged += (a, b) => changes.Add((a, b));

            s.Animation.SetMoving(true, sprint: true);
            Assert.AreEqual(SoldierPose.Moving, s.Animation.Pose);
            s.Animation.PlayShooting();
            Assert.AreEqual(SoldierPose.Moving, s.Animation.Pose, "Moving plays over Shooting");
            s.Animation.SetMoving(false);
            Assert.AreEqual(SoldierPose.Shooting, s.Animation.Pose);
            s.Animation.StopShooting();
            Assert.AreEqual(SoldierPose.Standing, s.Animation.Pose);

            CollectionAssert.AreEqual(new[]
            {
                (SoldierPose.Standing, SoldierPose.Moving),
                (SoldierPose.Moving, SoldierPose.Shooting),
                (SoldierPose.Shooting, SoldierPose.Standing),
            }, changes);
        }

        [Test]
        public void ShootingTurnsTheSoldierTowardsTheTarget()
        {
            var s = MakeSoldier();
            s.Animation.PlayShooting(new Vector3(10f, 0f, 0f));
            Assert.AreEqual(90f, s.transform.eulerAngles.y, 0.1f);
        }

        [Test]
        public void AnimationEventsFromTheModelReachTheSoldier()
        {
            var s = MakeSoldier();
            var model = new GameObject("Model");
            model.transform.SetParent(s.transform);
            var receiver = model.AddComponent<SoldierAnimationEvents>();

            var heard = new List<string>();
            int steps = 0, shots = 0;
            System.Action<Soldier, string> any = (who, name) => { if (who == s) heard.Add(name); };
            s.Animation.Footstep += () => steps++;
            s.Animation.ShotFired += () => shots++;
            SoldierAnimation.AnyAnimationEvent += any;
            try
            {
                receiver.Footstep();
                receiver.ShotFired();
                receiver.AnimEvent("Reload");
            }
            finally { SoldierAnimation.AnyAnimationEvent -= any; }

            Assert.AreEqual(1, steps);
            Assert.AreEqual(1, shots);
            CollectionAssert.AreEqual(new[] { "Footstep", "ShotFired", "Reload" }, heard);
        }

        [Test]
        public void AModelWithAnAnimatorIsSetUpForTheGame()
        {
            var s = MakeSoldier();
            var model = new GameObject("Model");
            model.transform.SetParent(s.transform);
            var animator = model.AddComponent<Animator>();
            animator.applyRootMotion = true;
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            s.Animation.Rebind();

            Assert.AreSame(animator, s.Animation.Animator);
            Assert.IsFalse(animator.applyRootMotion, "the game moves soldiers itself");
            Assert.AreEqual(AnimatorCullingMode.CullUpdateTransforms, animator.cullingMode);
            Assert.IsNotNull(model.GetComponent<SoldierAnimationEvents>(), "animation events are received on the Animator's object");
        }

        [Test]
        public void TheTemplatesControllerIsUsedIfTheModelHasNone()
        {
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            var t = ScriptableObject.CreateInstance<SoldierTemplate>();
            t.health = 5;
            t.animatorController = controller;
            made.Add(t);
            var go = new GameObject("Soldier");
            made.Add(go);
            var model = new GameObject("Model");
            model.transform.SetParent(go.transform);
            var animator = model.AddComponent<Animator>();
            var s = go.AddComponent<Soldier>();
            s.Configure(t, false);
            Assert.AreSame(controller, animator.runtimeAnimatorController);
        }

        [Test]
        public void TheBaseControllerHasThreeLoopingStatesAndTheGamesParameters()
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.IsNotNull(c, "Rebuild Unit Catalog makes SoldierBase.controller");
            foreach (var kv in SoldierAnimation.Parameters)
                Assert.IsTrue(c.parameters.Any(p => p.name == kv.Key && p.type == kv.Value), $"parameter {kv.Key}");

            var sm = c.layers[0].stateMachine;
            Assert.AreEqual("Standing", sm.defaultState.name);
            var states = sm.states.Select(x => x.state).ToDictionary(x => x.name);
            CollectionAssert.AreEquivalent(new[] { "Standing", "Moving", "Shooting" }, states.Keys);
            Assert.IsTrue(states["Moving"].speedParameterActive);
            Assert.AreEqual(SoldierAnimation.MoveSpeedParameter, states["Moving"].speedParameter);

            foreach (var st in states.Values)
            {
                var clip = (AnimationClip)st.motion;
                Assert.IsTrue(AnimationUtility.GetAnimationClipSettings(clip).loopTime, $"{st.name} loops");
                Assert.AreEqual(2, st.transitions.Length, $"{st.name} can go to either other state");
                Assert.IsTrue(st.transitions.All(t => !t.hasExitTime), "poses switch at once");
            }

            var moveEvents = AnimationUtility.GetAnimationEvents((AnimationClip)states["Moving"].motion);
            Assert.AreEqual(2, moveEvents.Count(e => e.functionName == "Footstep"));
            var shootEvents = AnimationUtility.GetAnimationEvents((AnimationClip)states["Shooting"].motion);
            Assert.AreEqual(1, shootEvents.Count(e => e.functionName == "ShotFired"));
            Assert.AreEqual(0, AnimationUtility.GetAnimationEvents((AnimationClip)states["Standing"].motion).Length);
        }

        [Test]
        public void TheEventFunctionsExistOnTheReceiver()
        {
            // Unity finds animation event functions by name on the Animator's object.
            var type = typeof(SoldierAnimationEvents);
            Assert.IsNotNull(type.GetMethod("Footstep"));
            Assert.IsNotNull(type.GetMethod("ShotFired"));
            Assert.IsNotNull(type.GetMethod("AnimEvent", new[] { typeof(string) }));
        }
    }
}
