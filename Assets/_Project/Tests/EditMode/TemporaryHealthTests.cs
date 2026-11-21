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
    /// Temporary health: extra points on top of a soldier's health. Damage takes them first, healing doesn't restore them,
    /// they don't stack (the larger amount is kept), and they last until used up or wear off at the start of the user's
    /// next turn. Abilities can give them to a soldier or to every soldier of a unit (Ability.temporaryHealth).
    /// </summary>
    public class TemporaryHealthTests
    {
        private readonly List<Object> created = new List<Object>();
        private Ability rally;
        private Unit squad;

        [SetUp]
        public void SetUp()
        {
            Turns.ResetCounter();
            Turns.StartNextTurn();
            rally = ScriptableObject.CreateInstance<Ability>();
            rally.name = rally.displayName = "Test Rally";
            rally.kind = AbilityKind.Active;
            rally.targets = AbilityTarget.Unit;
            rally.affects = AuraAffects.Allies;
            rally.includeSelf = true;
            rally.range = 10f;
            rally.temporaryHealth = 3;
            var officer = TestArmies.Soldier("Rally Officer", 10, 1, 75, 10f, new[] { "Biological" }, new[] { rally }, new[] { TestArmies.Weapon("Pistol") });
            var trooper = TestArmies.Soldier("Rally Trooper", 5, 1, 75, 10f, new[] { "Biological" }, null, new[] { TestArmies.Weapon("AssaultRifle") });
            var unit = TestArmies.Unit("Rally Squad", UnitRole.Infantry, officer, trooper, 3);
            created.AddRange(new Object[] { rally, officer, trooper, unit });
            squad = UnitFactory.Spawn(unit, Side.Player, Vector3.zero, Quaternion.identity);
        }

        [TearDown]
        public void TearDown()
        {
            if (squad != null) Object.DestroyImmediate(squad.gameObject);
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            Turns.ResetCounter();
        }

        private Soldier Trooper => squad.LivingSoldiers.First(s => s != squad.Leader);

        [Test]
        public void DamageTakesTemporaryHealthFirst()
        {
            var s = Trooper;
            Assert.That(s.GainTemporaryHealth(3), Is.EqualTo(3));
            Assert.That((s.Health, s.TemporaryHealth, s.TotalHealth), Is.EqualTo((5, 3, 8)), "on top of full health");
            s.TakeDamage(2);
            Assert.That((s.Health, s.TemporaryHealth), Is.EqualTo((5, 1)));
            s.TakeDamage(3);
            Assert.That((s.Health, s.TemporaryHealth), Is.EqualTo((3, 0)), "the rest goes to health");
            s.TakeDamage(3);
            Assert.That(s.IsAlive, Is.False);
            Assert.That(s.TemporaryHealth, Is.EqualTo(0));
        }

        [Test]
        public void ItDoesntStackAndHealingDoesntRestoreIt()
        {
            var s = Trooper;
            s.GainTemporaryHealth(3);
            Assert.That(s.GainTemporaryHealth(2), Is.EqualTo(3), "a smaller amount changes nothing");
            Assert.That(s.GainTemporaryHealth(4), Is.EqualTo(4), "a larger one replaces it");
            s.TakeDamage(6);
            Assert.That((s.Health, s.TemporaryHealth), Is.EqualTo((3, 0)));
            s.Heal(10);
            Assert.That((s.Health, s.TemporaryHealth), Is.EqualTo((5, 0)), "healing restores health only, up to the maximum");
        }

        [Test]
        public void AnAbilityGivesTemporaryHealthToAWholeUnit()
        {
            var result = ActiveAbilities.Use(squad.Leader, rally, targetUnit: squad);
            Assert.That(result.Used, Is.True, result.Reason);
            Assert.That(squad.LivingSoldiers.All(s => s.TemporaryHealth == 3), Is.True, "every soldier of the unit");
            Assert.That(result.Log.Any(l => l.Contains("3 temporary health")), Is.True);
            Assert.That(SoldierLabels.LabelFor(Trooper), Does.EndWith("5/5 +3"));
        }

        [Test]
        public void ItLastsUntilUsedUpUnlessGivenUntilTheNextTurn()
        {
            var s = Trooper;
            s.GainTemporaryHealth(3);
            for (int i = 0; i < 3; i++) Turns.StartNextTurn();
            Assert.That(s.TemporaryHealth, Is.EqualTo(3), "no expiry: until used up");

            rally.temporaryHealth = 5;
            rally.temporaryHealthUntilNextTurn = true;
            Assert.That(ActiveAbilities.Use(squad.Leader, rally, targetUnit: squad).Used, Is.True);
            Assert.That(s.TemporaryHealth, Is.EqualTo(5));
            Turns.StartSideTurn(Side.AI);
            Assert.That(s.TemporaryHealth, Is.EqualTo(5), "still there during the enemy's turn");
            Turns.StartNextTurn();
            Assert.That(s.TemporaryHealth, Is.EqualTo(0), "gone at the start of the user's next turn");
        }
    }
}
