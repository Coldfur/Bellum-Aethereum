using System.Collections.Generic;
using System.Linq;
using Eldoria.Rules;
using Eldoria.Units;
using NUnit.Framework;
using UnityEngine;

namespace Eldoria.Tests
{
    /// <summary>
    /// Damage reduction: a keyword effect (usually "when defending", given by a keyword or by an ability that grants one)
    /// that takes an amount off the damage after the armor/penetration test, not below 0, before a crit doubles it.
    /// </summary>
    public class DamageReductionTests
    {
        private readonly List<Object> created = new List<Object>();
        private Keyword toughened;
        private Unit shooters, targets;

        [SetUp]
        public void SetUp()
        {
            Turns.ResetCounter();
            Turns.StartNextTurn();
            toughened = ScriptableObject.CreateInstance<Keyword>();
            toughened.name = toughened.displayName = "Test Toughened";
            toughened.appliesTo = KeywordTarget.Soldier;
            toughened.interactions = new List<KeywordInteraction>
            {
                new KeywordInteraction { role = KeywordRole.WhenDefending, condition = KeywordCondition.Always, effect = KeywordEffect.DamageReduction, amount = 2 },
            };
            created.Add(toughened);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var u in new[] { shooters, targets }) if (u != null) Object.DestroyImmediate(u.gameObject);
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            Turns.ResetCounter();
        }

        /// <summary>A shooter with an Assault Rifle (4 damage, penetration 1) at the given accuracy, 10 m from an Armor 1 soldier with 10 health.</summary>
        private (Soldier shooter, Soldier target) Duel(int accuracy, bool reduced = true)
        {
            var shooter = TestArmies.Soldier("Reduction Shooter", 5, 1, accuracy, 10f, new[] { "Biological" }, null, new[] { TestArmies.Weapon("AssaultRifle") });
            var target = TestArmies.Soldier("Reduction Target", 10, 1, 75, 10f, new[] { "Biological" }, null, new[] { TestArmies.Weapon("AssaultRifle") });
            var a = TestArmies.Unit("Reduction Shooters", UnitRole.Infantry, shooter);
            var b = TestArmies.Unit("Reduction Targets", UnitRole.Infantry, target);
            created.AddRange(new Object[] { shooter, target, a, b });
            shooters = UnitFactory.Spawn(a, Side.Player, Vector3.zero, Quaternion.identity);
            targets = UnitFactory.Spawn(b, Side.AI, new Vector3(0f, 0f, 10f), Quaternion.Euler(0f, 180f, 0f));
            if (reduced) targets.Leader.GainKeyword(toughened);
            return (shooters.Leader, targets.Leader);
        }

        [Test]
        public void ReductionComesAfterArmorAndBeforeTheCrit()
        {
            // 6 damage, penetration equal to armor: 6; reduced by 2: 4; a crit doubles what's left: 8.
            var hit = Damage.Resolve(6, 2, 2, crit: false, reduction: 2);
            Assert.That((hit.Penetration.Damage, hit.Reduction, hit.AfterReduction, hit.Total), Is.EqualTo((6, 2, 4, 4)));
            Assert.That(Damage.Resolve(6, 2, 2, crit: true, reduction: 2).Total, Is.EqualTo(8));
            // Penetration beats armor: 6 × 1.5 = 9, then −2 = 7 (the reduction comes after the multiplier).
            Assert.That(Damage.Resolve(6, 3, 2, crit: false, reduction: 2).Total, Is.EqualTo(7));
            // Never below 0, and no reduction changes nothing.
            Assert.That(Damage.Resolve(3, 2, 2, crit: true, reduction: 5).Total, Is.EqualTo(0));
            Assert.That(Damage.Resolve(6, 2, 2, crit: false).Total, Is.EqualTo(6));
        }

        [Test]
        public void ADamageReductionKeywordReducesEveryHit()
        {
            var (shooter, target) = Duel(100);   // always hits, never crits
            var attack = Attack.Resolve(shooter, shooter.WeaponFor(null), target, false, new System.Random(1));
            Assert.That(attack.Hit, Is.True);
            Assert.That(attack.Keywords.DamageReduction, Is.EqualTo(2));
            Assert.That((attack.Damage.Penetration.Damage, attack.DamageDealt), Is.EqualTo((4, 2)), "4 after armor, −2");
            Assert.That(target.Health, Is.EqualTo(8));
            Assert.That(attack.Keywords.Applied.Any(a => a.Contains("damage taken")), Is.True, "shown among the interactions");
        }

        [Test]
        public void ACritDoublesTheReducedDamage()
        {
            var (shooter, target) = Duel(200);   // always hits, always crits
            var attack = Attack.Resolve(shooter, shooter.WeaponFor(null), target, false, new System.Random(1));
            Assert.That(attack.Crit, Is.True);
            Assert.That(attack.DamageDealt, Is.EqualTo(4), "(4 − 2) × 2");
        }

        [Test]
        public void AVolleyIsntWastedOnATargetTheReductionMakesImmune()
        {
            var (shooter, target) = Duel(100);
            Assert.That(UnitShooting.IsValidTarget(shooter, shooter.WeaponFor(null), target), Is.True, "2 of 4 gets through");
            var thick = ScriptableObject.CreateInstance<Keyword>();
            thick.name = thick.displayName = "Test Impervious";
            thick.interactions = new List<KeywordInteraction>
            {
                new KeywordInteraction { role = KeywordRole.WhenDefending, condition = KeywordCondition.Always, effect = KeywordEffect.DamageReduction, amount = 2 },
            };
            created.Add(thick);
            target.GainKeyword(thick);   // −4 in all: nothing gets through
            Assert.That(Attack.MaxDamage(shooter, shooter.WeaponFor(null), target), Is.EqualTo(0));
            Assert.That(UnitShooting.SoldiersAbleToShoot(shooters, targets), Is.EqualTo(0));
            Assert.That(UnitShooting.ArmorStopsEveryShot(shooters, targets), Is.True);
        }

        [Test]
        public void BlastsAreReducedToo()
        {
            var (shooter, target) = Duel(75);
            var grenade = TestArmies.Weapon("FragGrenade");
            var blast = AreaAttacks.Resolve(shooter, grenade, target.Position, 2.5f);
            var hit = blast.Hits.Single(h => h.Item1 == target);
            // The grenade: 5 damage, penetration 0 against Armor 1 = half, 2; −2 = 0.
            Assert.That(hit.Item2, Is.EqualTo(0));
            Assert.That(target.Health, Is.EqualTo(10));
        }
    }
}
