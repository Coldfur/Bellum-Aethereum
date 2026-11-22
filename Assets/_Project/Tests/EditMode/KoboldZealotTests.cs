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
    /// The Draconis Imperialis's Kobold Zealot (Specialist, only with Crown Princess X'tara): one Feral Kobold with an
    /// Absolution Device. Absolution (active): it blows itself up, 10 damage at penetration 7 to everyone within 10 m.
    /// Deadman Switch (passive): the same blast when it dies. It never goes off twice.
    /// </summary>
    public class KoboldZealotTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();
        private static Faction Isf => Catalog.Factions.ElementAt(0);
        private static Faction Draconis => Catalog.Factions.ElementAt(1);
        private static UnitTemplate UnitNamed(string name) => Catalog.Available.Single(u => u.displayName == name);
        private static UnitTemplate Zealot => UnitNamed("Kobold Zealot");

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

        private Unit Spawn(string unit, Side side, Vector3 at, Faction faction)
        {
            var u = ArmyDeployment.Spawn(UnitNamed(unit), side, at, Quaternion.identity, unit, null, faction);
            spawned.Add(u);
            return u;
        }

        [Test]
        public void TheZealotIsADraconisSpecialistOfOneThatOnlyXtaraBrings()
        {
            var unit = Zealot;
            Assert.That(Draconis.Has(unit), Is.True);
            Assert.That(unit.role, Is.EqualTo(UnitRole.Specialist));
            Assert.That(unit.Size, Is.EqualTo(1));
            Assert.That(unit.RequiredCommanders.Select(c => c.displayName), Is.EqualTo(new[] { "Crown Princess X'tara" }));
            Assert.That(unit.description, Does.StartWith("The most crazed and devoted of X'tara's kobolds"));
        }

        [Test]
        public void ItHasTheFeralKoboldsStatsAndAnAbsolutionDevice()
        {
            var z = Zealot.leader;
            var feral = UnitNamed("Feral Kobolds").members.Single().soldier;
            Assert.That((z.health, z.armorLevel, z.accuracy, z.movementRange, z.radius, z.height),
                Is.EqualTo((feral.health, feral.armorLevel, feral.accuracy, feral.movementRange, feral.radius, feral.height)));
            Assert.That(z.keywords.Select(k => k.displayName), Is.EqualTo(feral.keywords.Select(k => k.displayName)));
            Assert.That(z.weapons, Is.Empty, "no weapon: the device is its attack");
            Assert.That(z.equipment.Select(e => e.displayName), Is.EqualTo(new[] { "Absolution Device" }));
            Assert.That(z.AllAbilities().Select(a => a.displayName), Is.EquivalentTo(new[] { "Absolution", "Deadman Switch" }));
            var absolution = z.AllAbilities().Single(a => a.displayName == "Absolution");
            Assert.That(absolution.IsSelfDetonation, Is.True);
            Assert.That((absolution.areaRadius, absolution.areaWeapon.baseDamage, absolution.areaWeapon.PenetrationValue, absolution.usesPerBattle),
                Is.EqualTo((10f, 10, (int?)7, 1)));
            var parts = z.prefab.GetComponentsInChildren<Renderer>();
            Assert.That(parts.Single(r => r.name == "Head").sharedMaterial.name, Is.EqualTo("Dragon_White"), "albino");
            Assert.That(parts.Any(r => r.name == "Device Frame"), Is.True, "a bulky device on its back");
        }

        [Test]
        public void AbsolutionBlowsUpEveryoneWithin10mAndTheZealot_Once()
        {
            var zealot = Spawn("Kobold Zealot", Side.AI, new Vector3(0f, 0f, 0f), Draconis).Leader;
            var tank = Spawn("Sagittarius MBT", Side.Player, new Vector3(6f, 0f, 0f), Isf).Leader;
            var far = Spawn("Sagittarius MBT", Side.Player, new Vector3(-20f, 0f, 0f), Isf).Leader;
            var absolution = zealot.Abilities.Single(a => a.displayName == "Absolution");

            var result = ActiveAbilities.Use(zealot, absolution);
            Assert.That(result.Used, Is.True, result.Reason);
            Assert.That(zealot.IsAlive, Is.False, "the Zealot dies");
            Assert.That(zealot.Detonated, Is.True);
            // 10 damage, penetration 7 against Armor 4: 150%, 15 - once, not again from the Deadman Switch.
            Assert.That(tank.Health, Is.EqualTo(5));
            Assert.That(far.Health, Is.EqualTo(20), "20 m away: out of the blast");
            Assert.That(result.Log.Count(l => l.Contains("detonates")), Is.EqualTo(1));
        }

        [Test]
        public void TheDeadmanSwitchSetsItOffWhenTheZealotDies()
        {
            var zealot = Spawn("Kobold Zealot", Side.AI, new Vector3(0f, 0f, 0f), Draconis).Leader;
            var tank = Spawn("Sagittarius MBT", Side.Player, new Vector3(6f, 0f, 0f), Isf).Leader;
            var friend = Spawn("Kobold Militia", Side.AI, new Vector3(-30f, 0f, 0f), Draconis).LivingSoldiers.First();
            friend.transform.position = new Vector3(-4f, 0f, 0f);
            Assert.That(zealot.HasKeyword("Deadman Switch"), Is.True);

            zealot.TakeDamage(5);   // shot dead
            Assert.That(zealot.IsAlive, Is.False);
            Assert.That(zealot.Detonated, Is.False, "killed, not detonated");
            Assert.That(tank.Health, Is.EqualTo(5), "the blast went off: 15 damage");
            Assert.That(friend.IsAlive, Is.False, "friend or foe");
        }
    }
}
