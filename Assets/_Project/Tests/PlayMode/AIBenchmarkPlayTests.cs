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
    /// A benchmark for tuning the AI, not part of the normal test run (run it by name or with the AIBenchmark category):
    /// mirror battles (both sides the same army) across maps and factions, each faction's plan at one difficulty against
    /// its plan at another, each pairing played with the stronger side in the south and then in the north. Logs a line per
    /// battle and a summary: wins, draws, battles that hit the turn limit and the average length, overall and per faction.
    /// Set AI_BENCH_VERBOSE=1 for a turn-by-turn log; AI_BENCH_FACTION (an index) to play only one faction.
    /// </summary>
    [Category("AIBenchmark")]
    public class AIBenchmarkPlayTests
    {
        private static UnitCatalog Catalog => UnitCatalog.Load();
        private static int TurnLimit => int.TryParse(System.Environment.GetEnvironmentVariable("AI_BENCH_TURNS"), out int t) ? t : 25;

        /// <summary>
        /// AI_BENCH_TWEAK: comma-separated changes to the stronger side's plan, to measure what helps, e.g.
        /// "nofallback,nofocus,nosmart,noadapt,exposure=0,cover=6,aggression=1.5,advance" ("advance": every unit just advances).
        /// </summary>
        private static AIPlan Tweak(AIPlan plan)
        {
            var spec = System.Environment.GetEnvironmentVariable("AI_BENCH_TWEAK");
            if (string.IsNullOrEmpty(spec)) return plan;
            var p = plan.Clone();
            p.Name += $" [{spec}]";
            foreach (var part in spec.Split(','))
            {
                var kv = part.Split('=');
                float v = kv.Length > 1 ? float.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                switch (kv[0].Trim())
                {
                    case "nofallback": p.FallbackBelow = 0f; break;
                    case "nofocus": p.FocusFire = false; break;
                    case "nosmart": p.SmartTargets = false; break;
                    case "noadapt": p.Adapt = false; break;
                    case "exposure": p.ExposureWeight = v; break;
                    case "cover": p.CoverWeight = v; break;
                    case "envelope": p.EnvelopeWeight = v; break;
                    case "aggression": p.Aggression = v; break;
                    case "advance": p.Rules = new List<RoleRule> { new RoleRule(UnitKind.Any, PlanRole.Advance) }; break;
                    case "push": p.Rules = new List<RoleRule> { new RoleRule(UnitKind.Any, PlanRole.PushLead), new RoleRule(UnitKind.Any, PlanRole.Escort) }; break;
                }
            }
            return p;
        }

        private static string[] MapsFromEnv(string[] fallback)
        {
            var m = System.Environment.GetEnvironmentVariable("AI_BENCH_MAPS");
            return string.IsNullOrEmpty(m) ? fallback : m.Split(',');
        }

        [TearDown]
        public void TearDown()
        {
            ArmySelection.Clear();
            ArmySelection.AIPlanId = null;
            AIBrain.ResetAll();
        }

        private class Tally
        {
            public int Wins, Losses, Draws, Stalemates, Turns, Battles;
            /// <summary>Per battle: Supply value the stronger side had left minus the weaker side's.</summary>
            public readonly List<float> Margins = new List<float>();
            public string Margin()
            {
                if (Margins.Count == 0) return "";
                float mean = Margins.Average();
                float sd = Margins.Count > 1 ? Mathf.Sqrt(Margins.Sum(m => (m - mean) * (m - mean)) / (Margins.Count - 1)) : 0f;
                return $"; margin {mean:+0;-0} ± {sd / Mathf.Sqrt(Margins.Count):0}";
            }
        }

        private static IEnumerator Battle(string scene, Faction faction, List<UnitTemplate> army, AIPlan south, AIPlan north, int seed,
            List<(Side? winner, int turns, bool stalemate, float south, float north)> result)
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
            bool verbose = System.Environment.GetEnvironmentVariable("AI_BENCH_VERBOSE") == "1";
            var logField = typeof(MovementController).GetField("recentLog", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            void Dump(string who)
            {
                if (!verbose) return;
                var lines = (List<string>)logField.GetValue(controller);
                Debug.Log($"[AI verbose] turn {Turns.Current} {who}: " + string.Join(" | ", lines));
                foreach (var u in Object.FindObjectsByType<Unit>(FindObjectsSortMode.None).Where(u => !u.IsDestroyed).OrderBy(u => u.Side))
                    Debug.Log($"[AI verbose]   {(u.Side == Side.Player ? "S" : "N")} {u.DisplayName}: {u.LivingSoldiers.Count()} alive, leader at {u.Leader?.Position:0}, role {AIBrain.For(u.Side).IntentFor(u)}");
            }
            for (int turn = 0; turn < TurnLimit && !Victory.IsOver; turn++)
            {
                bool done = false;
                controller.StartCoroutine(ai.Run(controller, Side.Player, true, () => done = true));
                for (int i = 0; i < 3000 && !done; i++) yield return null;
                Dump("south");
                if (Victory.IsOver) break;
                controller.CancelSelection();
                controller.EndTurn(instant: true);
                for (int i = 0; i < 3000 && controller.IsAITurn; i++) yield return null;
                Dump("north");
            }
            float Value(Side side) => Object.FindObjectsByType<Unit>(FindObjectsSortMode.None).Where(u => u.Side == side && !u.IsDestroyed)
                .Sum(u => (u.Template != null ? u.Template.supplyCost : 50) * AIBrain.Strength(u));
            bool stalemate = !Victory.IsOver;
            Side? winner = Victory.Outcome == BattleOutcome.PlayerWins ? Side.Player
                : Victory.Outcome == BattleOutcome.AIWins ? Side.AI
                : Value(Side.Player) > Value(Side.AI) * 1.1f ? Side.Player
                : Value(Side.AI) > Value(Side.Player) * 1.1f ? Side.AI : (Side?)null;
            Debug.Log($"[AI bench] {scene} {Short(faction)} seed {seed}: south {south} vs north {north} → " +
                      $"{(winner == null ? "draw" : winner == Side.Player ? "south" : "north")}{(stalemate ? " on points" : "")} at turn {Turns.Current} " +
                      $"(left: south {Value(Side.Player):0}, north {Value(Side.AI):0})");
            result.Add((winner, Turns.Current, stalemate, Value(Side.Player), Value(Side.AI)));
        }

        private static string Short(Faction f) => f.displayName switch
        {
            AIPlans.Isf => "ISF", AIPlans.Draconis => "Draconis", AIPlans.Rask => "Rask", AIPlans.Sphinxian => "Sphinxian", _ => f.displayName,
        };

        private static IEnumerator Matchup(AIDifficulty better, AIDifficulty worse, string[] scenes, int seedBase)
        {
            var total = new Tally();
            var perFaction = new Dictionary<string, Tally>();
            var factions = Catalog.Factions.Where(f => Catalog.UnitsFor(f).Any(u => u.role == UnitRole.Commander)).ToList();
            if (int.TryParse(System.Environment.GetEnvironmentVariable("AI_BENCH_FACTION"), out int only))
                factions = new List<Faction> { Catalog.Factions.ElementAt(only) };
            int n = 0;
            int reps = int.TryParse(System.Environment.GetEnvironmentVariable("AI_BENCH_REPS"), out int rr) ? rr : 1;
            foreach (var scene in MapsFromEnv(scenes))
                foreach (var faction in factions)
                for (int rep = 0; rep < reps; rep++)
                {
                    var betterPlan = Tweak(AIPlans.For(faction, better));
                    var worsePlan = AIPlans.For(faction, worse);
                    var armyPlan = betterPlan.BuildsArmy ? betterPlan : AIPlans.For(faction, AIDifficulty.Normal);
                    var army = AIArmyBuilder.Build(Catalog.UnitsFor(faction), faction, armyPlan, new System.Random(seedBase + n));
                    if (!perFaction.TryGetValue(Short(faction), out var tally)) perFaction[Short(faction)] = tally = new Tally();
                    foreach (bool betterSouth in new[] { true, false })
                    {
                        var r = new List<(Side? winner, int turns, bool stalemate, float south, float north)>();
                        yield return Battle(scene, faction, army, betterSouth ? betterPlan : worsePlan, betterSouth ? worsePlan : betterPlan,
                            seedBase + 1000 + n * 2 + (betterSouth ? 0 : 1), r);
                        var (winner, turns, stalemate, southLeft, northLeft) = r.Single();
                        float margin = betterSouth ? southLeft - northLeft : northLeft - southLeft;
                        foreach (var t in new[] { total, tally })
                        {
                            t.Battles++;
                            t.Turns += turns;
                            t.Margins.Add(margin);
                            if (stalemate) t.Stalemates++;
                            if (winner == null) t.Draws++;
                            else if (winner == (betterSouth ? Side.Player : Side.AI)) t.Wins++;
                            else t.Losses++;
                        }
                    }
                    n++;
                }
            foreach (var kv in perFaction)
                Debug.Log($"[AI bench] SUMMARY {kv.Key} {better} vs {worse}: {kv.Value.Wins}-{kv.Value.Losses}-{kv.Value.Draws}, {kv.Value.Stalemates} at the limit{kv.Value.Margin()}");
            Debug.Log($"[AI bench] SUMMARY {better} vs {worse}: {total.Wins} wins, {total.Losses} losses, {total.Draws} draws in {total.Battles} battles; " +
                      $"{total.Stalemates} reached turn {TurnLimit}; average length {(float)total.Turns / Mathf.Max(1, total.Battles):0.0} turns{total.Margin()}");
        }

        private static readonly string[] Maps = { "Countryside", "Jungle", "Desert" };

        [UnityTest, Explicit, Timeout(3600000)]
        public IEnumerator HardVsEasy() => Matchup(AIDifficulty.Hard, AIDifficulty.Easy, Maps, 7000);

        [UnityTest, Explicit, Timeout(3600000)]
        public IEnumerator HardVsNormal() => Matchup(AIDifficulty.Hard, AIDifficulty.Normal, Maps, 8000);

        [UnityTest, Explicit, Timeout(3600000)]
        public IEnumerator NormalVsEasy() => Matchup(AIDifficulty.Normal, AIDifficulty.Easy, Maps, 9000);

        [UnityTest, Explicit, Timeout(3600000)]
        public IEnumerator FortSolsticeObjective() => Matchup(AIDifficulty.Hard, AIDifficulty.Normal, new[] { "FortSolstice" }, 9500);
    }
}
