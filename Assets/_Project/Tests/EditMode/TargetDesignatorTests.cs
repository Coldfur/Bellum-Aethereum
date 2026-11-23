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
    /// The Target Designator (equipment the army builder can give the ISF Field Commander): the active ability Target
    /// Designation. Choose an enemy unit the soldier can see, at any range: until the start of the soldier's next turn it's
    /// Designated, and every friendly unit firing at it gets +25% accuracy.
    /// </summary>
    public class TargetDesignatorTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();
        private static Faction Isf => Catalog.Factions.ElementAt(0);
        private static Faction Draconis => Catalog.Factions.ElementAt(1);
        private static UnitTemplate UnitNamed(string name) => Catalog.Available.Single(u => u.displayName == name);

        private static Equipment Designator
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.AssetDatabase.LoadAssetAtPath<Equipment>("Assets/_Project/Data/Equipment/TargetDesignator.asset");
#else
                return null;
#endif
            }
        }

        private readonly List<Unit> spawned = new List<Unit>();
        private System.Func<Soldier, Soldier, bool> canSee;

        [SetUp]
        public void SetUp()
        {
            Turns.ResetCounter();
            Turns.StartNextTurn();
            Core.GameRandom.Seed(1);
            canSee = LineOfSight.CanSee;
        }

        [TearDown]
        public void TearDown()
        {
            LineOfSight.CanSee = canSee;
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

        /// <summary>A Field Commander given the Target Designator in the army builder.</summary>
        private Soldier Commander(Vector3 at)
        {
            var commander = Spawn("Field Commander", Side.Player, at, Isf).Leader;
            var loadout = new SoldierLoadout();
            loadout.Equipment.Add(Designator);
            commander.ApplyLoadout(loadout);
            return commander;
        }

        private static Ability Designation(Soldier s) => s.Abilities.Single(a => a.displayName == "Target Designation");

        [Test]
        public void TheFieldCommanderCanTakeATargetDesignator()
        {
            Assert.That(Designator, Is.Not.Null);
            Assert.That(Designator.displayName, Is.EqualTo("Target Designator"));
            var ability = Designator.abilities.Single();
            Assert.That(ability.displayName, Is.EqualTo("Target Designation"));
            Assert.That((ability.kind, ability.targets, ability.affects), Is.EqualTo((AbilityKind.Active, AbilityTarget.Unit, AuraAffects.Enemies)));
            Assert.That((ability.unlimitedRange, ability.needsLineOfSight, ability.grantUntilNextTurn), Is.EqualTo((true, true, true)));
            Assert.That(ability.grantsKeyword.displayName, Is.EqualTo("Designated"));
            Assert.That(UnitNamed("Field Commander").leader.equipmentOptions, Has.Member(Designator), "an army builder option");
            Assert.That(UnitNamed("Field Commander").leader.equipment, Has.No.Member(Designator), "not standard equipment");
        }

        [Test]
        public void ItMarksAnEnemyUnitInSightAtAnyRange()
        {
            var commander = Commander(Vector3.zero);
            var ability = Designation(commander);
            var far = Spawn("Headtakers", Side.AI, new Vector3(0f, 0f, 120f), Draconis, 180f);
            var friends = Spawn("ISF Rifle Squad", Side.Player, new Vector3(10f, 0f, 0f), Isf);
            Assert.That(ActiveAbilities.WhyCannotUse(commander, ability, targetUnit: friends), Is.Not.Null, "enemies only");

            LineOfSight.CanSee = (a, t) => false;
            Assert.That(ActiveAbilities.WhyCannotUse(commander, ability, targetUnit: far), Does.Contain("can't see"));
            LineOfSight.CanSee = (a, t) => true;
            Assert.That(ActiveAbilities.WhyCannotUse(commander, ability, targetUnit: far), Is.Null, "120 m away: no range limit");
            Assert.That(MovementController.AbilityButtonLabel(commander, ability), Does.Contain("unlimited range"));

            Assert.That(ActiveAbilities.Use(commander, ability, targetUnit: far).Used, Is.True);
            Assert.That(far.LivingSoldiers.All(s => s.HasKeyword("Designated")), Is.True);
        }

        [Test]
        public void FriendlyUnitsFiringAtItGetPlus25PercentUntilTheDesignatorsNextTurn()
        {
            LineOfSight.CanSee = (a, t) => true;
            var commander = Commander(Vector3.zero);
            var enemy = Spawn("Headtakers", Side.AI, new Vector3(0f, 0f, 15f), Draconis, 180f);
            var rifles = Spawn("ISF Rifle Squad", Side.Player, new Vector3(10f, 0f, 0f), Isf);
            var rifleman = rifles.LivingSoldiers.First();
            var target = enemy.Leader;
            int Bonus() => KeywordRules.Evaluate(rifleman, rifleman.WeaponFor(null), target).AccuracyModifiers
                .Where(m => m.Source == "Designated").Sum(m => m.Value);

            Assert.That(Bonus(), Is.EqualTo(0));
            ActiveAbilities.Use(commander, Designation(commander), targetUnit: enemy);
            Assert.That(Bonus(), Is.EqualTo(25), "+25% for a friendly unit firing at it");

            Turns.StartSideTurn(Side.AI);
            Assert.That(target.HasKeyword("Designated"), Is.True, "through the enemy's turn");
            Turns.StartNextTurn();
            Assert.That(target.HasKeyword("Designated"), Is.False, "gone at the designator's next turn");
        }
    }
}
