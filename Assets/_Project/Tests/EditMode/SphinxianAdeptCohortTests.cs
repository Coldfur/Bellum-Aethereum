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
    /// The Sphinxian Republic's Sphinxian Adept Cohort (Infantry): a Sphinxian Instructrix and 9 Sphinxian Adepts (Health 5,
    /// Armor 0, Accuracy 100%, Move 10 m; Biological, Psionic), each with a Psionic Amplifier (Damage 5, Shots 1, Penetration X,
    /// Range 10 m; Psi Weapon: only Biological targets).
    /// </summary>
    public class SphinxianAdeptCohortTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();
        private static Faction Isf => Catalog.Factions.ElementAt(0);
        private static Faction Sphinxians => Catalog.Factions.ElementAt(3);
        private static UnitTemplate UnitNamed(string name) => Catalog.Available.Single(u => u.displayName == name);
        private static UnitTemplate Adepts => UnitNamed("Sphinxian Adept Cohort");

        private readonly List<Unit> spawned = new List<Unit>();

        [TearDown]
        public void TearDown()
        {
            foreach (var u in spawned) if (u != null) Object.DestroyImmediate(u.gameObject);
            spawned.Clear();
        }

        private Unit Spawn(string unit, Side side, Vector3 at, Faction faction, float yaw = 0f)
        {
            var u = ArmyDeployment.Spawn(UnitNamed(unit), side, at, Quaternion.Euler(0f, yaw, 0f), unit, null, faction);
            spawned.Add(u);
            return u;
        }

        [Test]
        public void TheAdeptCohortIsSphinxianInfantryOfTen()
        {
            var unit = Adepts;
            Assert.That(Sphinxians.Has(unit), Is.True);
            Assert.That(unit.role, Is.EqualTo(UnitRole.Infantry));
            Assert.That(unit.Size, Is.EqualTo(10));
            Assert.That(unit.leader.displayName, Is.EqualTo("Sphinxian Instructrix"));
            Assert.That(unit.members.Single().soldier.displayName, Is.EqualTo("Sphinxian Adept"));
            Assert.That(unit.members.Single().count, Is.EqualTo(9));
            Assert.That(unit.description, Does.StartWith("Taking the first steps of psionic mastery these students of The Violet Temple are led by a master to apply their training to the republic's foes."));
        }

        [Test]
        public void InstructrixAndAdeptsHaveTheGivenStatsAndLooks()
        {
            foreach (var s in Adepts.Roster().Distinct())
            {
                Assert.That((s.health, s.armorLevel, s.accuracy, s.movementRange), Is.EqualTo((5, 0, 100, 10f)), s.displayName);
                Assert.That(s.keywords.Select(k => k.displayName), Is.EqualTo(new[] { "Biological", "Psionic" }));
                Assert.That(s.weapons.Select(w => w.displayName), Is.EqualTo(new[] { "Psionic Amplifier" }));
                var parts = s.prefab.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
                Assert.That(parts, Does.Contain("Skirt").And.Contain("Backpack"), s.displayName);
                Assert.That(parts, Does.Not.Contain("Breastplate").And.Not.Contain("Rifle"), "no armor, no rifle");
            }
            Assert.That(Adepts.leader.prefab.transform.Find("Model/Robe"), Is.Not.Null, "the Instructrix wears a robe");
            Assert.That(Adepts.members.Single().soldier.prefab.transform.Find("Model/Robe"), Is.Null);
        }

        [Test]
        public void ThePsionicAmplifierHasTheGivenStats()
        {
            var amp = Adepts.leader.PrimaryWeapon;
            Assert.That((amp.baseDamage, amp.shots, amp.PenetrationValue, amp.accuracyBonus, amp.range), Is.EqualTo((5, 1, (int?)null, 0, 10f)), "Penetration X");
            Assert.That(amp.keywords.Select(k => k.displayName), Is.EqualTo(new[] { "Psi Weapon" }));
            Assert.That(KeywordLibrary.Get("Psi Weapon").appliesTo, Is.EqualTo(KeywordTarget.Weapon));
        }

        [Test]
        public void PsiWeaponsOnlyHitBiologicalTargets()
        {
            var adepts = Spawn("Sphinxian Adept Cohort", Side.Player, new Vector3(0f, 0f, -4f), Sphinxians);
            var rifles = Spawn("ISF Rifle Squad", Side.AI, new Vector3(-6f, 0f, 4f), Isf, 180f);
            var tank = Spawn("Sagittarius MBT", Side.AI, new Vector3(6f, 0f, 4f), Isf, 180f);
            var adept = adepts.LivingSoldiers.First();
            var amp = adept.WeaponFor(null);
            Assert.That(KeywordRules.Evaluate(adept, amp, tank.Leader).NoEffect, Is.True, "a machine: no effect");
            Assert.That(UnitShooting.SoldiersAbleToShoot(adepts, tank), Is.EqualTo(0), "so the volley is refused");
            var rifleman = rifles.LivingSoldiers.First();
            Assert.That(KeywordRules.Evaluate(adept, amp, rifleman).NoEffect, Is.False);
            Assert.That(Attack.MaxDamage(adept, amp, rifleman), Is.EqualTo(5), "full damage whatever the armor");
        }
    }
}
