using System.Linq;
using Eldoria.Gameplay;
using Eldoria.Rules;
using Eldoria.Units;
using NUnit.Framework;
using UnityEngine;

namespace Eldoria.Tests
{
    /// <summary>
    /// The Sphinxian Republic's Sphinxian Rifle Cohort (Infantry): a Sphinxian Matron and 9 Sphinxian Riflemaidens (Health 5,
    /// Armor 1, Accuracy 75%, Move 10 m; Biological, Psionic), each with a Gauss Rifle (Damage 2, Shots 1, Penetration 4,
    /// Range 20 m). Sphinxians in royal purple armor.
    /// </summary>
    public class SphinxianRifleCohortTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();
        private static Faction Sphinxians => Catalog.Factions.ElementAt(3);
        private static UnitTemplate Cohort => Catalog.Available.Single(u => u.displayName == "Sphinxian Rifle Cohort");

        [Test]
        public void TheCohortIsSphinxianInfantryOfTen()
        {
            var unit = Cohort;
            Assert.That(Sphinxians.displayName, Is.EqualTo("Sphinxian Republic"));
            Assert.That(Sphinxians.Has(unit), Is.True);
            Assert.That(Catalog.Factions.Take(3).Any(f => f.Has(unit)), Is.False, "only the Republic's");
            Assert.That(unit.role, Is.EqualTo(UnitRole.Infantry));
            Assert.That(unit.Size, Is.EqualTo(10));
            Assert.That(unit.leader.displayName, Is.EqualTo("Sphinxian Matron"));
            Assert.That(unit.members.Single().soldier.displayName, Is.EqualTo("Sphinxian Riflemaiden"));
            Assert.That(unit.members.Single().count, Is.EqualTo(9));
            Assert.That(unit.description, Does.StartWith("Even without training a Sphinxian's psionic powers are deadly when used to power equipment such as their standard-issue gauss rifles."));
            Assert.That(unit.supplyCost, Is.GreaterThan(0));
            Assert.That(ArmyBuilderScreen.FactionCanFieldArmy(Catalog, Sphinxians), Is.True, "the Lady of War is its Commander");
        }

        [Test]
        public void MatronAndRiflemaidensHaveTheGivenStats()
        {
            foreach (var s in Cohort.Roster().Distinct())
            {
                Assert.That((s.health, s.armorLevel, s.accuracy, s.movementRange), Is.EqualTo((5, 1, 75, 10f)), s.displayName);
                Assert.That(s.keywords.Select(k => k.displayName), Is.EqualTo(new[] { "Biological", "Psionic" }), s.displayName);
                Assert.That(s.weapons.Select(w => w.displayName), Is.EqualTo(new[] { "Gauss Rifle" }));
                Assert.That(s.abilities, Is.Empty);
                Assert.That(s.prefab, Is.Not.Null);
                Assert.That(s.prefab.GetComponentsInChildren<Renderer>().Any(r => r.name == "Breastplate" && r.sharedMaterial.name == "Player_Armor"),
                    Is.True, "armor in the faction's colour: royal purple");
            }
            Assert.That(Cohort.leader.prefab.GetComponentsInChildren<Transform>().Any(t => t.name == "Matron Crest"), Is.True);
        }

        [Test]
        public void PsionicIsATraitKeyword()
        {
            var psionic = KeywordLibrary.Get("Psionic");
            Assert.That(psionic, Is.Not.Null);
            Assert.That(psionic.appliesTo, Is.EqualTo(KeywordTarget.Soldier));
            Assert.That(psionic.category, Is.EqualTo(KeywordCategory.Trait));
        }

        [Test]
        public void TheGaussRifleHasTheGivenStats()
        {
            var rifle = Cohort.leader.PrimaryWeapon;
            Assert.That((rifle.baseDamage, rifle.shots, rifle.PenetrationValue, rifle.accuracyBonus, rifle.range), Is.EqualTo((2, 1, (int?)4, 0, 20f)));
            Assert.That(rifle.keywords, Is.Empty);
            Assert.That(ArmorPenetration.Resolve(2, 4, 2).Damage, Is.EqualTo(3), "against Armor 2: 150%");
            Assert.That(ArmorPenetration.Resolve(2, 4, 4).Damage, Is.EqualTo(2), "against Armor 4: full");
        }
    }
}
