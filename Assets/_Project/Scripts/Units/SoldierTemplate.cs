using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Serialization;

namespace Eldoria.Units
{
    /// <summary>
    /// Template for a class of soldier (e.g. "Trooper", "Sergeant"): their stats, keywords and the weapons they carry.
    /// Unit templates say which soldier templates a unit is made of.
    /// </summary>
    [CreateAssetMenu(menuName = "Bellum Aethereum/Soldier Template", fileName = "NewSoldier", order = 1)]
    public class SoldierTemplate : ScriptableObject
    {
        public string displayName = "Soldier";

        [Tooltip("Model spawned for this soldier. Must have a Soldier component on its root; the visible model goes under a child (\"Model\"). An animated model's Animator sits on that child.")]
        public GameObject prefab;

        [Tooltip("Optional: the Animator Controller for this soldier's animated model (e.g. an Animator Override Controller of SoldierBase), used if the model's Animator has none. Placeholder models have no Animator and ignore it.")]
        public RuntimeAnimatorController animatorController;

        [Header("Stats")]
        [Tooltip("Damage the soldier can take before dying.")]
        [FormerlySerializedAs("maxHealth")]
        [Min(1)] public int health = 4;

        [Tooltip("Protection against hits (compared against the weapon's Penetration).")]
        [FormerlySerializedAs("armor")]
        [Min(0)] public int armorLevel;

        [Tooltip("Base chance to hit, in percent.")]
        [FormerlySerializedAs("aim")]
        [Range(0, 100)] public int accuracy = 65;

        [Tooltip("Normal move, in meters. Sprinting doubles it. Only the unit leader's value is used to move the unit.")]
        [FormerlySerializedAs("move")]
        [Min(0f)] public float movementRange = 10f;

        [Header("Keywords")]
        [Tooltip("Extra properties, e.g. Sniper or Robotic.")]
        public List<Keyword> keywords = new List<Keyword>();

        [Header("Abilities")]
        [Tooltip("Abilities every soldier of this class has, e.g. Lead from the front.")]
        public List<Ability> abilities = new List<Ability>();

        [Header("Weapons")]
        [Tooltip("Weapons every soldier of this class carries.")]
        public List<WeaponTemplate> weapons = new List<WeaponTemplate>();

        [Tooltip("The weapon used to shoot under normal conditions. Must be one of the weapons above; if empty, the first is used.")]
        public WeaponTemplate primaryWeapon;

        /// <summary>The primary weapon, or the first weapon if none (or an invalid one) is set.</summary>
        public WeaponTemplate PrimaryWeapon =>
            primaryWeapon != null && weapons.Contains(primaryWeapon) ? primaryWeapon : weapons.Find(w => w != null);

        [Header("Body (not a stat: physical size on the battlefield)")]
        [Tooltip("Radius of the space the soldier occupies, in meters (spacing/collision).")]
        [Min(0.05f)] public float radius = 0.35f;
        [Tooltip("Standing height, in meters.")]
        [Min(0.1f)] public float height = 1.8f;

        public bool HasKeyword(string name) => Keyword.Contains(keywords, name);

        [Tooltip("Equipment this soldier type always carries (on top of any chosen in the army builder).")]
        public List<Equipment> equipment = new List<Equipment>();

        [Header("Army builder options")]
        [Tooltip("Weapons this soldier type can swap in the army builder, and what for.")]
        public List<WeaponOption> weaponOptions = new List<WeaponOption>();
        [Tooltip("Standard equipment this soldier type can swap in the army builder, and what for.")]
        public List<EquipmentOption> equipmentSwaps = new List<EquipmentOption>();
        [Tooltip("Equipment this soldier type can be given in the army builder.")]
        public List<Equipment> equipmentOptions = new List<Equipment>();

        /// <summary>
        /// Every ability the soldier type has before any army builder choice: its own, those its standard equipment gives,
        /// and those its keywords (and its equipment's) give (e.g. Transport: Embark and Disembark). Each once.
        /// </summary>
        public List<Ability> AllAbilities()
        {
            var gear = (equipment ?? new List<Equipment>()).Where(e => e != null).ToList();
            var keywordList = keywords.Concat(gear.SelectMany(e => e.keywords)).Where(k => k != null);
            return abilities.Concat(gear.SelectMany(e => e.abilities)).Concat(keywordList.SelectMany(k => k.grantsAbilities))
                .Where(a => a != null).Distinct().ToList();
        }

        /// <summary>Does the army builder offer this soldier type any weapon or equipment swaps, or equipment?</summary>
        public bool HasOptions => (weaponOptions != null && weaponOptions.Any(o => o != null && o.IsValid))
                                  || (equipmentSwaps != null && equipmentSwaps.Any(o => o != null && o.IsValid))
                                  || (equipmentOptions != null && equipmentOptions.Any(e => e != null));

        private void OnValidate()
        {
            Keyword.RemoveDuplicates(keywords);
            if (primaryWeapon != null && !weapons.Contains(primaryWeapon))
                Debug.LogWarning($"{name}: primary weapon {primaryWeapon.displayName} isn't in the weapons list; the first weapon will be used.", this);
        }
    }
}
