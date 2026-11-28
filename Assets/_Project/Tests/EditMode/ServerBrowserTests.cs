using System.Linq;
using Eldoria.Network;
using NUnit.Framework;

namespace Eldoria.Tests
{
    /// <summary>The server browser's order and Quick Connect's choice (no Steam needed).</summary>
    public class ServerBrowserTests
    {
        private static SteamLobbyBrowser.Game Game(ulong lobby, int ping, bool sameVersion = true, int waiting = 30) =>
            new SteamLobbyBrowser.Game { Lobby = lobby, Host = "Host " + lobby, PingMs = ping, SameVersion = sameVersion, WaitingSeconds = waiting };

        [Test]
        public void GamesAreListedSameVersionFirstThenLowestPing()
        {
            var ranked = SteamLobbyBrowser.Ranked(new[]
            {
                Game(1, 120), Game(2, -1), Game(3, 20, sameVersion: false), Game(4, 45), Game(5, 45, waiting: 300),
            });
            // Unknown ping after known ones; equal pings: the host waiting longest first; other versions last.
            Assert.That(ranked.Select(g => g.Lobby), Is.EqualTo(new ulong[] { 5, 4, 1, 2, 3 }));
        }

        [Test]
        public void QuickConnectPicksTheBestJoinableGameAndSkipsOnesTried()
        {
            var browser = new SteamLobbyBrowser();
            browser.Games.AddRange(new[] { Game(1, 80), Game(2, 30), Game(3, 10, sameVersion: false) });
            Assert.That(browser.TryBest(null, out var best), Is.True);
            Assert.That(best.Lobby, Is.EqualTo(2UL), "lowest ping of the same version (not the other version's 10 ms)");
            Assert.That(browser.TryBest(new[] { 2UL }, out best), Is.True);
            Assert.That(best.Lobby, Is.EqualTo(1UL), "the next one once the best has been tried");
            Assert.That(browser.TryBest(new[] { 1UL, 2UL }, out _), Is.False, "none left: Quick Connect hosts instead");
        }
    }
}
