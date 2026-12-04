using System.Linq;
using Eldoria.AI;
using Eldoria.Gameplay;
using Eldoria.Rules;
using Eldoria.Units;
using NUnit.Framework;
using UnityEngine;

namespace Eldoria.Tests
{
    /// <summary>
    /// Shooting with a picked weapon: a unit picks one of the weapons its soldiers carry for each volley, and only the
    /// soldiers carrying it fire. Close range doesn't switch weapons for them: a picked weapon that isn't a Pistol or Melee
    /// weapon takes the close-range penalty. The AI picks the weapon it expects to do the most damage. The Sagittarius MBT
    /// and Marshal Command Tank pick between the 100mm Cannon and the Machine Gun (Stabilizers: it fires after moving).
    /// </summary>
    public class WeaponPickTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();
        private static UnitTemplate Named(string name) => Catalog.Available.Single(u => u.displayName == name);

        [SetUp]
        public void SetUp()
        {
            Turns.ResetCounter();
            Turns.StartNextTurn();
        }

        [TestCase("Sagittarius MBT")]
        [TestCase("Marshal Command Tank")]
        public void TanksPickCannonOrMachineGun(string name)
        {
            var tank = UnitFactory.Spawn(Named(name), Side.Player, Vector3.zero, Quaternion.identity);
            try
            {
                var s = tank.Leader;
                Assert.That(tank.CarriedWeapons.Select(w => w.displayName), Is.EqualTo(new[] { "100mm Cannon", "Machine Gun" }));
                tank.PickedWeapon = tank.CarriedWeapons[1];
                Assert.That(s.WeaponFor(null).Name, Is.EqualTo("Machine Gun"));
                s.GainKeyword(KeywordLibrary.Get(KeywordLibrary.Moved), Turns.NextTurn);
                Assert.That(s.WeaponFor(null).Name, Is.EqualTo("Machine Gun"), "Stabilizers: the Machine Gun fires after moving");
                tank.PickedWeapon = tank.CarriedWeapons[0];
                Assert.That(s.WeaponFor(null).Name, Is.EqualTo("100mm Cannon"));
            }
            finally { Object.DestroyImmediate(tank.gameObject); }
        }

        [Test]
        public void OnlyTheCarriersOfThePickedWeaponFire()
        {
            var team = UnitFactory.Spawn(Named("Heavy Weapons Team"), Side.Player, Vector3.zero, Quaternion.identity);
            try
            {
                var names = team.CarriedWeapons.Select(w => w.displayName).ToList();
                Assert.That(names, Is.EquivalentTo(new[] { "Pistol", "Assault Rifle", "Machine Gun" }));
                Assert.That(names[0], Is.EqualTo(team.Leader.PrimaryWeapon.Template.displayName), "the leader's weapon first");
                int Firing(string weapon)
                {
                    team.PickedWeapon = team.CarriedWeapons.Single(w => w.displayName == weapon);
                    return team.LivingSoldiers.Count(x => x.WeaponFor(null) != null);
                }
                Assert.That(Firing("Machine Gun"), Is.EqualTo(1), "only the Heavy Weapons soldier");
                Assert.That(Firing("Assault Rifle"), Is.EqualTo(3), "the three Riflemen");
                Assert.That(Firing("Pistol"), Is.EqualTo(4), "the Sergeant and the Riflemen");
                Assert.That(team.CarriersOf(team.PickedWeapon).Count, Is.EqualTo(4));

                // After moving, the Deployed Machine Gun can't fire: nobody fires it.
                team.PickedWeapon = team.CarriedWeapons.Single(w => w.displayName == "Machine Gun");
                foreach (var s in team.LivingSoldiers) s.GainKeyword(KeywordLibrary.Get(KeywordLibrary.Moved), Turns.NextTurn);
                Assert.That(team.LivingSoldiers.Count(x => x.WeaponFor(null) != null), Is.EqualTo(0));
            }
            finally { Object.DestroyImmediate(team.gameObject); }
        }

        [Test]
        public void InCloseRangeThePickedWeaponTakesThePenaltyRatherThanSwitching()
        {
            var team = UnitFactory.Spawn(Named("Heavy Weapons Team"), Side.Player, Vector3.zero, Quaternion.identity);
            var enemy = UnitFactory.Spawn(Named("ISF Rifle Squad"), Side.AI, new Vector3(0f, 0f, 1.5f), Quaternion.Euler(0f, 180f, 0f));
            try
            {
                var rifleman = team.LivingSoldiers.First(s => s.Weapons.Any(w => w.Template.displayName == "Assault Rifle")
                                                          && CloseRange.IsInCloseRange(s));
                team.PickedWeapon = team.CarriedWeapons.Single(w => w.displayName == "Assault Rifle");
                var weapon = rifleman.WeaponFor(null);
                Assert.That(weapon.Name, Is.EqualTo("Assault Rifle"), "no switch to the Pistol");
                Assert.That(CloseRange.PenaltyFor(rifleman, weapon), Is.Not.Null, "-50% accuracy");
                team.PickedWeapon = team.CarriedWeapons.Single(w => w.displayName == "Pistol");
                Assert.That(CloseRange.PenaltyFor(rifleman, rifleman.WeaponFor(null)), Is.Null, "a Pistol has no penalty");
            }
            finally
            {
                Object.DestroyImmediate(team.gameObject);
                Object.DestroyImmediate(enemy.gameObject);
            }
        }

        [Test]
        public void TheAIPicksWhicheverDoesMore()
        {
            var tank = UnitFactory.Spawn(Named("Sagittarius MBT"), Side.AI, Vector3.zero, Quaternion.identity);
            var infantry = UnitFactory.Spawn(Named("ISF Rifle Squad"), Side.Player, new Vector3(0f, 0f, 12f), Quaternion.Euler(0f, 180f, 0f));
            var enemyTank = UnitFactory.Spawn(Named("Sagittarius MBT"), Side.Player, new Vector3(12f, 0f, 0f), Quaternion.Euler(0f, 180f, 0f));
            try
            {
                Assert.That(AIPlanner.BestWeapon(tank, infantry, out float vsInfantry).displayName, Is.EqualTo("Machine Gun"), "it cuts down infantry");
                Assert.That(vsInfantry, Is.GreaterThan(0f));
                Assert.That(AIPlanner.BestWeapon(tank, enemyTank, out _).displayName, Is.EqualTo("100mm Cannon"), "only the Cannon hurts a tank");
                Assert.That(tank.PickedWeapon, Is.Null, "weighing the options leaves no pick behind");
            }
            finally
            {
                Object.DestroyImmediate(tank.gameObject);
                Object.DestroyImmediate(infantry.gameObject);
                Object.DestroyImmediate(enemyTank.gameObject);
            }
        }
    }
}
