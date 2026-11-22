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
    /// The Sphinxian Republic's Sphinxian Weaver (Specialist): one Sphinxian (Health 5, Armor 0, Accuracy 100%, Move 10 m;
    /// Biological, Psionic) in white robes with a Psionic Amplifier, Psionic Revitalize (a friendly Biological soldier within
    /// 25 m, herself too, restores 5 health) and Psionic Shell (a friendly unit within 25 m: +1 Armor Level until the start of
    /// her next turn, sparkling purple).
    /// </summary>
    public class SphinxianWeaverTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();
        private static Faction Isf => Catalog.Factions.ElementAt(0);
        private static Faction Sphinxians => Catalog.Factions.ElementAt(3);
        private static UnitTemplate UnitNamed(string name) => Catalog.Available.Single(u => u.displayName == name);
        private static UnitTemplate Weaver => UnitNamed("Sphinxian Weaver");

        private readonly List<Unit> spawned = new List<Unit>();

        [SetUp]
        public void SetUp()
        {
            Turns.ResetCounter();
            Turns.StartNextTurn();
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

        [Test]
        public void TheWeaverIsALoneSphinxianSpecialist()
        {
            var unit = Weaver;
            Assert.That(Sphinxians.Has(unit), Is.True);
            Assert.That(unit.role, Is.EqualTo(UnitRole.Specialist));
            Assert.That(unit.Size, Is.EqualTo(1));
            Assert.That(unit.description, Does.StartWith("Sphinxian psionics can be used to mend wounds and project barriers to shield allies."));
        }

        [Test]
        public void SheHasTheGivenStatsWeaponAbilitiesAndWhiteRobes()
        {
            var s = Weaver.leader;
            Assert.That((s.health, s.armorLevel, s.accuracy, s.movementRange), Is.EqualTo((5, 0, 100, 10f)));
            Assert.That(s.keywords.Select(k => k.displayName), Is.EqualTo(new[] { "Biological", "Psionic" }));
            Assert.That(s.weapons.Select(w => w.displayName), Is.EqualTo(new[] { "Psionic Amplifier" }));
            Assert.That(s.abilities.Select(a => a.displayName), Is.EqualTo(new[] { "Psionic Revitalize", "Psionic Shell" }));
            var robe = s.prefab.transform.Find("Model/Robe");
            Assert.That(robe, Is.Not.Null);
            Assert.That(robe.GetComponent<Renderer>().sharedMaterial.name, Is.EqualTo("Weaver_White"), "white, not the faction colour");
        }

        [Test]
        public void RevitalizeHealsAWoundedBiologicalSoldierWithin25Metres()
        {
            var weaver = Spawn("Sphinxian Weaver", Side.Player, Vector3.zero, Sphinxians).Leader;
            var cohort = Spawn("Sphinxian Rifle Cohort", Side.Player, new Vector3(0f, 0f, 20f), Sphinxians);
            var revitalize = weaver.Abilities.Single(a => a.displayName == "Psionic Revitalize");
            var patient = cohort.LivingSoldiers.OrderBy(x => Measure.Between(weaver, x)).First();

            Assert.That(ActiveAbilities.WhyCannotUse(weaver, revitalize, patient), Does.Contain("full health"), "refused; not used up");
            patient.TakeDamage(4);
            Assert.That(ActiveAbilities.Use(weaver, revitalize, patient).Used, Is.True);
            Assert.That(patient.Health, Is.EqualTo(5), "not above starting health");

            weaver.TakeDamage(2);
            Assert.That(ActiveAbilities.WhyCannotUse(weaver, revitalize, weaver), Is.Not.Null, "once a turn");
            Turns.StartSideTurn(Side.AI);
            Turns.StartNextTurn();
            Assert.That(ActiveAbilities.Use(weaver, revitalize, weaver).Used, Is.True, "herself too");
            Assert.That(weaver.Health, Is.EqualTo(5));
        }

        [Test]
        public void RevitalizeRefusesTheDeadMachinesEnemiesAndTheFarAway()
        {
            var weaver = Spawn("Sphinxian Weaver", Side.Player, Vector3.zero, Sphinxians).Leader;
            var revitalize = weaver.Abilities.Single(a => a.displayName == "Psionic Revitalize");
            var tank = Spawn("Sagittarius MBT", Side.Player, new Vector3(8f, 0f, 0f), Isf).Leader;
            tank.TakeDamage(5);
            Assert.That(ActiveAbilities.WhyCannotUse(weaver, revitalize, tank), Is.Not.Null, "not Biological");
            var enemy = Spawn("ISF Rifle Squad", Side.AI, new Vector3(-8f, 0f, 0f), Isf, 180f).Leader;
            enemy.TakeDamage(2);
            Assert.That(ActiveAbilities.WhyCannotUse(weaver, revitalize, enemy), Is.Not.Null, "friendly only");
            var far = Spawn("Sphinxian Lady of War", Side.Player, new Vector3(0f, 0f, 30f), Sphinxians).Leader;
            far.TakeDamage(2);
            Assert.That(ActiveAbilities.WhyCannotUse(weaver, revitalize, far), Does.StartWith("Out of range"));
            var dead = Spawn("Sphinxian Lady of War", Side.Player, new Vector3(0f, 0f, 10f), Sphinxians).Leader;
            dead.Kill();
            Assert.That(ActiveAbilities.WhyCannotUse(weaver, revitalize, dead), Is.Not.Null, "the dead can't be healed");
        }

        [Test]
        public void PsionicShellGivesAUnitPlusOneArmorUntilHerNextTurn()
        {
            var weaver = Spawn("Sphinxian Weaver", Side.Player, Vector3.zero, Sphinxians).Leader;
            var cohort = Spawn("Sphinxian Rifle Cohort", Side.Player, new Vector3(0f, 0f, 20f), Sphinxians);
            var enemy = Spawn("ISF Rifle Squad", Side.AI, new Vector3(0f, 0f, 40f), Isf, 180f);
            var shell = weaver.Abilities.Single(a => a.displayName == "Psionic Shell");
            Assert.That(ActiveAbilities.WhyCannotUse(weaver, shell, targetUnit: enemy), Is.Not.Null, "friendly units only");
            var far = Spawn("Sphinxian Adept Cohort", Side.Player, new Vector3(30f, 0f, 0f), Sphinxians);
            Assert.That(ActiveAbilities.WhyCannotUse(weaver, shell, targetUnit: far), Does.StartWith("Out of range"));

            Assert.That(ActiveAbilities.Use(weaver, shell, targetUnit: cohort).Used, Is.True);
            Assert.That(cohort.LivingSoldiers.All(s => s.HasKeyword("Psionic Shell")), Is.True);
            var rifleman = enemy.LivingSoldiers.First();
            var target = cohort.LivingSoldiers.First();
            Assert.That(KeywordRules.Evaluate(rifleman, rifleman.WeaponFor(null), target).ArmorModifier, Is.EqualTo(1));
            Assert.That(KeywordLibrary.Get("Psionic Shell").sparkles, Is.True, "purple sparkles while it lasts");

            Turns.StartSideTurn(Side.AI);
            Assert.That(cohort.LivingSoldiers.All(s => s.HasKeyword("Psionic Shell")), Is.True, "protects through the enemy's turn");
            Turns.StartNextTurn();
            Assert.That(cohort.LivingSoldiers.Any(s => s.HasKeyword("Psionic Shell")), Is.False, "gone at her next turn");
        }
    }
}
