using System;
using System.Collections.Generic;

namespace MultiplayerMegabonk.Contracts
{
    /// <summary>Un joueur tel qu'affiche dans le salon (existe des la connexion, avant la run).</summary>
    public struct LobbyPlayer
    {
        public int PlayerId;
        public string Name;
        /// <summary>ECharacter, -1 = inconnu (tant que le joueur n'a pas choisi ou que le menu ne l'expose pas).</summary>
        public int Character;
        /// <summary>Pret a lancer (etape "pret" de S4).</summary>
        public bool Ready;
    }

    /// <summary>Etat de la partie coop (fourni par S4).</summary>
    public interface ICoopSession
    {
        bool Active { get; }
        bool IsHost { get; }
        int LocalPlayerId { get; }
        IReadOnlyList<int> PlayerIds { get; }
        int RunSeed { get; }
        INetTransport Net { get; }

        event Action OnRunStart;
        event Action OnRunEnd;

        // ---- Ajouts pour l'interface (S8). Implementations par defaut : S4 les remplace. ----

        /// <summary>Joueurs du salon (nom, personnage, pret). Vide tant que S4 ne l'implemente pas.</summary>
        IReadOnlyList<LobbyPlayer> Players => Array.Empty<LobbyPlayer>();
        /// <summary>Le joueur local est marque pret (client : personnage valide ; hote : map et tier valides).</summary>
        bool LocalReady => false;
        /// <summary>Annule le "pret" du joueur local (ex. pour changer de personnage).</summary>
        void CancelReady() { }
        /// <summary>Vrai quand l'hote a lance et attend que les autres soient prets.</summary>
        bool WaitingForReady => false;
        /// <summary>Secondes restantes avant le depart force, -1 si pas d'attente.</summary>
        float ReadyTimeLeft => -1f;
    }
}
