using System.Collections;
using Eldoria.Gameplay;
using Eldoria.Rules;
using Eldoria.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Eldoria.Tests
{
    /// <summary>
    /// The your-turn bell rings when this player's turn starts, and only then: against the AI that's each new turn; in
    /// multiplayer the north player hears it when their own part of the turn starts, not when the south player's does.
    /// </summary>
    public class TurnBellPlayTests
    {
        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            TestArmies.LoadScene("CubeRoom");
            yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown() => CombatAudio.LocalSide = Side.Player;

        [Test]
        public void AgainstTheAiTheBellRingsAtTheStartOfThePlayersTurnOnly()
        {
            Assert.That(CombatAudio.LocalSide, Is.EqualTo(Side.Player), "the battle set it: the player is south");
            int before = CombatAudio.BellsPlayed;
            Turns.StartSideTurn(Side.AI);
            Assert.That(CombatAudio.BellsPlayed, Is.EqualTo(before), "not for the AI's turn");
            Turns.StartNextTurn();
            Assert.That(CombatAudio.BellsPlayed, Is.EqualTo(before + 1), "the player's turn");
        }

        [Test]
        public void TheNorthPlayerHearsItOnTheirOwnTurn()
        {
            CombatAudio.LocalSide = Side.AI;   // playing north in multiplayer
            int before = CombatAudio.BellsPlayed;
            Turns.StartNextTurn();
            Assert.That(CombatAudio.BellsPlayed, Is.EqualTo(before), "the south player's turn: no bell");
            Turns.StartSideTurn(Side.AI);
            Assert.That(CombatAudio.BellsPlayed, Is.EqualTo(before + 1), "their own turn: the bell");
        }
    }
}
