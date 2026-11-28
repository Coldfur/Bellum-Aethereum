using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

namespace Eldoria.Core
{
    /// <summary>
    /// The roll-off for turn order, made once at the start of a battle and kept for the rest of it. Every player rolls a
    /// six-sided die: the highest roll goes first, the next highest second, and so on. Players who tie roll again among
    /// themselves (as many times as it takes) to settle their places. Works for any number of players (two today).
    ///
    /// The dice come from the operating system's cryptographic random source rather than a clock-seeded
    /// <see cref="System.Random"/>: games started close together in time would otherwise get the same result over and
    /// over (the same player going first game after game).
    /// </summary>
    public static class TurnOrder
    {
        public const int DieSides = 6;

        /// <summary>One die roll, 1–6, from the operating system's random source.</summary>
        public static int RollDie() => RandomNumberGenerator.GetInt32(1, DieSides + 1);

        /// <summary>A whole number in [min, max), from the operating system's random source (e.g. the shared dice seed).</summary>
        public static int Next(int min, int max) => RandomNumberGenerator.GetInt32(min, max);

        /// <summary>The outcome of a roll-off.</summary>
        public class Result
        {
            /// <summary>Player indexes in turn order: Order[0] goes first.</summary>
            public int[] Order;
            /// <summary>Each player's rolls, in the order they were made (more than one when they had to break a tie).</summary>
            public List<int>[] Rolls;

            /// <summary>The player who goes first.</summary>
            public int First => Order[0];

            /// <summary>Where <paramref name="player"/> comes in the turn order (0 = first).</summary>
            public int PlaceOf(int player) => Array.IndexOf(Order, player);
        }

        /// <summary>
        /// Rolls off for turn order between <paramref name="players"/> players (2 or more). <paramref name="die"/> rolls one
        /// die (1–6); leave it out for the real dice (tests give their own).
        /// </summary>
        public static Result Roll(int players, Func<int> die = null)
        {
            if (players < 1) throw new ArgumentOutOfRangeException(nameof(players), "At least one player is needed.");
            die ??= RollDie;
            var rolls = Enumerable.Range(0, players).Select(_ => new List<int>()).ToArray();
            var order = new List<int>(players);
            Place(Enumerable.Range(0, players).ToList(), rolls, order, die);
            return new Result { Order = order.ToArray(), Rolls = rolls };
        }

        /// <summary>The <paramref name="group"/> (players tied so far) roll; each set of equal rolls is settled in turn.</summary>
        private static void Place(List<int> group, List<int>[] rolls, List<int> order, Func<int> die)
        {
            if (group.Count == 1) { order.Add(group[0]); return; }
            var thisRoll = new Dictionary<int, int>();
            foreach (int p in group)
            {
                int r = die();
                if (r < 1 || r > DieSides) throw new InvalidOperationException($"A die rolled {r}.");
                thisRoll[p] = r;
                rolls[p].Add(r);
            }
            foreach (var tied in group.GroupBy(p => thisRoll[p]).OrderByDescending(g => g.Key))
                Place(tied.ToList(), rolls, order, die);
        }
    }
}
