using System;
using System.Collections.Generic;
using System.Linq;
using Eldoria.Core;
using Eldoria.Gameplay;
using Eldoria.Network;
using NUnit.Framework;

namespace Eldoria.Tests
{
    /// <summary>The turn order roll-off, the Quick Connect turn timer and the local multiplayer record.</summary>
    public class TurnOrderTests
    {
        private static Func<int> Dice(params int[] rolls)
        {
            var queue = new Queue<int>(rolls);
            return () => queue.Dequeue();
        }

        [Test]
        public void HighestRollGoesFirst()
        {
            var r = TurnOrder.Roll(2, Dice(2, 5));
            Assert.AreEqual(new[] { 1, 0 }, r.Order);
            Assert.AreEqual(1, r.First);
            Assert.AreEqual(new[] { 2 }, r.Rolls[0].ToArray());
            Assert.AreEqual(new[] { 5 }, r.Rolls[1].ToArray());
        }

        [Test]
        public void TiesAreRolledAgain()
        {
            var r = TurnOrder.Roll(2, Dice(4, 4, 3, 3, 6, 1));
            Assert.AreEqual(new[] { 0, 1 }, r.Order);
            Assert.AreEqual(new[] { 4, 3, 6 }, r.Rolls[0].ToArray());
            Assert.AreEqual(new[] { 4, 3, 1 }, r.Rolls[1].ToArray());
        }

        [Test]
        public void MoreThanTwoPlayersAreAllPlaced()
        {
            // Four players roll 3, 6, 3, 1: player 1 first, then players 0 and 2 roll off (2 to 5), then player 3.
            var r = TurnOrder.Roll(4, Dice(3, 6, 3, 1, 2, 5));
            Assert.AreEqual(new[] { 1, 2, 0, 3 }, r.Order);
            Assert.AreEqual(0, r.PlaceOf(1));
            Assert.AreEqual(3, r.PlaceOf(3));
            Assert.AreEqual(new[] { 3, 2 }, r.Rolls[0].ToArray());
            Assert.AreEqual(new[] { 1 }, r.Rolls[3].ToArray());
        }

        [Test]
        public void RealDiceAreFair()
        {
            // 6000 two-player roll-offs: each player should go first about half the time (well inside 45–55%), and
            // the result shouldn't come in long streaks.
            int firsts = 0, longestStreak = 0, streak = 0, last = -1;
            for (int i = 0; i < 6000; i++)
            {
                int first = TurnOrder.Roll(2).First;
                if (first == 0) firsts++;
                streak = first == last ? streak + 1 : 1;
                last = first;
                longestStreak = Math.Max(longestStreak, streak);
            }
            Assert.That(firsts, Is.InRange(2700, 3300), "player 0 went first " + firsts + " times out of 6000");
            Assert.That(longestStreak, Is.LessThan(25));
            var faces = Enumerable.Range(0, 6000).Select(_ => TurnOrder.RollDie()).ToList();
            Assert.That(faces.All(f => f >= 1 && f <= 6));
            for (int f = 1; f <= 6; f++) Assert.That(faces.Count(x => x == f), Is.InRange(800, 1200), "face " + f);
        }

        [Test]
        public void RollOffDecidesWhoDeploysSouthAndTheTimer()
        {
            var hostWins = MultiplayerSession.NewStart(TurnOrder.Roll(2, Dice(6, 2)), quickMatch: false);
            Assert.IsTrue(hostWins.hostIsSouth);
            Assert.AreEqual(0f, hostWins.turnMinutes);
            Assert.That(hostWins.seed, Is.GreaterThan(0));
            Assert.AreEqual("Turn order roll-off: you rolled 6 to 2: you go first.", MultiplayerSession.DescribeRollOff(hostWins, localIsHost: true));
            Assert.AreEqual("Turn order roll-off: you rolled 2 to 6: your opponent goes first.", MultiplayerSession.DescribeRollOff(hostWins, localIsHost: false));

            var clientWins = MultiplayerSession.NewStart(TurnOrder.Roll(2, Dice(3, 3, 1, 4)), quickMatch: true);
            Assert.IsFalse(clientWins.hostIsSouth);
            Assert.AreEqual(MultiplayerSession.QuickMatchTurnMinutes, clientWins.turnMinutes);
            Assert.AreEqual(10f, MultiplayerSession.QuickMatchTurnMinutes);
            Assert.AreEqual("Turn order roll-off: you rolled 3 to 3, then 4 to 1 (ties are rolled again): you go first.",
                MultiplayerSession.DescribeRollOff(clientWins, localIsHost: false));
        }

        [Test]
        public void QuickConnectTimerOverridesThePlayersOwnOption()
        {
            TurnTimerSettings.ResetToDefaults();
            try
            {
                Assert.IsFalse(TurnTimerSettings.EffectiveEnabled);
                TurnTimerSettings.MatchMinutes = 10f;
                Assert.IsTrue(TurnTimerSettings.EffectiveEnabled);
                Assert.AreEqual(600f, TurnTimerSettings.EffectiveSeconds);
                TurnTimerSettings.Enabled = true;
                TurnTimerSettings.Minutes = 2f;
                Assert.AreEqual(600f, TurnTimerSettings.EffectiveSeconds);
                TurnTimerSettings.MatchMinutes = null;
                Assert.AreEqual(120f, TurnTimerSettings.EffectiveSeconds);
            }
            finally
            {
                TurnTimerSettings.MatchMinutes = null;
                TurnTimerSettings.ResetToDefaults();
            }
        }

        [Test]
        public void RecordCountsEachBattleOnce()
        {
            bool was = MultiplayerRecord.Enabled;
            MultiplayerRecord.Enabled = true;
            MultiplayerRecord.ResetAll();
            try
            {
                Assert.AreEqual("No multiplayer battles played yet.", MultiplayerRecord.Summary());
                MultiplayerRecord.Finish(MatchResult.Win);          // no battle under way: ignored
                Assert.AreEqual(0, MultiplayerRecord.Played);

                MultiplayerRecord.BattleStarted();
                Assert.IsTrue(MultiplayerRecord.InBattle);
                MultiplayerRecord.Finish(MatchResult.Win);
                MultiplayerRecord.Finish(MatchResult.Loss);         // already counted
                Assert.AreEqual(1, MultiplayerRecord.Wins);
                Assert.AreEqual(0, MultiplayerRecord.Losses);

                MultiplayerRecord.BattleStarted(); MultiplayerRecord.Finish(MatchResult.Win);
                MultiplayerRecord.BattleStarted(); MultiplayerRecord.Finish(MatchResult.Loss);
                MultiplayerRecord.BattleStarted(); MultiplayerRecord.Finish(MatchResult.Draw);
                MultiplayerRecord.BattleStarted(); MultiplayerRecord.Finish(MatchResult.None);   // dropped connection
                Assert.AreEqual(4, MultiplayerRecord.Played);
                Assert.AreEqual("2 wins, 1 loss, 1 draw (67% won)", MultiplayerRecord.Summary());
                Assert.IsFalse(MultiplayerRecord.InBattle);

                MultiplayerRecord.Enabled = false;                  // batch mode: nothing is kept
                MultiplayerRecord.BattleStarted();
                Assert.IsFalse(MultiplayerRecord.InBattle);
            }
            finally
            {
                MultiplayerRecord.ResetAll();
                MultiplayerRecord.Enabled = was;
            }
        }
    }
}
