using System;

namespace MultiplayerMegabonk.Contracts
{
    public enum NetMode { Udp, Steam }
    public enum NetState { Idle, Hosting, Joining, Connected }

    /// <summary>Pilotage du reseau (fourni par S1, utilise par S4, S8 et les touches de debug).</summary>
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

        // ---- Ajouts pour l'interface (S8). Implementations par defaut : les implementeurs existants compilent sans changement. ----

        /// <summary>Derniere erreur lisible (ex. "Hote injoignable"), null si aucune. Effacee au Host/Join suivant.</summary>
        string LastError => null;
        /// <summary>Identifiant du lobby Steam (a communiquer pour rejoindre), 0 hors lobby Steam.</summary>
        ulong LobbyId => 0;
        /// <summary>Ouvre l'invitation d'amis Steam. false s'il n'y a pas de lobby.</summary>
        bool InviteFriends() => false;
        /// <summary>Prepare Steam pour accepter une invitation sans avoir a heberger d'abord. false si Steam est indisponible.</summary>
        bool ArmSteam() => false;
        /// <summary>Ping en ms vers un joueur, -1 si inconnu. Un client ne mesure que l'hote.</summary>
        int PingMs(int playerId) => -1;
    }
}
