using System;
using Steamworks;
using UnityEngine;

namespace Eldoria.Network
{
    /// <summary>
    /// Starts Steam (Steamworks.NET) and keeps its callbacks running. Until the game has its own App ID it runs as Valve's
    /// test app 480 ("Spacewar"): steam_appid.txt next to the game (and in the project folder, for the editor) says so, and
    /// Steam shows the player as "playing Spacewar". Steam must be running and signed in; one Steam account per computer,
    /// so testing needs two computers (or two players).
    /// Started when the game opens (not in batch mode: tests and the smoke test stay off Steam) and again on demand by
    /// the multiplayer menu. Also picks up Steam invites: accepting one in the Steam overlay or friends list while the game
    /// runs, or starting the game from one (+connect_lobby on the command line), leaves the lobby in
    /// <see cref="TakePendingInvite"/> for the main menu to join.
    /// Testing a bad connection: -netlag &lt;ms&gt; and -netloss &lt;percent&gt; on the command line make Steam's
    /// networking add that much delay and packet loss to everything sent.
    /// </summary>
    public static class SteamService
    {
        /// <summary>Valve's public test app ("Spacewar"), shared by every developer: our lobbies are tagged to find our own.</summary>
        public const uint TestAppId = 480;
        public const string LobbyGameKey = "game";
        public const string LobbyGameValue = "BellumAethereum";
        public const string LobbyVersionKey = "version";
        public const string LobbyHostKey = "host";
        /// <summary>Where the host is on Steam's network (so the server browser can estimate each player's ping to it).</summary>
        public const string LobbyLocationKey = "loc";
        /// <summary>The host's country (two letters, from Steam).</summary>
        public const string LobbyCountryKey = "country";
        /// <summary>When the game was opened (Steam's clock, seconds since 1970).</summary>
        public const string LobbySinceKey = "since";

        /// <summary>Steam is running and this game is connected to it.</summary>
        public static bool IsReady { get; private set; }
        /// <summary>Why Steam couldn't start (null if it did, or hasn't been tried).</summary>
        public static string InitError { get; private set; }
        /// <summary>Lets <see cref="EnsureStarted"/> start Steam in batch mode (the -steamCheck self-test).</summary>
        public static bool AllowInBatchMode;
        private const float RetrySeconds = 3f;
        private static float lastAttempt = float.NegativeInfinity;

        private static ulong pendingInvite;
        private static Callback<GameLobbyJoinRequested_t> inviteCallback;
        private static Callback<GameRichPresenceJoinRequested_t> joinFriendCallback;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Application.isBatchMode || Application.isEditor) return;   // the editor starts it from the multiplayer menu
            EnsureStarted();
        }

        /// <summary>Starts Steam if it isn't yet. False (with <see cref="InitError"/>) if it can't.</summary>
        public static bool EnsureStarted()
        {
            if (IsReady) return true;
            if (Application.isBatchMode && !AllowInBatchMode) { InitError = "Steam is off in batch mode."; return false; }
            // A failed start is tried again (Steam may have been started since), but not more than every few seconds:
            // the menu asks every frame.
            if (InitError != null && Time.realtimeSinceStartup < lastAttempt + RetrySeconds) return false;
            lastAttempt = Time.realtimeSinceStartup;
            try
            {
                if (!Packsize.Test()) { InitError = "Steamworks.NET is the wrong build for this platform."; return false; }
                if (!DllCheck.Test()) { InitError = "steam_api64.dll is the wrong version."; return false; }
                var result = SteamAPI.InitEx(out var message);
                if (result != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
                {
                    InitError = result == ESteamAPIInitResult.k_ESteamAPIInitResult_NoSteamClient
                        ? "Steam isn't running. Start Steam, sign in, and try again."
                        : $"Steam couldn't start: {message}";
                    return false;
                }
            }
            catch (DllNotFoundException)
            {
                InitError = "steam_api64.dll is missing from the game folder.";
                return false;
            }
            catch (Exception e)
            {
                InitError = $"Steam couldn't start: {e.Message}";
                return false;
            }

            IsReady = true;
            InitError = null;
            var runner = new GameObject("Steam");
            UnityEngine.Object.DontDestroyOnLoad(runner);
            runner.hideFlags = HideFlags.HideInHierarchy;
            runner.AddComponent<SteamRunner>();
            inviteCallback = Callback<GameLobbyJoinRequested_t>.Create(OnInvite);
            joinFriendCallback = Callback<GameRichPresenceJoinRequested_t>.Create(OnJoinFriend);
            SteamNetworkingUtils.InitRelayNetworkAccess();   // warms up Steam's relays so connecting is quicker
            ApplyFakeNetworkConditions();
            ReadLaunchInvite();
            Debug.Log($"[Eldoria] Steam started: signed in as {SteamFriends.GetPersonaName()}, app {SteamUtils.GetAppID()}.");
            return true;
        }

        /// <summary>The Steam name of this player (empty if Steam isn't running).</summary>
        public static string PlayerName => IsReady ? SteamFriends.GetPersonaName() : "";

        /// <summary>A lobby the player accepted an invite to (once; false if none).</summary>
        public static bool TakePendingInvite(out ulong lobby)
        {
            lobby = pendingInvite;
            pendingInvite = 0;
            return lobby != 0;
        }

        private static void OnInvite(GameLobbyJoinRequested_t invite)
        {
            pendingInvite = invite.m_steamIDLobby.m_SteamID;
            Debug.Log($"[Eldoria] Steam invite accepted: lobby {pendingInvite}.");
        }

        /// <summary>"Join Game" on a friend who is hosting: Steam hands over their "+connect_lobby &lt;id&gt;".</summary>
        private static void OnJoinFriend(GameRichPresenceJoinRequested_t join)
        {
            if (TryReadLobby(join.m_rgchConnect.Split(' '), out var id)) pendingInvite = id;
        }

        private static bool TryReadLobby(string[] args, out ulong lobby)
        {
            lobby = 0;
            int i = Array.IndexOf(args, "+connect_lobby");
            return i >= 0 && i + 1 < args.Length && ulong.TryParse(args[i + 1], out lobby) && lobby != 0;
        }

        /// <summary>Started by accepting an invite while the game wasn't running: Steam passes "+connect_lobby &lt;id&gt;".</summary>
        private static void ReadLaunchInvite()
        {
            if (TryReadLobby(Environment.GetCommandLineArgs(), out var id)) pendingInvite = id;
        }

        private static void ApplyFakeNetworkConditions()
        {
            var args = Environment.GetCommandLineArgs();
            int lag = Array.IndexOf(args, "-netlag");
            if (lag >= 0 && lag + 1 < args.Length && int.TryParse(args[lag + 1], out var ms))
            {
                SetGlobal(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_FakePacketLag_Send, ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32, BitConverter.GetBytes(ms));
                Debug.Log($"[Eldoria] Steam networking: adding {ms} ms lag.");
            }
            int loss = Array.IndexOf(args, "-netloss");
            if (loss >= 0 && loss + 1 < args.Length &&
                float.TryParse(args[loss + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pct))
            {
                SetGlobal(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_FakePacketLoss_Send, ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Float, BitConverter.GetBytes(pct));
                Debug.Log($"[Eldoria] Steam networking: dropping {pct}% of packets.");
            }
        }

        private static void SetGlobal(ESteamNetworkingConfigValue setting, ESteamNetworkingConfigDataType type, byte[] value)
        {
            var pinned = System.Runtime.InteropServices.GCHandle.Alloc(value, System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                SteamNetworkingUtils.SetConfigValue(setting, ESteamNetworkingConfigScope.k_ESteamNetworkingConfig_Global, IntPtr.Zero, type,
                    pinned.AddrOfPinnedObject());
            }
            finally { pinned.Free(); }
        }

        private sealed class SteamRunner : MonoBehaviour
        {
            private void Update()
            {
                if (IsReady) SteamAPI.RunCallbacks();
            }

            private void OnApplicationQuit()
            {
                if (!IsReady) return;
                IsReady = false;
                inviteCallback?.Dispose();
                joinFriendCallback?.Dispose();
                SteamAPI.Shutdown();
            }
        }
    }
}
