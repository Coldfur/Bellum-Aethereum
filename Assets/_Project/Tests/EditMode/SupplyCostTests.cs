using System.Linq;
using Eldoria.Rules;
using Eldoria.Units;
using NUnit.Framework;

namespace Eldoria.Tests
{
    /// <summary>
    /// Supply Cost = 3 × Firepower + ½ × Durability + 20 × active abilities + 10 × passive abilities + armor tax, rounded to a multiple of 5, where
    /// Firepower counts hit chance and penetration, and Durability is Health × (1 + Armor ÷ 4). Every unit carries its cost.
    /// </summary>
    public class SupplyCostTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();
        private static UnitTemplate Unit(string name) => Catalog.Available.Single(u => u.displayName == name);
        private static Faction FactionOf(UnitTemplate u) => Catalog.Factions.First(f => f.Has(u));
        private static SupplyCost.Parts Parts(string name) => SupplyCost.Breakdown(Unit(name), FactionOf(Unit(name)));

        [Test]
        public void EveryUnitHasItsSupplyCost()
        {
            foreach (var u in Catalog.Available)
            {
                var p = SupplyCost.Breakdown(u, FactionOf(u));
                TestContext.Out.WriteLine($"SUPPLY | {FactionOf(u).displayName} | {u.displayName} | {u.role} | {u.Size} | {p.Firepower:0.##} | {p.Durability:0.##} | {p.ActiveAbilities} | {p.PassiveAbilities} | {p.BestArmor} | {p.ArmorTax} | {u.supplyCostAdjustment} | {u.supplyCost} | {(double)u.supplyCost / u.Size:0.#}");
                Assert.That(u.supplyCost, Is.EqualTo(SupplyCost.Round(p.Total + u.supplyCostAdjustment)), u.displayName);
                Assert.That(u.supplyCost % 5, Is.EqualTo(0), $"{u.displayName}: a multiple of 5");
                if (u.displayName != "Rask Reliquary" && u.displayName != "Mortar Team") Assert.That(u.supplyCostAdjustment, Is.EqualTo(0), u.displayName);
                Assert.That(u.supplyCost, Is.GreaterThan(0), u.displayName);
            }
        }

        [Test]
        public void CostsRoundToTheNearestMultipleOf5()
        {
            Assert.That(new[] { 0.0, 2.4, 2.5, 7.4, 7.5, 111.5, 112.5, 118.0 }.Select(SupplyCost.Round),
                Is.EqualTo(new[] { 0, 0, 5, 5, 10, 110, 115, 120 }));
        }

        [Test]
        public void PenetrationFactorsAverageTheRulesOverArmor0To4()
        {
            // A blocked attack (2 or more below the armor) still does 25%.
            Assert.That(SupplyCost.PenetrationFactor(0), Is.EqualTo(0.45).Within(1e-6));
            Assert.That(SupplyCost.PenetrationFactor(1), Is.EqualTo(0.7).Within(1e-6));
            Assert.That(SupplyCost.PenetrationFactor(2), Is.EqualTo(0.95).Within(1e-6));
            Assert.That(SupplyCost.PenetrationFactor(3), Is.EqualTo(1.2).Within(1e-6));
            Assert.That(SupplyCost.PenetrationFactor(4), Is.EqualTo(1.4).Within(1e-6));
            Assert.That(SupplyCost.PenetrationFactor(5), Is.EqualTo(1.5).Within(1e-6));
            Assert.That(SupplyCost.PenetrationFactor(7), Is.EqualTo(1.5).Within(1e-6));
            Assert.That(SupplyCost.PenetrationFactor(null), Is.EqualTo(1.0), "Penetration X");
        }

        [Test]
        public void ArmorTaxes()
        {
            Assert.That(new[] { 0, 2, 3, 4, 5 }.Select(SupplyCost.ArmorTaxFor), Is.EqualTo(new[] { 0, 0, 50, 100, 100 }));
            string Taxed(int tax) => string.Join(", ", Catalog.Available.Where(u => SupplyCost.Breakdown(u, FactionOf(u)).ArmorTax == tax)
                .Select(u => u.displayName).OrderBy(n => n, System.StringComparer.Ordinal));
            Assert.That(Taxed(100), Is.EqualTo("Fist of Mars, Marshal Command Tank, Sagittarius MBT, Stinger Heavy Robot, Tyrant Hover-tank"));
            Assert.That(Taxed(50), Is.EqualTo("ISF Boarding Team, Intimidator Medium Robot, Olympian Mech, Workhorse Transport"));
        }

        [Test]
        public void TheIsfRifleSquad()
        {
            // Firepower: every weapon carried counts. 10 Assault Rifles × (4 damage × 75% × 0.7 for Penetration 1) = 21, plus
            // the Sergeant's Pistol (2 × 75% × 0.45 = 0.675): 21.675. Durability: 10 × 5 health × 1.5 (Armor 2) = 75.
            // Cost: 3 × 21.675 + ½ × 75 + the Frag Grenade 20 = 122.525 → 125.
            var p = Parts("ISF Rifle Squad");
            Assert.That(p.Firepower, Is.EqualTo(21.675).Within(1e-6));
            Assert.That(p.Durability, Is.EqualTo(75).Within(1e-6));
            Assert.That((p.ActiveAbilities, p.PassiveAbilities, p.ArmorTax, p.Total), Is.EqualTo((1, 0, 0, 125)));
        }

        [Test]
        public void TheFieldCommander()
        {
            // Pistol: 2 × 75% × 0.45 = 0.675; 10 health × 1.5 = 15; Lead from the front (passive). 2.025 + 7.5 + 10 = 19.525 → 20.
            // (The Target Designator is an army builder option, so it doesn't change the cost.)
            var p = Parts("Field Commander");
            Assert.That(p.Firepower, Is.EqualTo(0.675).Within(1e-6));
            Assert.That(p.Total, Is.EqualTo(20));
        }

        [Test]
        public void TheSagittariusMbt()
        {
            // 100mm Cannon: 10 × 75% × 1.4 (Penetration 4) = 10.5; Machine Gun: 5 × 10 shots × 75% × 0.7 (Penetration 1) = 26.25;
            // 20 health × 2 (Armor 4) = 40; Frag Grenade (active); Stabilizers (passive); tax 100.
            // 110.25 + 20 + 20 + 10 + 100 = 260.25 → 260.
            var p = Parts("Sagittarius MBT");
            Assert.That(p.Firepower, Is.EqualTo(36.75).Within(1e-6));
            Assert.That(p.Durability, Is.EqualTo(40).Within(1e-6));
            Assert.That((p.ActiveAbilities, p.PassiveAbilities, p.ArmorTax, p.Total), Is.EqualTo((1, 1, 100, 260)));
        }

        [Test]
        public void TheRaskRifleTeamAt75PercentAccuracy()
        {
            // 20 Solntse Laser Rifles × (6 × 75% × 0.7) = 63; 20 × 5 health × 1.25 (Armor 1) = 125. 189 + 62.5 = 251.5 → 250.
            var p = Parts("Rask Rifle Team");
            Assert.That(p.Firepower, Is.EqualTo(63).Within(1e-6));
            Assert.That(p.Durability, Is.EqualTo(125).Within(1e-6));
            Assert.That(p.Total, Is.EqualTo(250));
        }

        [Test]
        public void TheKoboldMilitia()
        {
            // 20 Fang Casters × (4 × 50% × 0.7) = 28; 20 × 5 health (Armor 0) = 100. 84 + 50 = 134 → 135.
            var p = Parts("Kobold Militia");
            Assert.That(p.Firepower, Is.EqualTo(28).Within(1e-6));
            Assert.That(p.Durability, Is.EqualTo(100).Within(1e-6));
            Assert.That(p.Total, Is.EqualTo(135));
        }

        [Test]
        public void TheHeavyWeaponsTeamCountsItsBestWeaponOption()
        {
            // The Machine Gun (5 × 10 shots × 75% × 0.7 = 26.25) beats the Flamethrower option (10 × 3 shots × 75% × 1 for
            // Penetration X = 22.5) and the Rocket Launcher (5 × 75% × 1.5 = 5.625). Every weapon carried counts: the
            // Sergeant's Pistol (2 × 75% × 0.45 = 0.675) and 3 Riflemen with an Assault Rifle (2.1) and a Pistol (0.675) each
            // (8.325): 35.25. Durability 25 × 1.5 = 37.5. 105.75 + 18.75 = 124.5 → 125.
            var p = Parts("Heavy Weapons Team");
            Assert.That(p.Firepower, Is.EqualTo(35.25).Within(1e-6));
            Assert.That(p.Total, Is.EqualTo(125));
        }

        [Test]
        public void EveryWeaponASoldierCarriesCounts()
        {
            // A soldier with a gun and a melee weapon counts both: a Drakkin Footman's ranged weapon and blade add up.
            var catalog = UnitCatalog.Load();
            var squad = catalog.Available.Single(u => u.displayName == "Drakkin Squad");
            var footman = squad.Roster().Last();
            Assert.That(footman.weapons.Count, Is.GreaterThan(1), "shoots and fights in melee");
            var faction = catalog.Factions.First(f => f.Has(squad));
            double each = footman.weapons.Sum(w => SupplyCost.WeaponValue(footman, w, faction));
            double best = footman.weapons.Max(w => SupplyCost.WeaponValue(footman, w, faction));
            Assert.That(each, Is.GreaterThan(best));
            double expected = squad.Roster().Sum(s => s.weapons.Sum(w => SupplyCost.WeaponValue(s, w, faction)));
            Assert.That(Parts("Drakkin Squad").Firepower, Is.EqualTo(expected).Within(1e-6));
        }

        [Test]
        public void HitChanceIsCappedAt100Percent()
        {
            // The ISF Ranger (100%) with the Sniper Rifle (+50%) hits 100%, no more: 10 × 1.0 × 0.6 = 6. Its Anti-Materiel
            // Rifle option (10 × 100% × 1 for Penetration X = 10) is worth more.
            var ranger = Unit("ISF Ranger").leader;
            var sniper = ranger.weapons.Single();
            Assert.That(SupplyCost.HitChance(ranger, WeaponStats.For(sniper, FactionOf(Unit("ISF Ranger")))), Is.EqualTo(1.0));
            Assert.That(Parts("ISF Ranger").Firepower, Is.EqualTo(10).Within(1e-6), "the Anti-Materiel Rifle: 10 × 100% × 1");
        }

        [Test]
        public void AbilitiesAreCountedOncePerUnit()
        {
            Assert.That(Parts("Master Sergeant Jakoby").ActiveAbilities, Is.EqualTo(1), "two Frag Grenades, one ability");
            var mech = Parts("Olympian Mech");
            Assert.That((mech.ActiveAbilities, mech.PassiveAbilities), Is.EqualTo((1, 1)), "Iron Claw and Stabilizers");
        }
    }
}
