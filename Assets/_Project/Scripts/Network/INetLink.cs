using System.Collections.Generic;

namespace Eldoria.Network
{
    /// <summary>
    /// A connection to the other player's game: messages are text (JSON), delivered reliably and in order. Two kinds:
    /// <see cref="NetConnection"/> (direct TCP by IP address: tests, LAN, the smoke test) and <see cref="SteamLink"/>
    /// (Steam peer-to-peer through Steam's relays: lobbies and friend invites, no IP addresses or port forwarding).
    /// </summary>
    public interface INetLink
    {
        /// <summary>Connected to the other player.</summary>
        bool IsConnected { get; }
        /// <summary>Waiting for the other player to join (hosting).</summary>
        bool IsListening { get; }
        /// <summary>Why the connection failed or ended (null while all is well).</summary>
        string Error { get; }
        /// <summary>The connection was open and has ended (the other player left, or the network dropped).</summary>
        bool Lost { get; }
        /// <summary>Sends one message. False if not connected.</summary>
        bool Send(string message);
        /// <summary>Messages received since the last call, oldest first (call on the main thread).</summary>
        List<string> Poll();
        void Close();
    }
}
