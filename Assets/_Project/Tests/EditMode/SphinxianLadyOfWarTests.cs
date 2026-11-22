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
    /// The Sphinxian Republic's Sphinxian Lady of War (Commander): one Sphinxian (Health 5, Armor 1, Accuracy 75%, Move 10 m;
    /// Biological, Psionic) with a Gauss Pistol (Damage 1, Penetration 4, 15 m), Aura of Command (Lead from the front by
    /// another name) and Psionic Guidance (a friendly unit within 25 m: its next volley this turn always hits).
    /// </summary>
    public class SphinxianLadyOfWarTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();
        private static Faction Isf => Catalog.Factions.ElementAt(0);
        private static Faction Sphinxians => Catalog.Factions.ElementAt(3);
        private static UnitTemplate UnitNamed(string name) => Catalog.Available.Single(u => u.displayName == name);
        private static UnitTemplate Lady => UnitNamed("Sphinxian Lady of War");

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
        public void TheLadyOfWarIsTheRepublicsCommander()
        {
            var unit = Lady;
            Assert.That(Sphinxians.Has(unit), Is.True);
            Assert.That(unit.role, Is.EqualTo(UnitRole.Commander));
            Assert.That(unit.Size, Is.EqualTo(1));
            Assert.That(unit.description, Does.StartWith("The Sphinxian field commander. the Lady of War uses her combat experience and psionic support to lead her forces to victory."));
            Assert.That(ArmyBuilderScreen.FactionCanFieldArmy(Catalog, Sphinxians), Is.True, "the Republic can field an army now");
            for (int seed = 0; seed < 20; seed++)
            {
                var army = ArmyRules.RandomArmy(Catalog.UnitsFor(Sphinxians), new System.Random(seed));
                Assert.That(ArmyRules.Problems(army, Sphinxians), Is.Empty, $"seed {seed}");
                Assert.That(army.First(), Is.SameAs(unit));
            }
        }

        [Test]
        public void SheHasTheGivenStatsWeaponAndAbilities()
        {
            var s = Lady.leader;
            Assert.That((s.health, s.armorLevel, s.accuracy, s.movementRange), Is.EqualTo((5, 1, 75, 10f)));
            Assert.That(s.keywords.Select(k => k.displayName), Is.EqualTo(new[] { "Biological", "Psionic" }));
            Assert.That(s.abilities.Select(a => a.displayName), Is.EqualTo(new[] { "Aura of Command", "Psionic Guidance" }));
            var pistol = s.PrimaryWeapon;
            Assert.That(pistol.displayName, Is.EqualTo("Gauss Pistol"));
            Assert.That((pistol.baseDamage, pistol.shots, pistol.PenetrationValue, pistol.accuracyBonus, pistol.range), Is.EqualTo((1, 1, (int?)4, 0, 15f)));
            Assert.That(pistol.keywords, Is.Empty);
            var parts = s.prefab.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
            Assert.That(parts, Does.Contain("Gauss Pistol"));
            Assert.That(parts, Does.Not.Contain("Rifle"), "a pistol, not the rifle");
        }

        [Test]
        public void AuraOfCommandIsLeadFromTheFrontByAnotherName()
        {
            var aura = Lady.leader.abilities.Single(a => a.displayName == "Aura of Command");
            var lead = UnitNamed("Field Commander").leader.abilities.Single(a => a.displayName == "Lead from the front");
            Assert.That((aura.kind, aura.grantsNearby, aura.radius, aura.affects, aura.includeSelf),
                Is.EqualTo((lead.kind, lead.grantsNearby, lead.radius, lead.affects, lead.includeSelf)));
        }

        [Test]
        public void PsionicGuidanceMakesTheNextVolleyHitThenWearsOff()
        {
            var lady = Spawn("Sphinxian Lady of War", Side.Player, new Vector3(0f, 0f, -20f), Sphinxians).Leader;
            var cohort = Spawn("Sphinxian Rifle Cohort", Side.Player, new Vector3(0f, 0f, -8f), Sphinxians);
            var enemy = Spawn("ISF Rifle Squad", Side.AI, new Vector3(0f, 0f, 8f), Isf, 180f);
            var guidance = lady.Abilities.Single(a => a.displayName == "Psionic Guidance");

            var far = Spawn("Sphinxian Rifle Cohort", Side.Player, new Vector3(25f, 0f, 20f), Sphinxians);
            Assert.That(ActiveAbilities.WhyCannotUse(lady, guidance, targetUnit: far), Does.StartWith("Out of range"), "more than 25 m away");
            Assert.That(ActiveAbilities.WhyCannotUse(lady, guidance, targetUnit: enemy), Is.Not.Null, "friendly units only");

            Assert.That(ActiveAbilities.Use(lady, guidance, targetUnit: cohort).Used, Is.True);
            Assert.That(cohort.LivingSoldiers.All(s => s.HasKeyword("Psionically Guided")), Is.True);

            var volley = UnitShooting.Resolve(cohort, enemy, false, new System.Random(7));
            Assert.That(volley.ShotsTaken, Is.GreaterThan(0));
            Assert.That(volley.Hits, Is.EqualTo(volley.ShotsTaken), "every shot hits");
            Assert.That(cohort.LivingSoldiers.Any(s => s.HasKeyword("Psionically Guided")), Is.False, "spent on that volley");
        }

        [Test]
        public void UnusedGuidanceWearsOffAtHerNextTurn()
        {
            var lady = Spawn("Sphinxian Lady of War", Side.Player, new Vector3(0f, 0f, -20f), Sphinxians).Leader;
            var cohort = Spawn("Sphinxian Rifle Cohort", Side.Player, new Vector3(0f, 0f, -8f), Sphinxians);
            var guidance = lady.Abilities.Single(a => a.displayName == "Psionic Guidance");
            ActiveAbilities.Use(lady, guidance, targetUnit: cohort);
            Turns.StartSideTurn(Side.AI);
            Turns.StartNextTurn();
            Assert.That(cohort.LivingSoldiers.Any(s => s.HasKeyword("Psionically Guided")), Is.False);
        }
    }
}
