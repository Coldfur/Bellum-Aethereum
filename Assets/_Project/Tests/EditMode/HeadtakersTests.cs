using System.Collections.Generic;
using System.Linq;
using Eldoria.Gameplay;
using Eldoria.Rules;
using Eldoria.Terrain;
using Eldoria.Units;
using NUnit.Framework;
using UnityEngine;

namespace Eldoria.Tests
{
    /// <summary>
    /// The Draconis Imperialis's Headtakers (Heavy Support, only with Crown Princess X'tara): a Headtaker Sergeant and 4
    /// Headtakers with the Dragonborn Footman's stats, Energy Spears (Damage 5, Penetration 7, +50%, 2 m, Melee) and
    /// Combat Stimulants (damage reduction 1). White Dragonborn with red eyes and glowing blue spears.
    /// </summary>
    public class HeadtakersTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();
        private static Faction Draconis => Catalog.Factions.ElementAt(1);
        private static UnitTemplate UnitNamed(string name) => Catalog.Available.Single(u => u.displayName == name);
        private static UnitTemplate Headtakers => UnitNamed("Headtakers");

        [Test]
        public void HeadtakersAreDraconisHeavySupportThatOnlyXtaraBrings()
        {
            var unit = Headtakers;
            Assert.That(Draconis.Has(unit), Is.True);
            Assert.That(unit.role, Is.EqualTo(UnitRole.HeavySupport));
            Assert.That(unit.Size, Is.EqualTo(5));
            Assert.That(unit.leader.displayName, Is.EqualTo("Headtaker Sergeant"));
            Assert.That(unit.members.Single().soldier.displayName, Is.EqualTo("Headtaker"));
            Assert.That(unit.members.Single().count, Is.EqualTo(4));
            Assert.That(unit.RequiredCommanders.Select(c => c.displayName), Is.EqualTo(new[] { "Crown Princess X'tara" }));
            Assert.That(unit.description, Does.StartWith("These Dragonborn have been custom engineered for X'tara using her DNA."));

            var hierarch = UnitNamed("Dragon Hierarch");
            Assert.That(ArmyRules.WhyCannotAdd(new List<UnitTemplate> { hierarch }, unit, Draconis), Is.EqualTo("Needs Crown Princess X'tara in the army"));
            Assert.That(ArmyRules.WhyCannotAdd(new List<UnitTemplate> { UnitNamed("Crown Princess X'tara") }, unit, Draconis), Is.Null);
        }

        [Test]
        public void TheyHaveTheFootmansStatsAnEnergySpearAndCombatStimulants()
        {
            var footman = UnitNamed("Dragonborn Squad").members.Single().soldier;
            foreach (var s in Headtakers.Roster().Distinct())
            {
                Assert.That((s.health, s.armorLevel, s.accuracy, s.movementRange, s.radius, s.height),
                    Is.EqualTo((footman.health, footman.armorLevel, footman.accuracy, footman.movementRange, footman.radius, footman.height)), s.displayName);
                Assert.That(s.keywords.Select(k => k.displayName), Is.EqualTo(footman.keywords.Select(k => k.displayName)));
                Assert.That(s.weapons.Select(w => w.displayName), Is.EqualTo(new[] { "Energy Spear" }));
                Assert.That(s.abilities.Select(a => a.displayName), Is.EqualTo(new[] { "Combat Stimulants" }));
                var parts = s.prefab.GetComponentsInChildren<Renderer>();
                Assert.That(parts.Single(r => r.name == "Torso").sharedMaterial.name, Is.EqualTo("Dragon_White"), "white Dragonborn");
                Assert.That(parts.Where(r => r.name == "Eye").All(r => r.sharedMaterial.name == "Dragon_Red_Eye"), Is.True, "red eyes");
                Assert.That(parts.Single(r => r.name == "Energy Blade").sharedMaterial.name, Is.EqualTo("Energy_Blade"), "a glowing blue spear head");
            }
        }

        [Test]
        public void TheEnergySpearHasTheGivenStats()
        {
            var spear = Headtakers.leader.PrimaryWeapon;
            Assert.That((spear.baseDamage, spear.shots, spear.PenetrationValue, spear.accuracyBonus, spear.range), Is.EqualTo((5, 1, (int?)7, 50, 2f)));
            Assert.That(spear.keywords.Select(k => k.displayName), Is.EqualTo(new[] { "Melee" }));
            foreach (var tank in new[] { "Sagittarius MBT", "Stinger Heavy Robot", "Tyrant Hover-tank" })
                Assert.That(ArmorPenetration.Resolve(5, 7, UnitNamed(tank).leader.armorLevel).Damage, Is.EqualTo(7), $"skewers a {tank}");
        }

        [Test]
        public void CombatStimulantsGiveEachHeadtakerDamageReductionOne()
        {
            var unit = ArmyDeployment.Spawn(Headtakers, Side.AI, Vector3.zero, Quaternion.identity, "Headtakers", null, Draconis);
            var enemy = ArmyDeployment.Spawn(UnitNamed("ISF Rifle Squad"), Side.Player, new Vector3(0f, 0f, -12f), Quaternion.identity, "Rifles", null, Catalog.Factions.First());
            try
            {
                var headtaker = unit.LivingSoldiers.Last();
                NearbyKeywords.Refresh(headtaker, headtaker.Position);
                Assert.That(headtaker.HasKeyword("Stimulated"), Is.True);
                var rifleman = enemy.LivingSoldiers.First();
                var outcome = KeywordRules.Evaluate(rifleman, rifleman.WeaponFor(null), headtaker);
                Assert.That(outcome.DamageReduction, Is.EqualTo(1));
                // An Assault Rifle (4 damage, penetration 1) against Armor 2: half, 2; then −1 = 1.
                Assert.That(Attack.MaxDamage(rifleman, rifleman.WeaponFor(null), headtaker), Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(unit.gameObject);
                Object.DestroyImmediate(enemy.gameObject);
            }
        }
    }
}
