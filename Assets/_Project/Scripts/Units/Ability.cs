using System.Collections.Generic;
using UnityEngine;

namespace Eldoria.Units
{
    public enum AbilityKind
    {
        /// <summary>Always in effect; the player doesn't activate it.</summary>
        Passive,
        /// <summary>The player chooses to use it, picking a target.</summary>
        Active
    }

    /// <summary>Which soldiers an ability affects or may target, relative to the soldier who has the ability.</summary>
    public enum AuraAffects
    {
        Allies,
        Enemies,
        Everyone
    }

    /// <summary>What an active ability is aimed at.</summary>
    public enum AbilityTarget
    {
        /// <summary>One soldier.</summary>
        Soldier,
        /// <summary>A whole unit: every soldier in it is affected.</summary>
        Unit,
        /// <summary>A spot on the ground (e.g. Frag Grenade): an area attack centred there.</summary>
        Point,
        /// <summary>No target: the user's own unit (e.g. Disembark).</summary>
        Self
    }

    /// <summary>What a transport ability does (see <see cref="Ability.transport"/>).</summary>
    public enum TransportAction
    {
        None,
        /// <summary>A friendly unit within the ability's range (measured from the transport's hull) boards the transport.</summary>
        Embark,
        /// <summary>The unit aboard gets out inside the transport and starts its move at once, leader first.</summary>
        Disembark
    }

    /// <summary>
    /// An ability a soldier has (from their template).
    ///  - Passive auras (e.g. "Lead from the front") grant a keyword to soldiers within a radius of the soldier who has
    ///    the ability; the keyword carries the effect.
    ///  - Active abilities (e.g. "Divine Healing") are used by the player on a target soldier or unit within range:
    ///    they can restore health and/or give a keyword (e.g. Divine Sanctuary: +1 armor).
    /// All distances are horizontal, ignoring height.
    /// </summary>
    [CreateAssetMenu(menuName = "Bellum Aethereum/Ability", fileName = "NewAbility", order = 5)]
    public class Ability : ScriptableObject
    {
        public string displayName = "Ability";
        [TextArea] public string description;
        public AbilityKind kind = AbilityKind.Passive;

        [Tooltip("What kind of ability this is, e.g. Spell (a Spell can't be cast if the soldier's unit sprinted this turn).")]
        public List<Keyword> keywords = new List<Keyword>();

        [Tooltip("Passive: who the aura affects. Active: who can be targeted.")]
        public AuraAffects affects = AuraAffects.Allies;
        [Tooltip("Passive: whether the soldier with the ability is affected too. Active: whether they can target themself (or their own unit).")]
        public bool includeSelf = true;

        [Header("Aura (passive)")]
        [Tooltip("Keyword given to soldiers within Radius of the soldier with this ability.")]
        public Keyword grantsNearby;
        [Tooltip("Meters, measured horizontally from the soldier with this ability.")]
        [Min(0f)] public float radius = 15f;
        [Tooltip("Only soldiers with this keyword are affected by the aura (e.g. Biological). Empty = no requirement.")]
        public Keyword auraMustHave;

        [Header("Active")]
        public AbilityTarget targets = AbilityTarget.Soldier;
        [Tooltip("Meters, horizontally, from the user to the target soldier (or the closest soldier of the target unit).")]
        [Min(0f)] public float range = 25f;
        [Tooltip("A target soldier must have this keyword (e.g. Biological for healing). Empty = no requirement.")]
        public Keyword targetMustHave;
        [Tooltip("Health restored to the target (not above their starting health).")]
        [Min(0)] public int heal;
        [Tooltip("Active, on a soldier or a unit: each soldier affected gains this much temporary health, on top of its health " +
                 "(damage takes it first; it doesn't stack: a soldier keeps the larger amount). 0: none.")]
        [Min(0)] public int temporaryHealth;
        [Tooltip("Temporary health wears off at the start of the user's next turn. Off: it lasts until used up.")]
        public bool temporaryHealthUntilNextTurn;
        [Tooltip("Keyword given to the target soldier, or every soldier of the target unit.")]
        public Keyword grantsKeyword;
        [Tooltip("The granted keyword wears off at the start of the next turn (otherwise it lasts until removed).")]
        public bool grantUntilNextTurn = true;
        [Tooltip("How many times a soldier can use this ability each turn.")]
        [Min(1)] public int usesPerTurn = 1;
        [Tooltip("How many times a unit can use this ability in a whole battle, shared by all its soldiers. 0 = no limit. " +
                 "Only limits like this are shown to the player.")]
        [Min(0)] public int usesPerBattle;

        [Header("Area attack (target: Point)")]
        [Tooltip("Every soldier within this many meters (horizontally) of the chosen spot is attacked - friend or foe.")]
        [Min(0f)] public float areaRadius = 2.5f;
        [Tooltip("The weapon the area attack uses: its Base Damage, Penetration and keywords (e.g. Frag Grenade: 2, 0, Explosive). " +
                 "No hit roll: everyone in the area is hit. Cover doesn't protect; armor does.")]
        public WeaponTemplate areaWeapon;

        [Header("Presentation")]
        [Tooltip("Played once when the ability is used successfully (not when a target is refused).")]
        public AudioClip castSound;

        public bool IsAura => kind == AbilityKind.Passive && grantsNearby != null;
        public bool IsActive => kind == AbilityKind.Active;
        public bool IsAreaAttack => targets == AbilityTarget.Point && areaWeapon != null;

        [Tooltip("Self-targeted: the user detonates itself. An explosion of Area Weapon centred on the user, out to Area Radius " +
                 "(friend or foe), then the user dies. A soldier that detonated itself doesn't explode again on death.")]
        public bool detonatesUser;

        /// <summary>The user blows itself up (e.g. Absolution): an area attack centred on it, then it dies.</summary>
        public bool IsSelfDetonation => kind == AbilityKind.Active && targets == AbilityTarget.Self && detonatesUser && areaWeapon != null;

        [Tooltip("Targets a soldier: an aimed attack with this weapon (e.g. a Rocket Launcher, Fireball): range and sight, " +
                 "keywords, hit roll, penetration; the weapon's range applies. Targets a unit: every soldier of the unit (that " +
                 "has Target Must Have, if set) is hit with it - no hit roll, no line of sight needed (e.g. Firestorm).")]
        public WeaponTemplate attackWeapon;

        /// <summary>An aimed attack on one soldier with a weapon (e.g. the Tank Hunter Team's Rocket Launcher).</summary>
        public bool IsAimedAttack => kind == AbilityKind.Active && targets == AbilityTarget.Soldier && attackWeapon != null;

        [Tooltip("Passive: this keyword has no effect on the holder's weapons (e.g. Stabilizers nullify Deployed).")]
        public Keyword nullifiesKeyword;

        /// <summary>An attack on every soldier of a unit with a weapon (e.g. the Battle Mage's Firestorm).</summary>
        public bool IsUnitAttack => kind == AbilityKind.Active && targets == AbilityTarget.Unit && attackWeapon != null;

        [Header("Targeting")]
        [Tooltip("Target: Unit or Soldier. No range limit (the range is ignored).")]
        public bool unlimitedRange;
        [Tooltip("Target: Unit. The user must be able to see at least one of the unit's soldiers (as for shooting).")]
        public bool needsLineOfSight;

        [Header("Warp")]
        [Tooltip("Target: Unit. The player then picks a spot: the whole unit is moved there at once, keeping its formation " +
                 "(the leader on the spot). Every soldier must have somewhere to stand, inside the battlefield, clear of others. " +
                 "It isn't a move: the unit's own move and action this turn aren't affected.")]
        public bool warpsTarget;

        /// <summary>Moves a unit to a chosen spot (e.g. Psionic Warp): target a unit, then a spot.</summary>
        public bool IsWarp => kind == AbilityKind.Active && targets == AbilityTarget.Unit && warpsTarget;

        [Header("Transport")]
        [Tooltip("Embark: a friendly unit within range boards this transport (target: Unit). Disembark: the unit aboard gets " +
                 "out and moves at once (target: Self).")]
        public TransportAction transport = TransportAction.None;

        public bool HasKeyword(string name) => Keyword.Contains(keywords, name);

        /// <summary>Spells can't be cast by a soldier whose unit sprinted this turn.</summary>
        public bool IsSpell => HasKeyword(KeywordLibrary.Spell);

        private void OnValidate() => Keyword.RemoveDuplicates(keywords);
    }
}
