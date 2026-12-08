using System;
using System.Collections.Generic;
using UnityEngine;

namespace Eldoria.Units
{
    /// <summary>What a soldier's model is doing: each is a looping animation.</summary>
    public enum SoldierPose { Standing, Moving, Shooting }

    /// <summary>
    /// Drives a soldier's animated model. Every soldier has one (added when it's set up); it does nothing until the
    /// soldier's model has an <see cref="UnityEngine.Animator"/> (today's placeholder models don't).
    ///
    /// The model's Animator Controller (start from Assets/_Project/Animation/SoldierBase.controller, or an Animator Override
    /// Controller of it) is driven through these parameters; any it lacks are skipped:
    ///   Moving     (bool)    the soldier is walking or sprinting along a move
    ///   Shooting   (bool)    the soldier is firing a volley (held for <see cref="ShootingSeconds"/> after it)
    ///   MoveSpeed  (float)   1 walking, <see cref="SprintPlaybackSpeed"/> sprinting (use it as the Moving state's speed)
    ///   Shoot      (trigger) set once at the start of each volley, for a one-shot recoil if a controller wants one
    /// Pose priority: Moving, then Shooting, then Standing.
    ///
    /// Animation events: clips can call Footstep, ShotFired or AnimEvent("name") (see <see cref="SoldierAnimationEvents"/>,
    /// which is put on the Animator's object). They're raised here as C# events, per soldier and for every soldier.
    ///
    /// The game moves soldiers itself, so root motion is turned off, and models off screen stop updating their bones
    /// (cheap on low-end PCs).
    /// </summary>
    [DisallowMultipleComponent]
    public class SoldierAnimation : MonoBehaviour
    {
        public const string MovingParameter = "Moving";
        public const string ShootingParameter = "Shooting";
        public const string MoveSpeedParameter = "MoveSpeed";
        public const string ShootTrigger = "Shoot";

        /// <summary>The Animator parameters the game drives, with their types.</summary>
        public static readonly IReadOnlyDictionary<string, AnimatorControllerParameterType> Parameters =
            new Dictionary<string, AnimatorControllerParameterType>
            {
                { MovingParameter, AnimatorControllerParameterType.Bool },
                { ShootingParameter, AnimatorControllerParameterType.Bool },
                { MoveSpeedParameter, AnimatorControllerParameterType.Float },
                { ShootTrigger, AnimatorControllerParameterType.Trigger },
            };

        /// <summary>How long the Shooting loop plays after a volley, in seconds.</summary>
        public static float ShootingSeconds = 1.5f;

        /// <summary>The MoveSpeed parameter while sprinting (1 when walking).</summary>
        public const float SprintPlaybackSpeed = 1.8f;

        /// <summary>The pose changed (from, to).</summary>
        public event Action<SoldierPose, SoldierPose> PoseChanged;
        /// <summary>A clip's Footstep animation event.</summary>
        public event Action Footstep;
        /// <summary>A clip's ShotFired animation event (the muzzle flash frame).</summary>
        public event Action ShotFired;
        /// <summary>A clip's AnimEvent("name") animation event.</summary>
        public event Action<string> AnimationEvent;

        /// <summary>Any soldier's pose changed: soldier, from, to (e.g. for sound).</summary>
        public static event Action<Soldier, SoldierPose, SoldierPose> AnyPoseChanged;
        /// <summary>Any soldier's animation event: soldier, event name ("Footstep", "ShotFired", or an AnimEvent's name).</summary>
        public static event Action<Soldier, string> AnyAnimationEvent;

        private Animator animator;
        private bool searched;
        private readonly HashSet<string> present = new HashSet<string>();
        private bool moving, sprinting;
        private float shootingUntil = -1f;

        public SoldierPose Pose { get; private set; } = SoldierPose.Standing;
        public bool IsMoving => moving;
        public bool IsShooting => shootingUntil >= 0f;
        private Soldier soldier;
        public Soldier Soldier => soldier != null ? soldier : soldier = GetComponent<Soldier>();

        /// <summary>The model's Animator (null for a placeholder model).</summary>
        public Animator Animator
        {
            get
            {
                if (!searched) Rebind();
                return animator;
            }
        }

        /// <summary>
        /// Finds the model's Animator again (after a model is swapped in), sets it up (no root motion, cull off screen, the
        /// soldier template's controller if it sets one and the Animator has none) and puts the event receiver on it.
        /// </summary>
        public void Rebind()
        {
            searched = true;
            animator = GetComponentInChildren<Animator>(true);
            present.Clear();
            if (animator == null) return;
            var template = Soldier != null ? Soldier.Template : null;
            if (animator.runtimeAnimatorController == null && template != null && template.animatorController != null)
                animator.runtimeAnimatorController = template.animatorController;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (animator.runtimeAnimatorController != null)
                foreach (var p in animator.parameters)
                    if (Parameters.TryGetValue(p.name, out var type) && type == p.type) present.Add(p.name);
            var receiver = animator.GetComponent<SoldierAnimationEvents>();
            if (receiver == null) receiver = animator.gameObject.AddComponent<SoldierAnimationEvents>();
            receiver.Target = this;
            Apply();
        }

        /// <summary>Does the model's controller have this parameter (with the right type)?</summary>
        public bool Has(string parameter)
        {
            if (!searched) Rebind();
            return present.Contains(parameter);
        }

        /// <summary>The soldier starts (or stops) moving along a move; <paramref name="sprint"/> plays the loop faster.</summary>
        public void SetMoving(bool on, bool sprint = false)
        {
            moving = on;
            sprinting = on && sprint;
            Refresh();
        }

        /// <summary>
        /// The soldier fires a volley: the Shooting loop plays for <paramref name="seconds"/> (default
        /// <see cref="ShootingSeconds"/>), facing <paramref name="faceTowards"/> if given.
        /// </summary>
        public void PlayShooting(Vector3? faceTowards = null, float? seconds = null)
        {
            if (faceTowards.HasValue)
            {
                var flat = faceTowards.Value - transform.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.0025f) transform.rotation = Quaternion.LookRotation(flat);
            }
            shootingUntil = Time.time + (seconds ?? ShootingSeconds);
            if (Has(ShootTrigger)) animator.SetTrigger(ShootTrigger);
            Refresh();
        }

        /// <summary>Stops the Shooting loop now.</summary>
        public void StopShooting()
        {
            shootingUntil = -1f;
            Refresh();
        }

        private void Update()
        {
            if (shootingUntil >= 0f && Time.time >= shootingUntil) StopShooting();
        }

        private void Refresh()
        {
            var pose = moving ? SoldierPose.Moving : IsShooting ? SoldierPose.Shooting : SoldierPose.Standing;
            if (pose != Pose)
            {
                var from = Pose;
                Pose = pose;
                PoseChanged?.Invoke(from, pose);
                AnyPoseChanged?.Invoke(Soldier, from, pose);
            }
            Apply();
        }

        /// <summary>Sets the Animator's parameters to match the pose.</summary>
        private void Apply()
        {
            if (!searched) Rebind();
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            if (present.Contains(MovingParameter)) animator.SetBool(MovingParameter, Pose == SoldierPose.Moving);
            if (present.Contains(ShootingParameter)) animator.SetBool(ShootingParameter, Pose == SoldierPose.Shooting);
            if (present.Contains(MoveSpeedParameter)) animator.SetFloat(MoveSpeedParameter, sprinting ? SprintPlaybackSpeed : 1f);
        }

        /// <summary>An animation event from the model's clips (through <see cref="SoldierAnimationEvents"/>).</summary>
        public void Raise(string name)
        {
            if (name == "Footstep") Footstep?.Invoke();
            else if (name == "ShotFired") ShotFired?.Invoke();
            else AnimationEvent?.Invoke(name);
            AnyAnimationEvent?.Invoke(Soldier, name);
        }
    }
}
