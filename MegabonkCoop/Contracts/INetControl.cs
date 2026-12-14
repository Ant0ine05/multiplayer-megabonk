using System;

namespace MultiplayerMegabonk.Contracts
{
    public enum NetMode { Udp, Steam }
    public enum NetState { Idle, Hosting, Joining, Connected }

    /// <summary>Pilotage du reseau (fourni par S1, utilise par S4 et les touches de debug).</summary>
    public interface INetControl
    {
        /// <summary>Transport actif, null si State == Idle.</summary>
        INetTransport Transport { get; }
        NetState State { get; }
        bool SteamAvailable { get; }

        /// <summary>Heberge une partie. Retourne false si impossible (ex. Steam indisponible).</summary>
        bool Host(NetMode mode);
        /// <summary>Rejoint une partie. target : "ip:port" en UDP, identifiant de lobby en Steam.</summary>
        bool Join(NetMode mode, string target);
        void Leave();

        event Action<NetState> OnStateChanged;
    }
}
