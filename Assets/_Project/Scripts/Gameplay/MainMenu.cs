using System.Collections.Generic;
using System.Linq;
using Eldoria.Network;
using Eldoria.Rules;
using Eldoria.Units;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldoria.Gameplay
{
    /// <summary>
    /// The main menu (Scenes/MainMenu, the first scene the game opens):
    ///   Play - choose a map, then build an army; confirming a valid army starts a game on that map against an AI army.
    ///   Multiplayer - play another person over the network. On Steam: Quick Connect joins the best open game (or hosts
    ///     one if there's none); or one player Hosts (and can invite a Steam friend) and the other picks it in the server
    ///     browser or accepts the invite. Or directly: one Hosts and tells the other their IP
    ///     address, the other Joins by typing it in. The host chooses the map, both build an army, and the battle starts
    ///     when both are ready.
    ///   Quit - closes the program (in the Unity editor, stops Play mode).
    ///   Turn timer - On/Off (off by default) and its length (10 minutes by default); remembered between sessions.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        /// <summary>The scene names (they must be in the build settings).</summary>
        public const string MenuScene = "MainMenu";
        public const string GameScene = "UrbanDemo";

        private GUIStyle titleStyle, subtitleStyle, buttonStyle, optionStyle, optionLabelStyle, mapButtonStyle;

        /// <summary>True while the player is choosing a map (after Play, before the army builder).</summary>
        public bool ChoosingMap { get; private set; }

        /// <summary>The map the next battle is fought on (the Boxed in unless another is chosen).</summary>
        public static Battlefield ChosenMap { get; private set; } = Battlefields.UrbanDemo;

        /// <summary>Play: choose a map first.</summary>
        public void OpenMapChoice()
        {
            Builder = null;
            ChoosingMap = true;
        }

        /// <summary>Chooses the map for the next battle and opens the army builder.</summary>
        public void ChooseMap(Battlefield map)
        {
            ChosenMap = map ?? Battlefields.UrbanDemo;
            ChoosingMap = false;
            // Multiplayer: the host's choice is the map for both players.
            if (MultiplayerSession.Active != null) MultiplayerSession.Active.ChooseMap(ChosenMap.Scene);
            OpenArmyBuilder();
        }

        // ------------------------------------------------------------------ Multiplayer pages

        public enum MultiplayerPage { None, HostOrJoin, Hosting, Joining, SteamHosting, SteamBrowse, SteamJoining, QuickConnect, Lobby, WaitingForArmies }

        /// <summary>Which multiplayer page is showing (None: not in the multiplayer menus).</summary>
        public MultiplayerPage Page { get; private set; }
        private string joinAddress;
        private Vector2 browseScroll;
        private const string JoinAddressPref = "Eldoria.JoinAddress";

        public void OpenMultiplayer()
        {
            MultiplayerSession.Leave();
            quickConnect = false;
            Builder = null;
            ChoosingMap = false;
            Page = MultiplayerPage.HostOrJoin;
        }

        /// <summary>Host: wait for the other player to join on <see cref="NetConnection.DefaultPort"/>.</summary>
        public MultiplayerSession Host(bool loopbackOnly = false)
        {
            var session = MultiplayerSession.HostGame(NetConnection.DefaultPort, loopbackOnly);
            Page = MultiplayerPage.Hosting;
            return session;
        }

        /// <summary>Join: connect to the host at <paramref name="address"/>.</summary>
        public MultiplayerSession Join(string address)
        {
            address = (address ?? "").Trim();
            joinAddress = address;
            try { PlayerPrefs.SetString(JoinAddressPref, address); PlayerPrefs.Save(); } catch { }
            var session = MultiplayerSession.JoinGame(address);
            Page = MultiplayerPage.Joining;
            return session;
        }

        /// <summary>Host on Steam: open a lobby the other player can find in their game list or be invited to.</summary>
        public MultiplayerSession HostSteam()
        {
            var session = MultiplayerSession.HostSteamGame();
            Page = MultiplayerPage.SteamHosting;
            return session;
        }

        /// <summary>The server browser: the games hosted on Steam (refreshed every so often while it's open).</summary>
        public void BrowseSteam()
        {
            MultiplayerSession.Leave();
            quickConnect = false;
            steamGames ??= new SteamLobbyBrowser();
            steamGames.Refresh();
            Page = MultiplayerPage.SteamBrowse;
        }

        /// <summary>Join the game hosted in a Steam lobby.</summary>
        public MultiplayerSession JoinSteam(ulong lobby, string hostName = null)
        {
            joiningHost = hostName;
            joinStarted = Time.realtimeSinceStartup;
            var session = MultiplayerSession.JoinSteamGame(lobby);
            Page = MultiplayerPage.SteamJoining;
            return session;
        }

        /// <summary>
        /// Quick Connect: join the best open game on Steam (same version, lowest ping, then waiting longest). If joining it
        /// fails (someone else got there first), the next is tried; if there are none, this player hosts one and waits, and
        /// the next player to Quick Connect joins them.
        /// </summary>
        public void QuickConnect()
        {
            MultiplayerSession.Leave();
            quickConnect = true;
            quickTried.Clear();
            steamGames ??= new SteamLobbyBrowser();
            steamGames.Refresh();
            Page = MultiplayerPage.QuickConnect;
        }

        private SteamLobbyBrowser steamGames;
        private string joiningHost;
        private float joinStarted;
        private bool quickConnect;
        private readonly HashSet<ulong> quickTried = new HashSet<ulong>();
        private const float JoinTimeoutSeconds = 20f;
        /// <summary>How often the server browser (and a Quick Connect host's check for other waiting hosts) refreshes.</summary>
        private const float BrowserRefreshSeconds = 12f;

        /// <summary>Quick Connect: joins the next best game, or hosts when there's none left to try.</summary>
        private void QuickConnectNext()
        {
            if (steamGames.TryBest(quickTried, out var game))
            {
                quickTried.Add(game.Lobby);
                MultiplayerSession.Leave();
                JoinSteam(game.Lobby, game.Host).QuickMatch = true;
            }
            else
            {
                MultiplayerSession.Leave();
                HostSteam().QuickMatch = true;
            }
        }

        /// <summary>Moves Quick Connect along (searching, joining, and hosting while it waits).</summary>
        private void UpdateQuickConnect()
        {
            if (!quickConnect || steamGames == null) return;
            var session = MultiplayerSession.Active;
            if (session != null && session.IsConnected) { quickConnect = false; return; }
            switch (Page)
            {
                case MultiplayerPage.QuickConnect:
                    if (steamGames.Error == null && !steamGames.Searching) QuickConnectNext();
                    break;
                case MultiplayerPage.SteamJoining:
                    // That game filled up, closed or didn't answer: try the next one.
                    if (session == null || session.Error != null || Time.realtimeSinceStartup > joinStarted + JoinTimeoutSeconds) QuickConnectNext();
                    break;
                case MultiplayerPage.SteamHosting:
                    // Two players who Quick Connect at the same moment would both host and wait for ever: while waiting,
                    // look again now and then, and if another game is waiting the one with the newer lobby joins the older.
                    if (!(session?.Link is SteamLink link) || !link.LobbyReady) break;
                    if (steamGames.Searching) break;
                    if (Time.realtimeSinceStartup < steamGames.LastRefresh + BrowserRefreshSeconds) break;
                    if (steamGames.LastRefresh > quickHostChecked)
                    {
                        quickHostChecked = steamGames.LastRefresh;
                        var older = steamGames.Games.Where(g => g.SameVersion && g.Lobby < link.Lobby && !quickTried.Contains(g.Lobby)).ToList();
                        if (older.Count > 0)
                        {
                            var g = SteamLobbyBrowser.Ranked(older)[0];
                            quickTried.Add(g.Lobby);
                            MultiplayerSession.Leave();
                            JoinSteam(g.Lobby, g.Host).QuickMatch = true;
                            break;
                        }
                    }
                    steamGames.Refresh();
                    break;
            }
        }

        private float quickHostChecked = float.NegativeInfinity;

        /// <summary>Accepting a Steam invite (or "Join Game" on a friend) goes straight into their game.</summary>
        private void JoinSteamInvite()
        {
            if (!SteamService.IsReady) return;
            var session = MultiplayerSession.Active;
            if (session != null && session.BattleStarted) return;
            if (!SteamService.TakePendingInvite(out var lobby)) return;
            OpenMultiplayer();
            quickConnect = false;
            JoinSteam(lobby);
        }

        /// <summary>Leaves the multiplayer menus (and the game with the other player, if any) for the main menu.</summary>
        public void LeaveMultiplayer()
        {
            MultiplayerSession.Leave();
            quickConnect = false;
            Builder = null;
            ChoosingMap = false;
            Page = MultiplayerPage.None;
        }

        /// <summary>
        /// Multiplayer: this player's army is ready. It's checked like any army, sent to the other player, and the battle
        /// starts once both are ready. Returns why the army isn't valid (empty if it was sent).
        /// </summary>
        public List<string> SubmitMultiplayerArmy(Faction faction, IReadOnlyList<UnitTemplate> army, IReadOnlyList<UnitLoadout> loadouts = null)
        {
            if (!ArmyBuilderScreen.CatalogCanFieldArmies(UnitCatalog.Load())) return new List<string> { ArmyBuilderScreen.NoArmiesMessage };
            var problems = faction == null ? new List<string> { "Choose a faction first." } : ArmyRules.Problems(army, faction);
            if (problems.Count > 0 || MultiplayerSession.Active == null) return problems;
            lastArmy = new List<UnitTemplate>(army);
            lastLoadouts = loadouts?.Select(l => l?.Clone()).ToList();
            lastFaction = faction;
            Builder = null;
            Page = MultiplayerPage.WaitingForArmies;
            MultiplayerSession.Active.SubmitArmy(faction, army, loadouts);
            return problems;
        }

        /// <summary>Moves the multiplayer pages along as the connection and the other player progress.</summary>
        private void UpdateMultiplayer()
        {
            var session = MultiplayerSession.Active;
            if (Page == MultiplayerPage.None || Page == MultiplayerPage.HostOrJoin || session == null) return;
            if (session.Lost || session.BattleStarted) return;
            bool connecting = Page == MultiplayerPage.Hosting || Page == MultiplayerPage.Joining ||
                              Page == MultiplayerPage.SteamHosting || Page == MultiplayerPage.SteamJoining;
            if (connecting && session.IsConnected)
            {
                Page = MultiplayerPage.Lobby;
                // The host picks the battlefield; the other player waits for it.
                if (session.Role == NetRole.Host) OpenMapChoice();
            }
            if (Page == MultiplayerPage.Lobby && session.Role == NetRole.Client && Builder == null && !string.IsNullOrEmpty(session.MapScene))
            {
                ChosenMap = Battlefields.All.FirstOrDefault(b => b.Scene == session.MapScene) ?? ChosenMap;
                OpenArmyBuilder();
            }
        }

        private static string MapName(string scene) =>
            Battlefields.All.FirstOrDefault(b => b.Scene == scene)?.Name ?? scene;

        private void DrawMultiplayer()
        {
            var session = MultiplayerSession.Active;
            float w = Mathf.Min(640f, Screen.width - 40f), h = Mathf.Min(520f, Screen.height - 40f);
            GUILayout.BeginArea(new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h));
            var heading = new GUIStyle(titleStyle) { fontSize = 36 };
            var text = new GUIStyle(subtitleStyle) { wordWrap = true };
            var big = new GUIStyle(subtitleStyle) { fontSize = 26, fontStyle = FontStyle.Bold };
            big.normal.textColor = new Color(0.95f, 0.78f, 0.3f);
            GUILayout.Label("MULTIPLAYER", heading);
            GUILayout.Space(16f);

            if (session != null && session.Lost)
            {
                GUILayout.Label(session.Error ?? "The connection to the other player was lost.", text);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Back", buttonStyle, GUILayout.Height(50f))) OpenMultiplayer();
                GUILayout.EndArea();
                return;
            }

            switch (Page)
            {
                case MultiplayerPage.HostOrJoin:
                    bool steam = SteamService.EnsureStarted();
                    GUI.enabled = steam;
                    if (GUILayout.Button("Quick Connect", buttonStyle, GUILayout.Height(64f))) QuickConnect();
                    GUILayout.Label($"Joins the best open game on Steam, or hosts one for the next player. Quick Connect battles have a {MultiplayerSession.QuickMatchTurnMinutes:0} minute turn timer.", text);
                    GUILayout.Space(8f);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Host on Steam", buttonStyle, GUILayout.Height(56f))) { quickConnect = false; HostSteam(); }
                    if (GUILayout.Button("Server browser", buttonStyle, GUILayout.Height(56f))) BrowseSteam();
                    GUILayout.EndHorizontal();
                    GUI.enabled = true;
                    if (!steam) GUILayout.Label(SteamService.InitError ?? "Steam isn't available.", text);
                    else GUILayout.Label($"Signed in to Steam as {SteamService.PlayerName}", text);
                    GUILayout.Space(18f);
                    GUILayout.Label("Direct: one player hosts and tells the other their IP address; the other types it in.", text);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Host by IP", buttonStyle, GUILayout.Height(56f))) Host();
                    if (GUILayout.Button("Join by IP", buttonStyle, GUILayout.Height(56f)))
                    {
                        Page = MultiplayerPage.Joining;
                        joinAddress = PlayerPrefs.GetString(JoinAddressPref, "");
                    }
                    GUILayout.EndHorizontal();
                    GUILayout.Space(18f);
                    // Only on this computer, and only shown here, to this player.
                    GUILayout.Label($"Your record: {MultiplayerRecord.Summary()}", text);
                    break;

                case MultiplayerPage.SteamHosting:
                    if (session != null && session.Error != null) { GUILayout.Label(session.Error, text); break; }
                    var hostLink = session?.Link as SteamLink;
                    if (hostLink == null || !hostLink.LobbyReady) { GUILayout.Label("Opening a game on Steam…", text); break; }
                    GUILayout.Label("Waiting for an opponent…", big);
                    GUILayout.Space(8f);
                    if (quickConnect) GUILayout.Label("No open games right now, so you're hosting one: the next player to Quick Connect joins you.", text);
                    GUILayout.Label("Your game is listed in the server browser, or invite a Steam friend:", text);
                    GUILayout.Space(8f);
                    if (GUILayout.Button("Invite a friend", buttonStyle, GUILayout.Height(54f))) hostLink.InviteFriend();
                    GUILayout.Label("(opens the Steam overlay)", text);
                    break;

                case MultiplayerPage.SteamBrowse:
                    if (steamGames == null) break;
                    if (!steamGames.Searching && Time.realtimeSinceStartup > steamGames.LastRefresh + BrowserRefreshSeconds) steamGames.Refresh();
                    DrawServerBrowser(text, h);
                    break;

                case MultiplayerPage.QuickConnect:
                    if (steamGames != null && steamGames.Error != null) GUILayout.Label(steamGames.Error, text);
                    else GUILayout.Label("Looking for an open game on Steam…", big);
                    break;

                case MultiplayerPage.SteamJoining:
                    if (session != null && session.Error != null) GUILayout.Label(session.Error, text);
                    else GUILayout.Label(string.IsNullOrEmpty(joiningHost) ? "Joining the game on Steam…" : $"Joining {joiningHost}'s game on Steam…", text);
                    if (quickConnect) GUILayout.Label("(Quick Connect)", text);
                    break;

                case MultiplayerPage.Hosting:
                    if (session != null && session.Error != null) GUILayout.Label(session.Error, text);
                    else
                    {
                        GUILayout.Label("Waiting for the other player to join…", text);
                        GUILayout.Space(10f);
                        GUILayout.Label("Give them your IP address:", text);
                        var addresses = NetConnection.LocalAddresses();
                        if (addresses.Count == 0) GUILayout.Label("(couldn't find this computer's address)", text);
                        foreach (var a in addresses) GUILayout.Label(a, big);
                        GUILayout.Label($"Port {NetConnection.DefaultPort}", text);
                        GUILayout.Space(6f);
                        GUILayout.Label("Over the internet, they need your public IP address, and your router must forward " +
                                        $"TCP port {NetConnection.DefaultPort} to this computer.", text);
                    }
                    break;

                case MultiplayerPage.Joining:
                    GUILayout.Label("The host's IP address:", text);
                    bool connecting = session != null && session.Error == null && !session.IsConnected;
                    GUI.enabled = !connecting;
                    var field = new GUIStyle(GUI.skin.textField) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
                    joinAddress = GUILayout.TextField(joinAddress ?? "", 64, field, GUILayout.Height(44f));
                    GUILayout.Space(10f);
                    if (GUILayout.Button("Connect", buttonStyle, GUILayout.Height(54f)) && !string.IsNullOrWhiteSpace(joinAddress)) Join(joinAddress);
                    GUI.enabled = true;
                    if (connecting) GUILayout.Label($"Connecting to {joinAddress}…", text);
                    else if (session != null && session.Error != null) GUILayout.Label(session.Error, text);
                    break;

                case MultiplayerPage.Lobby:
                    string opponent = (session?.Link as SteamLink)?.OpponentName;
                    GUILayout.Label(string.IsNullOrEmpty(opponent) ? "Connected!" : $"Connected to {opponent}!", big);
                    GUILayout.Label("The host is choosing the battlefield…", text);
                    break;

                case MultiplayerPage.WaitingForArmies:
                    GUILayout.Label("Your army is ready.", big);
                    if (session != null && !string.IsNullOrEmpty(session.MapScene)) GUILayout.Label($"Battlefield: {MapName(session.MapScene)}", text);
                    GUILayout.Label(session != null && session.RemoteArmy == null
                        ? "Waiting for your opponent to finish their army…"
                        : "Starting the battle…", text);
                    if (session != null && session.Error != null) GUILayout.Label(session.Error, text);
                    break;
            }

            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Page == MultiplayerPage.HostOrJoin ? "Back" : "Cancel", buttonStyle, GUILayout.Height(50f)))
            {
                if (Page == MultiplayerPage.HostOrJoin) LeaveMultiplayer();
                else OpenMultiplayer();
            }
            GUILayout.EndArea();
        }

        /// <summary>The server browser: one row per game hosted on Steam (best first), with Join, Refresh and Host.</summary>
        private void DrawServerBrowser(GUIStyle text, float h)
        {
            var head = new GUIStyle(text) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            var cell = new GUIStyle(text) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            const float region = 80f, ping = 90f, waiting = 100f, join = 110f;

            GUILayout.Label("SERVER BROWSER", head);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Host", head);
            GUILayout.Label("Region", head, GUILayout.Width(region));
            GUILayout.Label("Ping", head, GUILayout.Width(ping));
            GUILayout.Label("Waiting", head, GUILayout.Width(waiting));
            GUILayout.Space(join);
            GUILayout.EndHorizontal();

            browseScroll = GUILayout.BeginScrollView(browseScroll, GUILayout.Height(Mathf.Max(120f, h - 360f)));
            if (steamGames.Error != null) GUILayout.Label(steamGames.Error, text);
            else if (steamGames.Games.Count == 0)
                GUILayout.Label(steamGames.Searching ? "Looking for games on Steam…" : "No games are being hosted. Host one, or refresh.", text);
            foreach (var game in steamGames.Games)
            {
                GUILayout.BeginHorizontal(GUILayout.Height(40f));
                GUILayout.Label(game.SameVersion ? game.Host : $"{game.Host} (different version)", cell, GUILayout.Height(40f));
                GUILayout.Label(string.IsNullOrEmpty(game.Country) ? "-" : game.Country, cell, GUILayout.Width(region), GUILayout.Height(40f));
                GUILayout.Label(game.PingMs < 0 ? "-" : $"{game.PingMs} ms", cell, GUILayout.Width(ping), GUILayout.Height(40f));
                GUILayout.Label(Waiting(game.WaitingSeconds), cell, GUILayout.Width(waiting), GUILayout.Height(40f));
                GUI.enabled = game.SameVersion;
                if (GUILayout.Button("Join", optionStyle, GUILayout.Width(join), GUILayout.Height(40f))) JoinSteam(game.Lobby, game.Host);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            GUI.enabled = !steamGames.Searching;
            if (GUILayout.Button(steamGames.Searching ? "Refreshing…" : "Refresh", buttonStyle, GUILayout.Height(50f))) steamGames.Refresh();
            GUI.enabled = true;
            if (GUILayout.Button("Host a game", buttonStyle, GUILayout.Height(50f))) HostSteam();
            GUILayout.EndHorizontal();
        }

        private static string Waiting(int seconds) =>
            seconds < 0 ? "-" : seconds < 60 ? "< 1 min" : $"{seconds / 60} min";

        /// <summary>The army builder, while it's open (null on the main menu itself).</summary>
        public ArmyBuilderScreen Builder { get; private set; }

        /// <summary>The player's last confirmed army and its faction: the builder starts from it when that faction is chosen again.</summary>
        private static List<UnitTemplate> lastArmy;
        private static List<UnitLoadout> lastLoadouts;
        private static Faction lastFaction;

        /// <summary>Forgets the last confirmed army: the builder starts from the demo army again.</summary>
        public static void ForgetLastArmy()
        {
            lastArmy = null;
            lastLoadouts = null;
            lastFaction = null;
            ChosenMap = Battlefields.UrbanDemo;
        }

        /// <summary>Opens the army builder (after the map is chosen).</summary>
        public void OpenArmyBuilder() => Builder = new ArmyBuilderScreen(UnitCatalog.Load(), lastFaction, lastArmy, lastLoadouts);

        /// <summary>
        /// Starts a battle with this faction and army, if it's valid: the AI picks a random faction (of those with a Commander) and builds a random valid
        /// army from it, and both go to the chosen map. Returns why the army isn't valid (empty if the battle started).
        /// </summary>
        /// <param name="loadouts">Each unit's weapon swaps and equipment (same order as <paramref name="army"/>), if any.</param>
        public static List<string> StartBattle(Faction faction, IReadOnlyList<UnitTemplate> army, IReadOnlyList<UnitLoadout> loadouts = null)
        {
            var catalog = UnitCatalog.Load();
            if (!ArmyBuilderScreen.CatalogCanFieldArmies(catalog)) return new List<string> { ArmyBuilderScreen.NoArmiesMessage };
            var problems = faction == null ? new List<string> { "Choose a faction first." } : ArmyRules.Problems(army, faction);
            if (problems.Count > 0) return problems;
            var rng = Core.GameRandom.Shared;
            // The AI only picks a faction that can field a valid army (one with a Commander).
            var factions = catalog != null ? catalog.Factions.Where(f => ArmyBuilderScreen.FactionCanFieldArmy(catalog, f)).ToList() : new List<Faction>();
            var aiFaction = factions.Count > 0 ? factions[rng.Next(factions.Count)] : faction;
            // The AI's plan (its faction's, at the chosen difficulty) and an army for it (random on Easy).
            var plan = AI.AIPlans.For(aiFaction, AI.AISettings.Difficulty);
            var aiArmy = AI.AIArmyBuilder.Build(catalog != null ? catalog.UnitsFor(aiFaction) : army, aiFaction, plan, rng);
            ArmySelection.AIPlanId = plan.Id;
            lastArmy = new List<UnitTemplate>(army);
            lastLoadouts = loadouts?.Select(l => l?.Clone()).ToList();
            lastFaction = faction;
            ArmySelection.Set(army, aiArmy, faction, aiFaction, loadouts);
            ArmySelection.DeploymentPhase = true;
            SceneManager.LoadScene(ChosenMap.Scene);
            return problems;
        }

        /// <summary>Closes the program (in the editor: stops Play mode).</summary>
        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Back to this menu (e.g. from the end-of-battle banner).</summary>
        public static void BackToMenu()
        {
            Network.MultiplayerSession.Leave();   // leaving a multiplayer battle ends the game for both players
            SceneManager.LoadScene(MenuScene);
        }

        private void OnGUI()
        {
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 72, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                titleStyle.normal.textColor = new Color(0.95f, 0.78f, 0.3f);
                subtitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
                subtitleStyle.normal.textColor = new Color(0.75f, 0.77f, 0.82f);
                buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold };
                optionStyle = new GUIStyle(GUI.skin.button) { fontSize = 18 };
                optionLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
                mapButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = 16, wordWrap = true, richText = true, alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(20, 20, 12, 12) };
            }

            JoinSteamInvite();
            UpdateQuickConnect();
            UpdateMultiplayer();
            bool multiplayer = Page != MultiplayerPage.None;
            var session = MultiplayerSession.Active;
            if (multiplayer && session != null && session.Lost) { Builder = null; ChoosingMap = false; }

            if (Builder != null)
            {
                var result = Builder.Draw();
                if (result == ArmyBuilderScreen.Result.Back)
                {
                    // Multiplayer: the host goes back to the map choice; the other player leaves the game.
                    if (!multiplayer || (session != null && session.Role == NetRole.Host)) OpenMapChoice();
                    else OpenMultiplayer();
                }
                else if (result == ArmyBuilderScreen.Result.Confirmed)
                {
                    if (multiplayer) SubmitMultiplayerArmy(Builder.Faction, Builder.Army, Builder.Loadouts);
                    else StartBattle(Builder.Faction, Builder.Army, Builder.Loadouts);
                }
                return;
            }
            if (ChoosingMap)
            {
                DrawMapChoice();
                return;
            }
            if (multiplayer)
            {
                DrawMultiplayer();
                return;
            }

            float cx = Screen.width / 2f, cy = Screen.height / 2f;
            GUI.Label(new Rect(cx - 500f, cy - 220f, 1000f, 100f), "BELLUM AETHEREUM", titleStyle);
            GUI.Label(new Rect(cx - 400f, cy - 125f, 800f, 30f), "Turn-based tactics", subtitleStyle);
            if (!ArmyBuilderScreen.CatalogCanFieldArmies(UnitCatalog.Load()))
                GUI.Label(new Rect(cx - 400f, cy - 95f, 800f, 30f), "No Commanders yet: battles can't be started.", subtitleStyle);

            const float w = 260f, h = 60f;
            if (GUI.Button(new Rect(cx - w / 2f, cy - 40f, w, h), "Play", buttonStyle)) OpenMapChoice();
            if (GUI.Button(new Rect(cx - w / 2f, cy + 35f, w, h), "Multiplayer", buttonStyle)) OpenMultiplayer();
            if (GUI.Button(new Rect(cx - w / 2f, cy + 110f, w, h), "Quit", buttonStyle)) Quit();

            // Options: the turn timer (off by default; 10 minutes by default).
            bool timerOn = TurnTimerSettings.Enabled;
            if (GUI.Button(new Rect(cx - w / 2f, cy + 200f, w, 40f), $"Turn timer: {(timerOn ? "On" : "Off")}", optionStyle))
                TurnTimerSettings.Enabled = !timerOn;
            GUI.enabled = timerOn;
            if (GUI.Button(new Rect(cx - w / 2f, cy + 250f, 50f, 36f), "<", optionStyle)) StepMinutes(-1);
            GUI.Label(new Rect(cx - w / 2f + 50f, cy + 250f, w - 100f, 36f), $"{TurnTimerSettings.Minutes:0.#} min per turn", optionLabelStyle);
            if (GUI.Button(new Rect(cx + w / 2f - 50f, cy + 250f, 50f, 36f), ">", optionStyle)) StepMinutes(+1);
            GUI.enabled = true;

            // The AI's difficulty (Normal by default), remembered between sessions.
            var difficulty = AI.AISettings.Difficulty;
            if (GUI.Button(new Rect(cx - w / 2f, cy + 296f, w, 40f), $"AI difficulty: {difficulty}", optionStyle))
                AI.AISettings.Difficulty = AI.AISettings.Next(difficulty);
        }

        private Vector2 mapScroll;

        /// <summary>The map choice: one button per map, with its description (scrolling if the window is too short for them all).</summary>
        private void DrawMapChoice()
        {
            float w = Mathf.Min(760f, Screen.width - 40f), h = Mathf.Min(720f, Screen.height - 40f);
            GUILayout.BeginArea(new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h));
            var heading = new GUIStyle(titleStyle) { fontSize = 36 };
            GUILayout.Label("CHOOSE A BATTLEFIELD", heading);
            GUILayout.Space(16f);
            mapScroll = GUILayout.BeginScrollView(mapScroll, false, true);
            // Each button's height is worked out here: the layout would measure the 24 pt title line at the body's 16 pt
            // and cut off the end of the description. (Room is left for the scroll bar.)
            float buttonWidth = w - 30f;
            var titleStyle24 = new GUIStyle(mapButtonStyle) { fontSize = 24, fontStyle = FontStyle.Bold };
            var pad = mapButtonStyle.padding;
            foreach (var map in Battlefields.All)
            {
                float titleHeight = titleStyle24.CalcHeight(new GUIContent(map.Name), buttonWidth) - pad.vertical;
                float bodyHeight = mapButtonStyle.CalcHeight(new GUIContent(map.Description), buttonWidth) - pad.vertical;
                float height = Mathf.Max(110f, titleHeight + bodyHeight + pad.vertical + 8f);
                if (GUILayout.Button($"<size=24><b>{map.Name}</b></size>\n{map.Description}", mapButtonStyle,
                        GUILayout.Width(buttonWidth), GUILayout.Height(height)))
                    ChooseMap(map);
                GUILayout.Space(10f);
            }
            GUILayout.EndScrollView();
            GUILayout.Space(10f);
            if (GUILayout.Button(Page != MultiplayerPage.None ? "Leave" : "Back", buttonStyle, GUILayout.Height(50f)))
            {
                if (Page != MultiplayerPage.None) OpenMultiplayer();   // the host leaves the game with the other player
                else ChoosingMap = false;
            }
            GUILayout.EndArea();
        }

        /// <summary>Moves the turn timer length to the next shorter or longer option.</summary>
        public static void StepMinutes(int direction)
        {
            var options = TurnTimerSettings.MinuteOptions;
            int i = System.Array.FindIndex(options, m => Mathf.Approximately(m, TurnTimerSettings.Minutes));
            if (i < 0) i = System.Array.IndexOf(options, TurnTimerSettings.DefaultMinutes);
            TurnTimerSettings.Minutes = options[Mathf.Clamp(i + direction, 0, options.Length - 1)];
        }
    }
}
