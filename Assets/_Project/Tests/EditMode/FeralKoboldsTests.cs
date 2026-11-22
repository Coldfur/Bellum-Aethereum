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
    /// The Draconis Imperialis's Feral Kobolds (Infantry, only with Crown Princess X'tara): a Headtaker leading 9 Feral
    /// Kobolds with the Kobold Militiaman's stats but Move 25 m, Sharp Claws (Damage 2, Shots 4, Penetration 1, 2 m, Melee)
    /// and Adrenal Implant (damage reduction 2). Albino kobolds without weapons.
    /// </summary>
    public class FeralKoboldsTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();
        private static Faction Draconis => Catalog.Factions.ElementAt(1);
        private static UnitTemplate UnitNamed(string name) => Catalog.Available.Single(u => u.displayName == name);
        private static UnitTemplate Ferals => UnitNamed("Feral Kobolds");

        [Test]
        public void FeralKobolds_AreDraconisInfantryLedByAHeadtakerThatOnlyXtaraBrings()
        {
            var unit = Ferals;
            Assert.That(Draconis.Has(unit), Is.True);
            Assert.That(unit.role, Is.EqualTo(UnitRole.Infantry));
            Assert.That(unit.Size, Is.EqualTo(10));
            var headtaker = UnitNamed("Headtakers").members.Single().soldier;
            Assert.That(unit.leader.displayName, Is.EqualTo("Headtaker"));
            Assert.That(unit.leader, Is.Not.SameAs(headtaker), "a Headtaker of its own");
            Assert.That((unit.leader.health, unit.leader.armorLevel, unit.leader.accuracy, unit.leader.movementRange, unit.leader.prefab),
                Is.EqualTo((headtaker.health, headtaker.armorLevel, headtaker.accuracy, headtaker.movementRange, headtaker.prefab)), "the Headtakers' Headtaker");
            Assert.That(unit.leader.weapons, Is.EqualTo(headtaker.weapons));
            Assert.That(unit.leader.abilities, Is.EqualTo(headtaker.abilities));
            Assert.That(unit.leader.keywords.Select(k => k.displayName), Does.Contain("Swarm"), "Swarm, so the kobolds spread up to 10 m");
            Assert.That(headtaker.keywords.Select(k => k.displayName), Does.Not.Contain("Swarm"), "only this Headtaker");
            Assert.That(unit.members.Single().soldier.displayName, Is.EqualTo("Feral Kobold"));
            Assert.That(unit.members.Single().count, Is.EqualTo(9));
            Assert.That(unit.RequiredCommanders.Select(c => c.displayName), Is.EqualTo(new[] { "Crown Princess X'tara" }));
            Assert.That(unit.description, Does.StartWith("Custom ordered by Crown Princesses X'tara these kobolds are tailored for aggression"));
            Assert.That(ArmyRules.WhyCannotAdd(new List<UnitTemplate> { UnitNamed("Dragon Hierarch") }, unit, Draconis), Is.EqualTo("Needs Crown Princess X'tara in the army"));
        }

        [Test]
        public void TheyHaveTheMilitiamansStatsButMove25ClawsAndAnAdrenalImplant()
        {
            var militiaman = UnitNamed("Kobold Militia").members.Single().soldier;
            var f = Ferals.members.Single().soldier;
            Assert.That((f.health, f.armorLevel, f.accuracy, f.radius, f.height), Is.EqualTo((militiaman.health, militiaman.armorLevel, militiaman.accuracy, militiaman.radius, militiaman.height)));
            Assert.That(f.movementRange, Is.EqualTo(militiaman.movementRange + 5f));
            Assert.That(f.movementRange, Is.EqualTo(25f));
            Assert.That(f.keywords.Select(k => k.displayName), Is.EqualTo(militiaman.keywords.Select(k => k.displayName)));
            Assert.That(f.weapons.Select(w => w.displayName), Is.EqualTo(new[] { "Sharp Claws" }));
            Assert.That(f.abilities.Select(a => a.displayName), Is.EqualTo(new[] { "Adrenal Implant" }));
            var parts = f.prefab.GetComponentsInChildren<Renderer>();
            Assert.That(parts.Single(r => r.name == "Head").sharedMaterial.name, Is.EqualTo("Dragon_White"), "albino");
            Assert.That(parts.Any(r => r.name == "Rifle" || r.name == "Cap"), Is.False, "no weapon, no uniform cap");
            Assert.That(parts.Count(r => r.name == "Claw"), Is.EqualTo(4));
        }

        [Test]
        public void SharpClawsHaveTheGivenStats()
        {
            var claws = Ferals.members.Single().soldier.PrimaryWeapon;
            Assert.That((claws.baseDamage, claws.shots, claws.PenetrationValue, claws.accuracyBonus, claws.range), Is.EqualTo((2, 4, (int?)1, 0, 2f)));
            Assert.That(claws.keywords.Select(k => k.displayName), Is.EqualTo(new[] { "Melee" }));
        }

        [Test]
        public void TheAdrenalImplantGivesDamageReductionTwo()
        {
            var unit = ArmyDeployment.Spawn(Ferals, Side.AI, Vector3.zero, Quaternion.identity, "Ferals", null, Draconis);
            var enemy = ArmyDeployment.Spawn(UnitNamed("ISF Rifle Squad"), Side.Player, new Vector3(0f, 0f, -15f), Quaternion.identity, "Rifles", null, Catalog.Factions.First());
            try
            {
                var kobold = unit.LivingSoldiers.First(s => s.Template.displayName == "Feral Kobold");
                NearbyKeywords.Refresh(kobold, kobold.Position);
                Assert.That(kobold.HasKeyword("Adrenalized"), Is.True);
                var rifleman = enemy.LivingSoldiers.First();
                Assert.That(KeywordRules.Evaluate(rifleman, rifleman.WeaponFor(null), kobold).DamageReduction, Is.EqualTo(2));
                // An Assault Rifle (4 damage, penetration 1) against Armor 0: 150%, 6; then −2 = 4.
                Assert.That(Attack.MaxDamage(rifleman, rifleman.WeaponFor(null), kobold), Is.EqualTo(4));
                Assert.That(kobold.Move, Is.EqualTo(25f));
                Assert.That(kobold.Sprint, Is.EqualTo(50f));
            }
            finally
            {
                Object.DestroyImmediate(unit.gameObject);
                Object.DestroyImmediate(enemy.gameObject);
            }
        }
    }
}
