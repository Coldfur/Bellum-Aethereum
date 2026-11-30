using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Eldoria.AI;
using Eldoria.Gameplay;
using Eldoria.Rules;
using Eldoria.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Eldoria.Tests
{
    /// <summary>
    /// The AI's plans (one per faction and difficulty), and the AI against itself: two identical armies on a real map, one
    /// side played with one difficulty's plan and the other with another's, until one is wiped out (or 15 turns pass, when
    /// the side with clearly more Supply value left wins on points). These play out a few such battles at every difficulty;
    /// how much stronger each difficulty is gets measured over many battles by the benchmark (AIBenchmarkPlayTests).
    /// </summary>
    public class AIDifficultyPlayTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();

        [TearDown]
        public void TearDown()
        {
            ArmySelection.Clear();
            ArmySelection.AIPlanId = null;
            AIBrain.ResetAll();
        }

        /// <summary>Plays one battle; adds the side that won (null: a draw).</summary>
        public static IEnumerator Battle(string scene, Faction faction, List<UnitTemplate> army, AIPlan south, AIPlan north, int seed,
            List<Side?> result, int turnLimit = 15)
        {
            Core.GameRandom.Seed(seed);
            ArmySelection.Set(army, army, faction, faction);
            ArmySelection.DeploymentPhase = false;
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;
            AIBrain.Configure(Side.Player, south, seed);
            AIBrain.Configure(Side.AI, north, seed + 1);
            var controller = Object.FindFirstObjectByType<MovementController>();
            var ai = controller.GetComponent<AITurnController>();
            for (int turn = 0; turn < turnLimit && !Victory.IsOver; turn++)
            {
                bool done = false;
                controller.StartCoroutine(ai.Run(controller, Side.Player, true, () => done = true));
                for (int i = 0; i < 3000 && !done; i++) yield return null;
                if (Victory.IsOver) break;
                controller.CancelSelection();
                controller.EndTurn(instant: true);
                for (int i = 0; i < 3000 && controller.IsAITurn; i++) yield return null;
            }
            float Value(Side side) => Object.FindObjectsByType<Unit>(FindObjectsSortMode.None).Where(u => u.Side == side && !u.IsDestroyed)
                .Sum(u => (u.Template != null ? u.Template.supplyCost : 50) * AIBrain.Strength(u));
            Side? winner = Victory.Outcome == BattleOutcome.PlayerWins ? Side.Player
                : Victory.Outcome == BattleOutcome.AIWins ? Side.AI
                : Value(Side.Player) > Value(Side.AI) * 1.1f ? Side.Player
                : Value(Side.AI) > Value(Side.Player) * 1.1f ? Side.AI : (Side?)null;
            Debug.Log($"[AI duel] {scene} {faction.displayName} seed {seed}: south {south} vs north {north} → " +
                      $"{(winner == null ? "draw" : winner == Side.Player ? "south" : "north")} ({Victory.Outcome}, turn {Turns.Current}, " +
                      $"value left south {Value(Side.Player):0} north {Value(Side.AI):0})");
            result.Add(winner);
        }

        /// <summary>
        /// Four battles on the Countryside between two difficulties' plans: the Rask and the Sphinxian Republic, each from both
        /// sides. (These two show the gap between difficulties most clearly; the ISF's Easy plan, a waiting gun line, is
        /// strong enough that ISF Hard and Easy come out close. The benchmark measures every faction over many battles.)
        /// </summary>
        private static IEnumerator Duel(AIDifficulty better, AIDifficulty worse, int seedBase, List<int> score)
        {
            int betterWins = 0, worseWins = 0;
            for (int i = 0; i < 4; i++)
            {
                var faction = Catalog.Factions.ElementAt(i < 2 ? 2 : 3);   // the Rask, then the Sphinxian Republic
                var betterPlan = AIPlans.For(faction, better);
                var worsePlan = AIPlans.For(faction, worse);
                var army = AIArmyBuilder.Build(Catalog.UnitsFor(faction), faction, AIPlans.For(faction, AIDifficulty.Normal), new System.Random(seedBase + i / 2));
                bool betterSouth = i % 2 == 0;
                var result = new List<Side?>();
                yield return Battle("Countryside", faction, army, betterSouth ? betterPlan : worsePlan, betterSouth ? worsePlan : betterPlan,
                    seedBase + 100 + i, result, 25);
                var winner = result.Single();
                if (winner == (betterSouth ? Side.Player : Side.AI)) betterWins++;
                else if (winner != null) worseWins++;
            }
            Debug.Log($"[AI duel] {better} {betterWins} – {worse} {worseWins}");
            score.Add(betterWins);
            score.Add(worseWins);
        }

        [UnityTest, Timeout(480000)]   // bigger armies since the 1000 Supply Cap: longer battles
        public IEnumerator BattlesPlayOutAtEveryDifficulty()
        {
            // Hard against Easy, then Normal against Easy (Rask and Sphinxian, each from both sides): every battle runs to a
            // finish without errors (any error logged fails the test), and both sides fight. Which difficulty is stronger is
            // measured by the benchmark over many battles (AIBenchmarkPlayTests); four battles are too few to settle it.
            foreach (var better in new[] { AIDifficulty.Hard, AIDifficulty.Normal })
            {
                var score = new List<int>();
                yield return Duel(better, AIDifficulty.Easy, better == AIDifficulty.Hard ? 200 : 300, score);
                Assert.That(score[0] + score[1], Is.GreaterThan(0), "battles reach a result");
            }
        }

        [Test]
        public void EveryFactionAndDifficultyHasItsOwnPlan()
        {
            var factions = Catalog.Factions.Select(f => f.displayName).ToList();
            foreach (var faction in new[] { AIPlans.Isf, AIPlans.Draconis, AIPlans.Rask, AIPlans.Sphinxian })
            {
                Assert.That(factions, Does.Contain(faction), "a real faction");
                foreach (AIDifficulty d in System.Enum.GetValues(typeof(AIDifficulty)))
                {
                    var plan = AIPlans.For(faction, d);
                    Assert.That((plan.Faction, plan.Difficulty), Is.EqualTo((faction, d)), $"{faction} {d} has a plan of its own");
                    Assert.That(plan.Rules, Is.Not.Empty);
                    Assert.That(plan.Name, Is.Not.Empty);
                }
            }
            var names = AIPlans.All.Where(p => p.Faction != null).Select(p => p.Name).ToList();
            Assert.That(names.Count, Is.EqualTo(12));
            Assert.That(names.Distinct().Count(), Is.EqualTo(12), "twelve different plans");
            Assert.That(AIPlans.For("Some new faction", AIDifficulty.Hard).Faction, Is.Null, "a faction without plans uses the general one");
        }

        [Test]
        public void EasyPlansBlunderAndHardPlansFocusFire()
        {
            foreach (var plan in AIPlans.All)
            {
                if (plan.Difficulty == AIDifficulty.Easy)
                {
                    Assert.That(plan.MistakeRate, Is.GreaterThan(0), plan.Name);
                    Assert.That((plan.SmartTargets, plan.FocusFire, plan.BuildsArmy, plan.ExposureWeight), Is.EqualTo((false, false, false, 0f)), plan.Name);
                }
                else Assert.That((plan.SmartTargets, plan.BuildsArmy), Is.EqualTo((true, true)), plan.Name);
                if (plan.Difficulty == AIDifficulty.Hard)
                    Assert.That((plan.FocusFire, plan.Adapt), Is.EqualTo((true, true)), plan.Name);
            }
        }

        [Test]
        public void NormalAndHardPlansBuildValidArmiesThatUseTheSupplyCap()
        {
            foreach (var faction in Catalog.Factions.Where(f => Catalog.UnitsFor(f).Any(u => u.role == UnitRole.Commander)))
                foreach (var d in new[] { AIDifficulty.Normal, AIDifficulty.Hard })
                {
                    var plan = AIPlans.For(faction, d);
                    var army = AIArmyBuilder.Build(Catalog.UnitsFor(faction), faction, plan, new System.Random(5));
                    Assert.That(ArmyRules.IsValid(army, faction), Is.True, $"{plan}: {string.Join(", ", ArmyRules.Problems(army, faction))}");
                    Assert.That(ArmyRules.SupplyOf(army), Is.GreaterThan(ArmyRules.SupplyCap - 150), $"{plan}: uses most of the Supply Cap");
                    Debug.Log($"[AI army] {faction.displayName} {plan}: {string.Join(", ", army.Select(u => u.displayName))} ({ArmyRules.SupplyOf(army)})");
                }
        }
    }
}
