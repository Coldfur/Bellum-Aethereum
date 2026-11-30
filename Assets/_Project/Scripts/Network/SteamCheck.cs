using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Steamworks;
using UnityEngine;

namespace Eldoria.Network
{
    /// <summary>
    /// A self-test of the Steam side of multiplayer on one computer, off unless the game is started with -steamCheck.
    /// Needs Steam running and signed in. Checks that Steam starts (as the test app, 480), that messages go through a
    /// Steam connection reliably and in order (a socket pair over Steam's local network loopback, the same code the game
    /// uses between two players), and that hosting opens a lobby that shows up in the game list.
    /// It can't play a real game: Steam allows one account per computer, so two players need two computers.
    /// Passes with exit code 0. Usage:
    ///   BellumAethereum.exe -batchmode -nographics -steamCheck -logFile steam.log
    /// </summary>
    public class SteamCheck : MonoBehaviour
    {
        private int problems;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!System.Environment.GetCommandLineArgs().Contains("-steamCheck")) return;
            var go = new GameObject("SteamCheck");
            DontDestroyOnLoad(go);
            go.AddComponent<SteamCheck>();
        }

        private void Check(bool ok, string what)
        {
            if (ok) Debug.Log($"[Eldoria] Steam check ok: {what}");
            else
            {
                problems++;
                Debug.LogWarning($"[Eldoria] Steam check FAILED: {what}");
            }
        }

        private static IEnumerator Until(System.Func<bool> condition, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        private IEnumerator Start()
        {
            yield return Run();
            Debug.Log(problems == 0 ? "[Eldoria] Steam check PASSED" : $"[Eldoria] Steam check FAILED ({problems} problem(s))");
            Application.Quit(problems == 0 ? 0 : 1);
        }

        private IEnumerator Run()
        {
            SteamService.AllowInBatchMode = true;
            bool started = SteamService.EnsureStarted();
            Check(started, started ? $"Steam started (signed in as {SteamService.PlayerName}, app {SteamUtils.GetAppID()})" : $"Steam started: {SteamService.InitError}");
            if (!started) yield break;
            Check(SteamUtils.GetAppID().m_AppId == SteamService.TestAppId, "running as the test app (Spacewar, 480)");

            // ---- Messages through a Steam connection (both ends here)
            var one = new SteamNetworkingIdentity();
            var two = new SteamNetworkingIdentity();
            bool paired = SteamNetworkingSockets.CreateSocketPair(out var a, out var b, true, ref one, ref two);
            Check(paired, "Steam socket pair opened");
            if (paired)
            {
                var sender = SteamLink.Wrap(a);
                var receiver = SteamLink.Wrap(b);
                var sent = Enumerable.Range(1, 200).Select(i => $"{{\"type\":\"order\",\"seq\":{i}}}").ToList();
                sent.Add("big:" + new string('x', 60000) + "ü");   // larger than one packet, and not just ASCII
                bool allSent = sent.All(sender.Send);
                Check(allSent, $"{sent.Count} messages sent");
                var got = new List<string>();
                yield return Until(() => { got.AddRange(receiver.Poll()); return got.Count >= sent.Count; }, 10f);
                Check(got.SequenceEqual(sent), $"all arrived, in order, unchanged ({got.Count}/{sent.Count})");
                Check(receiver.Send("reply"), "reply sent");
                var back = new List<string>();
                yield return Until(() => { back.AddRange(sender.Poll()); return back.Count > 0; }, 5f);
                Check(back.SequenceEqual(new[] { "reply" }), "reply arrived");
                sender.Close();
                receiver.Close();
            }

            // ---- Hosting opens a lobby the game list finds
            var host = SteamLink.Host();
            yield return Until(() => host.LobbyReady || host.Error != null, 20f);
            Check(host.LobbyReady, host.Error ?? $"lobby {host.Lobby} opened");
            Check(host.IsListening, "waiting for an opponent");
            if (host.LobbyReady)
            {
                // The host's place on Steam's network goes in the lobby once Steam has measured its relays.
                yield return Until(() => { host.Poll(); return host.LocationPublished; }, 30f);
                Check(host.LocationPublished, "the host's network location is in the lobby (for ping)");
                var browser = new SteamLobbyBrowser();
                bool found = false;
                for (int attempt = 0; attempt < 3 && !found; attempt++)
                {
                    browser.Refresh();
                    yield return Until(() => !browser.Searching, 20f);
                    found = browser.Games.Any(g => g.Lobby == host.Lobby);
                    if (!found) yield return new WaitForSecondsRealtime(2f);
                }
                Check(browser.Error == null, browser.Error ?? $"game list answered ({browser.Games.Count} game(s))");
                var mine = browser.Games.FirstOrDefault(g => g.Lobby == host.Lobby);
                // A game opened moments ago is often listed before Steam has its location: the browser asks for it.
                // As the server browser does: fetch the list again soon while the ping is missing.
                int listedPing = mine.PingMs, fetches = 1;
                float giveUp = Time.realtimeSinceStartup + 20f;
                while (found && mine.PingMs < 0 && Time.realtimeSinceStartup < giveUp)
                {
                    yield return null;
                    if (!browser.RefreshDue(SteamLobbyBrowser.QuickRefreshSeconds * 10f)) { mine = browser.Games.FirstOrDefault(g => g.Lobby == host.Lobby); continue; }
                    browser.Refresh();
                    fetches++;
                    yield return Until(() => !browser.Searching, 20f);
                    mine = browser.Games.FirstOrDefault(g => g.Lobby == host.Lobby);
                }
                if (listedPing < 0 && mine.PingMs >= 0) Debug.Log($"[Eldoria] Steam check: the ping wasn't in the first list yet; it came after {fetches} fetches.");
                Check(found, "the hosted game is in the list");
                Check(found && mine.SameVersion && mine.Host == SteamService.PlayerName, "listed with this version and the host's name");
                Check(found && mine.PingMs >= 0, $"the server browser shows a ping ({mine.PingMs} ms to this computer)");
                Check(found && mine.WaitingSeconds >= 0 && mine.WaitingSeconds < 300, $"and how long the host has waited ({mine.WaitingSeconds} s)");
                Debug.Log($"[Eldoria] Steam check: listed as host {mine.Host}, region '{mine.Country}', ping {mine.PingMs} ms.");
                Check(browser.TryBest(null, out var best) && best.Lobby == host.Lobby, "Quick Connect would pick it");
                Check(!browser.TryBest(new[] { host.Lobby }, out _), "and nothing once it has been tried");
                browser.Dispose();

                // Joining your own game is refused (the other player must be on another Steam account).
                var self = SteamLink.Join(host.Lobby);
                yield return Until(() => self.Error != null || self.IsConnected, 15f);
                Check(self.Error != null && !self.IsConnected, $"joining your own game is refused ({self.Error})");
                self.Close();
            }
            host.Close();
        }
    }
}
