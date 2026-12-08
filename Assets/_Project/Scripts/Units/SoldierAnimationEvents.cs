using UnityEngine;

namespace Eldoria.Units
{
    /// <summary>
    /// Receives a soldier model's animation events. Unity calls animation event functions on the object that has the
    /// Animator, so <see cref="SoldierAnimation"/> puts this there and it passes each event on. In a clip (or an FBX's
    /// import settings, Animation tab, Events), add an event calling one of:
    ///   Footstep            a foot touches the ground (Moving loop)
    ///   ShotFired           the weapon fires: the muzzle flash frame (Shooting loop)
    ///   AnimEvent (string)  anything else, by name
    /// </summary>
    [DisallowMultipleComponent]
    public class SoldierAnimationEvents : MonoBehaviour
    {
        public SoldierAnimation Target { get; set; }

        private SoldierAnimation Find() => Target != null ? Target : Target = GetComponentInParent<SoldierAnimation>();

        public void Footstep() => Find()?.Raise("Footstep");
        public void ShotFired() => Find()?.Raise("ShotFired");
        public void AnimEvent(string name) => Find()?.Raise(string.IsNullOrEmpty(name) ? "AnimEvent" : name);
    }
}
