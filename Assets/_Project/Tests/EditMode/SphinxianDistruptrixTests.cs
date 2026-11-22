using System.Collections.Generic;
using System.Linq;
using Eldoria.Gameplay;
using Eldoria.Rules;
using Eldoria.Units;
using NUnit.Framework;
using UnityEngine;

namespace Eldoria.Tests
{
    /// <summary>
    /// The Sphinxian Republic's Sphinxian Distruptrix (Specialist): one Sphinxian (Health 5, Armor 0, Accuracy 100%, Move 10 m;
    /// Biological, Psionic) with a Psionic Amplifier and Psionic Blades (5 × 2, Penetration X, 2 m; Melee, Psi Weapon), and
    /// Psionic Shock (aimed: 15 unmitigated damage to an enemy Biological soldier within 15 m), Psionic Disruption (an enemy
    /// unit within 15 m: 3 damage to each Biological soldier and −50% accuracy) and Psionic Warp (any unit within 15 m, friend
    /// or foe, moved to a valid spot).
    /// </summary>
    public class SphinxianDistruptrixTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();
        private static Faction Isf => Catalog.Factions.ElementAt(0);
        private static Faction Draconis => Catalog.Factions.ElementAt(1);
        private static Faction Sphinxians => Catalog.Factions.ElementAt(3);
        private static UnitTemplate UnitNamed(string name) => Catalog.Available.Single(u => u.displayName == name);
        private static UnitTemplate Distruptrix => UnitNamed("Sphinxian Distruptrix");

        private readonly List<Unit> spawned = new List<Unit>();

        [SetUp]
        public void SetUp()
        {
            Turns.ResetCounter();
            Turns.StartNextTurn();
            Core.GameRandom.Seed(1);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var u in spawned) if (u != null) Object.DestroyImmediate(u.gameObject);
            spawned.Clear();
            Turns.ResetCounter();
        }

        private Unit Spawn(string unit, Side side, Vector3 at, Faction faction, float yaw = 0f)
        {
            var u = ArmyDeployment.Spawn(UnitNamed(unit), side, at, Quaternion.Euler(0f, yaw, 0f), unit, null, faction);
            spawned.Add(u);
            return u;
        }

        private static Ability AbilityNamed(Soldier s, string name) => s.Abilities.Single(a => a.displayName == name);

        [Test]
        public void TheDistruptrixIsALoneSphinxianSpecialist()
        {
            var unit = Distruptrix;
            Assert.That(Sphinxians.Has(unit), Is.True);
            Assert.That(unit.role, Is.EqualTo(UnitRole.Specialist));
            Assert.That(unit.Size, Is.EqualTo(1));
            Assert.That(unit.description, Does.StartWith("The Apex of Sphinxian psionics the Distruptrix is capable of incredible feats of psionic power and will not hesitate to use them."));
        }

        [Test]
        public void SheHasTheGivenStatsWeaponsAbilitiesAndLooks()
        {
            var s = Distruptrix.leader;
            Assert.That((s.health, s.armorLevel, s.accuracy, s.movementRange), Is.EqualTo((5, 0, 100, 10f)));
            Assert.That(s.keywords.Select(k => k.displayName), Is.EqualTo(new[] { "Biological", "Psionic" }));
            Assert.That(s.weapons.Select(w => w.displayName), Is.EqualTo(new[] { "Psionic Amplifier", "Psionic Blades" }));
            Assert.That(s.abilities.Select(a => a.displayName), Is.EqualTo(new[] { "Psionic Shock", "Psionic Disruption", "Psionic Warp" }));
            var blades = s.weapons[1];
            Assert.That((blades.baseDamage, blades.shots, blades.PenetrationValue, blades.accuracyBonus, blades.range), Is.EqualTo((5, 2, (int?)null, 0, 2f)));
            Assert.That(blades.keywords.Select(k => k.displayName), Is.EqualTo(new[] { "Melee", "Psi Weapon" }));
            var parts = s.prefab.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
            Assert.That(parts, Does.Contain("Robe").And.Contain("Blindfold").And.Contain("Backpack"));
            Assert.That(parts.Count(n => n == "Psionic Blade"), Is.EqualTo(2), "a blade from each wrist");
        }

        [Test]
        public void TheBladesAreUsedWhenAnEnemyIsWithin2Metres()
        {
            var d = Spawn("Sphinxian Distruptrix", Side.Player, Vector3.zero, Sphinxians).Leader;
            Spawn("ISF Rifle Squad", Side.AI, new Vector3(0f, 0f, 1.2f), Isf, 180f);
            Assert.That(d.WeaponFor(null).Name, Is.EqualTo("Psionic Blades"));
        }

        [Test]
        public void PsionicShockDoes15UnmitigatedDamageToABiologicalEnemy()
        {
            var d = Spawn("Sphinxian Distruptrix", Side.Player, Vector3.zero, Sphinxians).Leader;
            var shock = AbilityNamed(d, "Psionic Shock");
            var headtakers = Spawn("Headtakers", Side.AI, new Vector3(0f, 0f, 10f), Draconis, 180f);
            var target = headtakers.Leader;
            Terrain.NearbyKeywords.RefreshAll();   // auras such as Combat Stimulants
            Assert.That(target.HasKeyword("Stimulated"), Is.True, "Combat Stimulants: damage reduction 1");
            var weapon = d.AbilityWeapon(shock.attackWeapon);
            Assert.That(Attack.MaxDamage(d, weapon, target), Is.EqualTo(15), "no armor, no damage reduction");

            var tank = Spawn("Sagittarius MBT", Side.AI, new Vector3(6f, 0f, 6f), Isf, 180f).Leader;
            Assert.That(ActiveAbilities.WhyCannotUse(d, shock, tank), Is.Not.Null, "machines are beyond it");
            var far = Spawn("ISF Rifle Squad", Side.AI, new Vector3(-8f, 0f, 16f), Isf, 180f).Leader;
            Assert.That(ActiveAbilities.WhyCannotUse(d, shock, far), Does.StartWith("Out of range"));

            var result = ActiveAbilities.Use(d, shock, target);
            Assert.That(result.Used, Is.True);
            Assert.That(result.Attacks.Single().Hit, Is.True, "100% accuracy, in the open");
            Assert.That(target.IsAlive, Is.False, "15 damage against 10 health");
        }

        [Test]
        public void PsionicDisruptionHurtsEveryBiologicalSoldierAndSpoilsTheirAim()
        {
            var d = Spawn("Sphinxian Distruptrix", Side.Player, Vector3.zero, Sphinxians).Leader;
            var disruption = AbilityNamed(d, "Psionic Disruption");
            var squad = Spawn("ISF Rifle Squad", Side.AI, new Vector3(0f, 0f, 12f), Isf, 180f);
            var friends = Spawn("Sphinxian Rifle Cohort", Side.Player, new Vector3(6f, 0f, 0f), Sphinxians);
            Assert.That(ActiveAbilities.WhyCannotUse(d, disruption, targetUnit: friends), Is.Not.Null, "enemies only");
            var tank = Spawn("Sagittarius MBT", Side.AI, new Vector3(-8f, 0f, 6f), Isf, 180f);
            Assert.That(ActiveAbilities.WhyCannotUse(d, disruption, targetUnit: tank), Does.Contain("no Biological"));

            Assert.That(ActiveAbilities.Use(d, disruption, targetUnit: squad).Used, Is.True);
            Assert.That(squad.LivingSoldiers.Count(), Is.EqualTo(10));
            Assert.That(squad.LivingSoldiers.All(s => s.Health == s.MaxHealth - 3), Is.True, "3 damage whatever the armor");
            Assert.That(squad.LivingSoldiers.All(s => s.HasKeyword("Psionically Disrupted")), Is.True);
            var rifleman = squad.LivingSoldiers.First();
            var mods = KeywordRules.Evaluate(rifleman, rifleman.WeaponFor(null), friends.Leader).AccuracyModifiers;
            Assert.That(mods.Any(m => m.Source == "Psionically Disrupted"), Is.True, "−50% accuracy");

            Turns.StartSideTurn(Side.AI);
            Assert.That(squad.LivingSoldiers.All(s => s.HasKeyword("Psionically Disrupted")), Is.True, "through the enemy's turn");
            Turns.StartNextTurn();
            Assert.That(squad.LivingSoldiers.Any(s => s.HasKeyword("Psionically Disrupted")), Is.False, "gone at her next turn");
        }

        [Test]
        public void PsionicWarpMovesAnyUnitWithin15MetresToAValidSpot()
        {
            var d = Spawn("Sphinxian Distruptrix", Side.Player, Vector3.zero, Sphinxians).Leader;
            var warp = AbilityNamed(d, "Psionic Warp");
            var enemy = Spawn("ISF Rifle Squad", Side.AI, new Vector3(0f, 0f, 12f), Isf, 180f);
            var far = Spawn("Sphinxian Rifle Cohort", Side.Player, new Vector3(25f, 0f, 0f), Sphinxians);
            Assert.That(ActiveAbilities.WhyCannotUse(d, warp, targetUnit: far, targetPoint: new Vector3(0f, 0f, -20f)), Does.StartWith("Out of range"));
            Assert.That(ActiveAbilities.WhyCannotUse(d, warp, targetUnit: enemy), Is.EqualTo(ActiveAbilities.WarpChooseSpot), "a unit, then a spot");
            Assert.That(ActiveAbilities.WhyCannotUse(d, warp, targetUnit: enemy, targetPoint: new Vector3(25f, 0f, 0f)), Does.Contain("occupied"),
                "can't land on another unit");

            // Friend or foe: the enemy squad is thrown 30 m away, formation and all.
            var before = enemy.LivingSoldiers.Select(s => s.Position).ToList();
            var spot = new Vector3(-20f, 0f, -20f);
            var shift = spot - enemy.Leader.Position;
            Assert.That(ActiveAbilities.Use(d, warp, targetUnit: enemy, targetPoint: spot).Used, Is.True);
            var after = enemy.LivingSoldiers.Select(s => s.Position).ToList();
            Assert.That(Measure.Horizontal(enemy.Leader.Position, spot), Is.LessThan(0.01f), "the leader on the spot");
            for (int i = 0; i < before.Count; i++)
                Assert.That(Measure.Horizontal(after[i], before[i] + shift), Is.LessThan(0.01f), "formation kept");

            // Her own unit too (next turn: once a turn).
            Turns.StartSideTurn(Side.AI);
            Turns.StartNextTurn();
            Assert.That(ActiveAbilities.Use(d, warp, targetUnit: d.Unit, targetPoint: new Vector3(10f, 0f, 10f)).Used, Is.True);
            Assert.That(Measure.Horizontal(d.Position, new Vector3(10f, 0f, 10f)), Is.LessThan(0.01f));
        }
    }
}
