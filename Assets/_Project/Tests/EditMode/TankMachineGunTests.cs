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
    /// The Sagittarius MBT and the Marshal Command Tank carry a Machine Gun as well as the 100mm Cannon. The player picks which
    /// one fires each volley (the Cannon until they switch), and Stabilizers let the Machine Gun fire after the tank moves.
    /// The AI picks whichever does more damage to its target.
    /// </summary>
    public class TankMachineGunTests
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
        public void ThePlayerPicksCannonOrMachineGun(string name)
        {
            var tank = UnitFactory.Spawn(Named(name), Side.Player, Vector3.zero, Quaternion.identity);
            try
            {
                var s = tank.Leader;
                Assert.That(s.PicksWeapon, Is.True);
                Assert.That(s.WeaponFor(null).Name, Is.EqualTo("100mm Cannon"), "the Cannon until switched");
                var mg = s.Weapons.Single(w => w.Name == "Machine Gun");
                s.ChooseWeapon(mg);
                Assert.That(s.WeaponFor(null), Is.SameAs(mg));
                s.GainKeyword(KeywordLibrary.Get(KeywordLibrary.Moved), Turns.NextTurn);
                Assert.That(s.WeaponFor(null), Is.SameAs(mg), "Stabilizers: the Machine Gun fires after moving");
                s.ChooseWeapon(null);
                Assert.That(s.WeaponFor(null).Name, Is.EqualTo("100mm Cannon"), "back to the Cannon");
            }
            finally { Object.DestroyImmediate(tank.gameObject); }
        }

        [Test]
        public void OtherSoldiersDontPick()
        {
            var team = UnitFactory.Spawn(Named("Mortar Team"), Side.Player, Vector3.zero, Quaternion.identity);
            try
            {
                var s = team.Leader;
                Assert.That(s.PicksWeapon, Is.False);
                s.ChooseWeapon(s.Weapons.Single(w => w.Name == "Assault Rifle"));
                Assert.That(s.ChosenWeapon, Is.Null, "the Mortar Specialist fires the Mortar Launcher as before");
                Assert.That(s.WeaponFor(null).Name, Is.EqualTo("Mortar Launcher"));
            }
            finally { Object.DestroyImmediate(team.gameObject); }
        }

        [Test]
        public void TheAIPicksWhicheverDoesMore()
        {
            var tank = UnitFactory.Spawn(Named("Sagittarius MBT"), Side.AI, Vector3.zero, Quaternion.identity);
            var infantry = UnitFactory.Spawn(Named("ISF Rifle Squad"), Side.Player, new Vector3(0f, 0f, 12f), Quaternion.Euler(0f, 180f, 0f));
            var enemyTank = UnitFactory.Spawn(Named("Sagittarius MBT"), Side.Player, new Vector3(12f, 0f, 0f), Quaternion.Euler(0f, 180f, 0f));
            try
            {
                var s = tank.Leader;
                float vsInfantry = AIPlanner.PickWeapons(tank, infantry);
                Assert.That(s.WeaponFor(null).Name, Is.EqualTo("Machine Gun"), "5 shots cut down infantry");
                Assert.That(vsInfantry, Is.GreaterThan(0f));
                AIPlanner.PickWeapons(tank, enemyTank);
                Assert.That(s.WeaponFor(null).Name, Is.EqualTo("100mm Cannon"), "only the Cannon hurts a tank");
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
