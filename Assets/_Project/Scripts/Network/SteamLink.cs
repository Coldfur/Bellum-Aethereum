using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Steamworks;
using UnityEngine;

namespace Eldoria.Network
{
    /// <summary>
    /// A connection to the other player through Steam: peer-to-peer over Steam's relay network (so no IP addresses, port
    /// forwarding or firewall rules), found through a Steam lobby.
    /// Hosting creates a public lobby tagged as this game (<see cref="SteamService.LobbyGameValue"/>, with the protocol
    /// version and host's name) and listens for the player who joins it; the host can also invite a Steam friend into it
    /// through the overlay. Joining enters the lobby and connects to its owner. Messages go reliably and in order on one
    /// connection; everything runs on the main thread (Steam's callbacks run from <see cref="SteamService"/>).
    /// </summary>
    public sealed class SteamLink : INetLink
    {
        private const int VirtualPort = 0;
        private const int MaxPerPoll = 32;

        private HSteamListenSocket listen = HSteamListenSocket.Invalid;
        private HSteamNetConnection connection = HSteamNetConnection.Invalid;
        private Callback<SteamNetConnectionStatusChangedCallback_t> statusCallback;
        private CallResult<LobbyCreated_t> lobbyCreated;
        private CallResult<LobbyEnter_t> lobbyEntered;
        private readonly List<string> inbox = new List<string>();
        private readonly IntPtr[] received = new IntPtr[MaxPerPoll];
        private bool closed;
        private bool hosting;
        private bool locationPublished;

        public bool IsConnected { get; private set; }
        public bool IsListening => hosting && !IsConnected && !closed && Error == null;
        public string Error { get; private set; }
        public bool Lost { get; private set; }

        /// <summary>The Steam lobby this game is in (0 until it's created or entered).</summary>
        public ulong Lobby { get; private set; }
        /// <summary>The lobby is up and other players can find or be invited to it (hosting).</summary>
        public bool LobbyReady => hosting && Lobby != 0;
        /// <summary>The host's place on Steam's network is in the lobby (so others see their ping to it).</summary>
        public bool LocationPublished => locationPublished;
        /// <summary>The other player's Steam name (once known).</summary>
        public string OpponentName { get; private set; }

        private SteamLink() { }

        /// <summary>Hosts a game: opens a lobby and waits for one player to join it.</summary>
        public static SteamLink Host()
        {
            var link = new SteamLink { hosting = true };
            if (!SteamService.EnsureStarted()) { link.Error = SteamService.InitError; return link; }
            link.statusCallback = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(link.OnStatusChanged);
            link.listen = SteamNetworkingSockets.CreateListenSocketP2P(VirtualPort, 0, null);
            if (link.listen == HSteamListenSocket.Invalid) { link.Error = "Steam couldn't open a connection to listen on."; return link; }
            link.lobbyCreated = CallResult<LobbyCreated_t>.Create(link.OnLobbyCreated);
            link.lobbyCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, 2));
            return link;
        }

        /// <summary>Joins the game hosted in <paramref name="lobby"/> (from the game list or a friend's invite).</summary>
        public static SteamLink Join(ulong lobby)
        {
            var link = new SteamLink();
            if (!SteamService.EnsureStarted()) { link.Error = SteamService.InitError; return link; }
            link.statusCallback = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(link.OnStatusChanged);
            link.lobbyEntered = CallResult<LobbyEnter_t>.Create(link.OnLobbyEntered);
            link.lobbyEntered.Set(SteamMatchmaking.JoinLobby(new CSteamID(lobby)));
            return link;
        }

        /// <summary>For the self-test: wraps one end of a connection that is already open (a Steam socket pair).</summary>
        internal static SteamLink Wrap(HSteamNetConnection open) =>
            new SteamLink { connection = open, IsConnected = true };

        /// <summary>Opens Steam's overlay to invite a friend into this lobby (hosting).</summary>
        public void InviteFriend()
        {
            if (LobbyReady) SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(Lobby));
        }

        private void OnLobbyCreated(LobbyCreated_t result, bool ioFailure)
        {
            if (closed) return;
            if (ioFailure || result.m_eResult != EResult.k_EResultOK)
            {
                Error = $"Steam couldn't create the lobby ({(ioFailure ? "network error" : result.m_eResult.ToString())}).";
                return;
            }
            Lobby = result.m_ulSteamIDLobby;
            var id = new CSteamID(Lobby);
            SteamMatchmaking.SetLobbyData(id, SteamService.LobbyGameKey, SteamService.LobbyGameValue);
            SteamMatchmaking.SetLobbyData(id, SteamService.LobbyVersionKey, MultiplayerSession.ProtocolVersion.ToString());
            SteamMatchmaking.SetLobbyData(id, SteamService.LobbyHostKey, SteamService.PlayerName);
            SteamMatchmaking.SetLobbyData(id, SteamService.LobbyCountryKey, SteamUtils.GetIPCountry() ?? "");
            SteamMatchmaking.SetLobbyData(id, SteamService.LobbySinceKey, SteamUtils.GetServerRealTime().ToString());
            PublishLocation();
            SteamFriends.SetRichPresence("connect", "+connect_lobby " + Lobby);   // friends can "Join Game" from Steam
            Debug.Log($"[Eldoria] Steam lobby {Lobby} open.");
        }

        /// <summary>
        /// Puts where this host is on Steam's network in the lobby, for the server browser's ping estimate. Steam only knows
        /// it once it has measured its relays (a few seconds after starting), so it's tried again until it works.
        /// </summary>
        private void PublishLocation()
        {
            if (locationPublished || !hosting || Lobby == 0) return;
            if (SteamNetworkingUtils.GetLocalPingLocation(out var here) < 0f) return;
            SteamNetworkingUtils.ConvertPingLocationToString(ref here, out var text, Constants.k_cchMaxSteamNetworkingPingLocationString);
            if (string.IsNullOrEmpty(text)) return;   // measured, but not written out yet
            bool set = SteamMatchmaking.SetLobbyData(new CSteamID(Lobby), SteamService.LobbyLocationKey, text);
            Debug.Log($"[Eldoria] Steam lobby location ({text.Length} chars) {(set ? "published" : "REFUSED")}.");
            locationPublished = set;
        }

        private void OnLobbyEntered(LobbyEnter_t result, bool ioFailure)
        {
            if (closed) return;
            if (ioFailure || result.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                Error = ioFailure ? "Couldn't reach Steam to join the game." : "That game is full or has closed.";
                return;
            }
            Lobby = result.m_ulSteamIDLobby;
            var lobby = new CSteamID(Lobby);
            var owner = SteamMatchmaking.GetLobbyOwner(lobby);
            if (owner == SteamUser.GetSteamID())
            {
                Error = "That's your own game: the other player must join from their Steam account.";
                return;
            }
            if (SteamMatchmaking.GetLobbyData(lobby, SteamService.LobbyVersionKey) != MultiplayerSession.ProtocolVersion.ToString())
            {
                Error = "That game is a different version of Bellum Aethereum.";
                return;
            }
            OpponentName = SteamFriends.GetFriendPersonaName(owner);
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(owner);
            connection = SteamNetworkingSockets.ConnectP2P(ref identity, VirtualPort, 0, null);
            if (connection == HSteamNetConnection.Invalid) Error = "Steam couldn't connect to the host.";
        }

        private void OnStatusChanged(SteamNetConnectionStatusChangedCallback_t change)
        {
            if (closed) return;
            var info = change.m_info;
            switch (info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
                    // Hosting: someone is connecting to our listen socket. The first is the opponent; turn others away.
                    if (!hosting || info.m_hListenSocket != listen) return;
                    if (connection != HSteamNetConnection.Invalid)
                    {
                        SteamNetworkingSockets.CloseConnection(change.m_hConn, 0, "Game full", false);
                        return;
                    }
                    if (SteamNetworkingSockets.AcceptConnection(change.m_hConn) != EResult.k_EResultOK)
                    {
                        SteamNetworkingSockets.CloseConnection(change.m_hConn, 0, "Couldn't accept", false);
                        return;
                    }
                    connection = change.m_hConn;
                    OpponentName = SteamFriends.GetFriendPersonaName(info.m_identityRemote.GetSteamID());
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    if (change.m_hConn != connection) return;
                    IsConnected = true;
                    if (hosting && Lobby != 0) SteamMatchmaking.SetLobbyJoinable(new CSteamID(Lobby), false);   // off the game list
                    Debug.Log($"[Eldoria] Steam connection to {OpponentName} open.");
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    if (change.m_hConn != connection) return;
                    bool byPeer = info.m_eState == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer;
                    if (IsConnected)
                    {
                        Lost = true;
                        Error ??= byPeer ? "The other player left." : $"The connection to the other player was lost ({info.m_szEndDebug}).";
                    }
                    else Error ??= $"Couldn't connect through Steam ({info.m_szEndDebug}).";
                    IsConnected = false;
                    SteamNetworkingSockets.CloseConnection(connection, 0, null, false);
                    connection = HSteamNetConnection.Invalid;
                    break;
            }
        }

        public bool Send(string message)
        {
            if (!IsConnected || connection == HSteamNetConnection.Invalid) return false;
            var bytes = Encoding.UTF8.GetBytes(message);
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                var result = SteamNetworkingSockets.SendMessageToConnection(connection, handle.AddrOfPinnedObject(), (uint)bytes.Length,
                    Constants.k_nSteamNetworkingSend_Reliable, out _);
                if (result == EResult.k_EResultOK) return true;
                Error ??= $"Couldn't send to the other player ({result}).";
                return false;
            }
            finally { handle.Free(); }
        }

        public List<string> Poll()
        {
            var list = new List<string>();
            if (!closed && !IsConnected) PublishLocation();
            if (connection == HSteamNetConnection.Invalid) return list;
            int n;
            do
            {
                n = SteamNetworkingSockets.ReceiveMessagesOnConnection(connection, received, MaxPerPoll);
                for (int i = 0; i < n; i++)
                {
                    var message = SteamNetworkingMessage_t.FromIntPtr(received[i]);
                    var bytes = new byte[message.m_cbSize];
                    Marshal.Copy(message.m_pData, bytes, 0, message.m_cbSize);
                    SteamNetworkingMessage_t.Release(received[i]);
                    inbox.Add(Encoding.UTF8.GetString(bytes));
                }
            } while (n == MaxPerPoll);
            list.AddRange(inbox);
            inbox.Clear();
            return list;
        }

        public void Close()
        {
            if (closed) return;
            closed = true;
            IsConnected = false;
            if (!SteamService.IsReady) return;
            // Linger: what was just sent (the goodbye) still reaches the other player.
            if (connection != HSteamNetConnection.Invalid) SteamNetworkingSockets.CloseConnection(connection, 0, "Left", true);
            if (listen != HSteamListenSocket.Invalid) SteamNetworkingSockets.CloseListenSocket(listen);
            if (Lobby != 0) SteamMatchmaking.LeaveLobby(new CSteamID(Lobby));
            if (hosting) SteamFriends.ClearRichPresence();
            connection = HSteamNetConnection.Invalid;
            listen = HSteamListenSocket.Invalid;
            statusCallback?.Dispose();
            lobbyCreated?.Dispose();
            lobbyEntered?.Dispose();
        }
    }

    /// <summary>The games being hosted on Steam that the player can join (lobbies tagged as this game).</summary>
    public sealed class SteamLobbyBrowser
    {
        public struct Game
        {
            public ulong Lobby;
            public string Host;
            /// <summary>Hosted by the same version of the game (only those can be joined).</summary>
            public bool SameVersion;
            /// <summary>Estimated round trip to the host in milliseconds (-1: not known yet).</summary>
            public int PingMs;
            /// <summary>The host's country (two letters; empty if unknown).</summary>
            public string Country;
            /// <summary>How long the host has been waiting, in seconds (-1: unknown).</summary>
            public int WaitingSeconds;
        }

        /// <summary>
        /// The games worth joining first: the same version, then the lowest ping (unknown pings last), then the one waiting
        /// longest.
        /// </summary>
        public static List<Game> Ranked(IEnumerable<Game> games) => games
            .OrderBy(g => g.SameVersion ? 0 : 1)
            .ThenBy(g => g.PingMs < 0 ? int.MaxValue : g.PingMs)
            .ThenByDescending(g => g.WaitingSeconds)
            .ToList();

        /// <summary>The best game to join for Quick Connect (false if none can be joined).</summary>
        public bool TryBest(ICollection<ulong> skip, out Game best)
        {
            foreach (var g in Ranked(Games))
                if (g.SameVersion && (skip == null || !skip.Contains(g.Lobby))) { best = g; return true; }
            best = default;
            return false;
        }

        private CallResult<LobbyMatchList_t> listed;
        private Callback<LobbyDataUpdate_t> dataUpdated;
        /// <summary>How many times each listed game's missing details have been asked for since the last refresh.</summary>
        private readonly Dictionary<ulong, int> detailRequests = new Dictionary<ulong, int>();
        private const int MaxDetailRequests = 3;
        /// <summary>How soon the list is fetched again while a game's ping is missing (a few times, then the usual pace).</summary>
        public const float QuickRefreshSeconds = 3f;
        private const int MaxQuickRefreshes = 4;
        private int quickRefreshes;
        public bool Searching { get; private set; }

        /// <summary>
        /// Time to fetch the list again: every <paramref name="normalSeconds"/>, or sooner (every QuickRefreshSeconds, a few
        /// times) while a listed game has no ping yet. A game opened moments ago is often listed before Steam has its
        /// host's network location; asking again a few seconds later gets it.
        /// </summary>
        public bool RefreshDue(float normalSeconds)
        {
            if (Searching) return false;
            bool quick = quickRefreshes < MaxQuickRefreshes && Games.Any(g => g.PingMs < 0);
            return Time.realtimeSinceStartup > LastRefresh + (quick ? QuickRefreshSeconds : normalSeconds);
        }
        public string Error { get; private set; }
        public List<Game> Games { get; } = new List<Game>();
        /// <summary>When the list last came back (Time.realtimeSinceStartup; for refreshing it every so often).</summary>
        public float LastRefresh { get; private set; } = float.NegativeInfinity;

        /// <summary>Asks Steam for the games being hosted (the list updates when Steam answers).</summary>
        public void Refresh()
        {
            Error = null;
            if (!SteamService.EnsureStarted()) { Error = SteamService.InitError; return; }
            listed ??= CallResult<LobbyMatchList_t>.Create(OnListed);
            dataUpdated ??= Callback<LobbyDataUpdate_t>.Create(OnLobbyData);
            SteamMatchmaking.AddRequestLobbyListStringFilter(SteamService.LobbyGameKey, SteamService.LobbyGameValue, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            SteamMatchmaking.AddRequestLobbyListFilterSlotsAvailable(1);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(30);
            listed.Set(SteamMatchmaking.RequestLobbyList());
            Searching = true;
        }

        private void OnListed(LobbyMatchList_t result, bool ioFailure)
        {
            Searching = false;
            Games.Clear();
            if (ioFailure) { Error = "Couldn't reach Steam's game list."; return; }
            detailRequests.Clear();
            var found = new List<Game>();
            for (int i = 0; i < result.m_nLobbiesMatching; i++)
            {
                var lobby = SteamMatchmaking.GetLobbyByIndex(i);
                var game = Read(lobby);
                found.Add(game);
                // A game opened moments ago is often listed before Steam has its host's network location (so no ping
                // yet): ask for its details now rather than waiting for the next refresh.
                if (game.PingMs < 0) RequestDetails(lobby);
            }
            Games.AddRange(Ranked(found));
            LastRefresh = Time.realtimeSinceStartup;
            quickRefreshes = found.Any(g => g.PingMs < 0) ? quickRefreshes + 1 : 0;
        }

        /// <summary>A listed game's details, as Steam has them now.</summary>
        private static Game Read(CSteamID lobby)
        {
            string version = MultiplayerSession.ProtocolVersion.ToString();
            uint now = SteamUtils.GetServerRealTime();
            string host = SteamMatchmaking.GetLobbyData(lobby, SteamService.LobbyHostKey);
            int ping = -1;
            string loc = SteamMatchmaking.GetLobbyData(lobby, SteamService.LobbyLocationKey);
            if (!string.IsNullOrEmpty(loc) && SteamNetworkingUtils.ParsePingLocationString(loc, out var there))
                ping = SteamNetworkingUtils.EstimatePingTimeFromLocalHost(ref there);
            int waiting = uint.TryParse(SteamMatchmaking.GetLobbyData(lobby, SteamService.LobbySinceKey), out var since) && since <= now
                ? (int)(now - since) : -1;
            return new Game
            {
                Lobby = lobby.m_SteamID,
                Host = string.IsNullOrEmpty(host) ? "Someone" : host,
                SameVersion = SteamMatchmaking.GetLobbyData(lobby, SteamService.LobbyVersionKey) == version,
                PingMs = ping < 0 ? -1 : ping,
                Country = SteamMatchmaking.GetLobbyData(lobby, SteamService.LobbyCountryKey) ?? "",
                WaitingSeconds = waiting,
            };
        }

        private void RequestDetails(CSteamID lobby)
        {
            detailRequests.TryGetValue(lobby.m_SteamID, out int asked);
            if (asked >= MaxDetailRequests) return;
            detailRequests[lobby.m_SteamID] = asked + 1;
            SteamMatchmaking.RequestLobbyData(lobby);
        }

        /// <summary>Steam sent a listed game's details: update it (its ping, most often) and the order.</summary>
        private void OnLobbyData(LobbyDataUpdate_t update)
        {
            if (update.m_ulSteamIDLobby != update.m_ulSteamIDMember) return;   // a player's details, not the game's
            int i = Games.FindIndex(g => g.Lobby == update.m_ulSteamIDLobby);
            if (i < 0) return;
            if (update.m_bSuccess == 0) { Games.RemoveAt(i); return; }        // the game has closed
            var lobby = new CSteamID(update.m_ulSteamIDLobby);
            Games[i] = Read(lobby);
            if (Games[i].PingMs < 0) RequestDetails(lobby);                    // still not there: ask again (a few times)
            var ranked = Ranked(Games);
            Games.Clear();
            Games.AddRange(ranked);
        }

        public void Dispose()
        {
            listed?.Dispose();
            dataUpdated?.Dispose();
        }
    }
}
