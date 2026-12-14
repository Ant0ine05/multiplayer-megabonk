using System;
using System.Globalization;
using System.Net.Sockets;
using MultiplayerMegabonk.Contracts;

namespace MultiplayerMegabonk.Net
{
    /// <summary>
    /// INetControl : pilote NetCore et le lobby Steam.
    /// Etats : un hote reste en Hosting tant qu'il est seul, et passe en Connected au premier client.
    /// </summary>
    internal sealed class NetControl : INetControl
    {
        internal readonly NetCore Core = new NetCore(m => Plugin.Log.LogInfo("[NET] " + m));

        SteamLink _steam;
        NetState _pending = NetState.Idle; // attente d'une reponse de Steam (Hosting ou Joining)
        ulong _invite;
        long _nextLobbyRefresh;
        string _error;

        public INetTransport Transport => State == NetState.Idle ? null : Core;
        public NetState State { get; private set; } = NetState.Idle;
        public event Action<NetState> OnStateChanged;

        public string LastError => _error ?? Core.Error;
        public ulong LobbyId => _steam?.Lobby ?? 0;
        public int PingMs(int playerId) => Core.PingMs(playerId);

        /// <summary>Vrai si le jeu a initialise Steam. Charge les DLL au besoin, sans poser de hook.</summary>
        public bool SteamAvailable
        {
            get
            {
                try { return SteamReady(); }
                catch (Exception) { return false; }
            }
        }

        static bool SteamReady()
        {
            NetModule.LoadNative();
            return SteamNative.SteamAPI_SteamMatchmaking_v009() != IntPtr.Zero;
        }

        // Seul endroit qui pose le hook natif : au premier Host/Join/ArmSteam, jamais en solo ni en UDP.
        static bool EnsureSteam()
        {
            if (!SteamReady()) { Plugin.Log.LogError("[NET] Steam indisponible"); return false; }
            SteamCallbacks.Install();
            return true;
        }

        /// <summary>Pose le hook Steam sans heberger : une invitation acceptee jeu ouvert est alors prise en compte.</summary>
        public bool ArmSteam()
        {
            try
            {
                if (EnsureSteam()) return true;
                _error = "Steam indisponible.";
            }
            catch (Exception e) { Fail("Steam indisponible.", e.Message); }
            return false;
        }

        internal NetControl()
        {
            // Abonnes en premier : l'etat change avant que les autres traitent l'arrivee ou les messages d'un joueur.
            Core.OnPlayerJoined += _ => Refresh();
            Core.OnPlayerLeft += _ => Refresh();
            SteamCallbacks.Created += OnLobbyCreated;
            SteamCallbacks.Entered += OnLobbyEntered;
            SteamCallbacks.LobbyInviteAccepted += lobby => _invite = lobby; // traite au prochain Tick
        }

        public bool Host(NetMode mode)
        {
            ClearError();
            if (!CanStart()) return false;
            try
            {
                if (mode == NetMode.Udp) Core.StartHost(new UdpLink(NetModule.Port.Value));
                else
                {
                    if (!EnsureSteam()) { _error = "Steam indisponible."; return false; }
                    var matchmaking = SteamNative.SteamAPI_SteamMatchmaking_v009();
                    SteamCallbacks.PendingCall = SteamNative.SteamAPI_ISteamMatchmaking_CreateLobby(matchmaking, 1 /* amis */, Core.MaxPlayers);
                    _pending = NetState.Hosting;
                    Plugin.Log.LogInfo("[NET] creation du lobby Steam...");
                }
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                Fail($"Port UDP {NetModule.Port.Value} déjà utilisé (une autre partie est hébergée ?).", e.Message);
                return false;
            }
            catch (Exception e)
            {
                Fail(mode == NetMode.Udp ? "Impossible d'héberger en UDP." : "Impossible d'héberger via Steam.", e.Message);
                return false;
            }
            Refresh();
            return true;
        }

        public bool Join(NetMode mode, string target)
        {
            ClearError();
            if (!CanStart()) return false;
            try
            {
                if (mode == NetMode.Udp)
                {
                    var (address, port) = ParseAddress(target);
                    var host = UdpLink.Key(address, port);
                    Core.StartClient(new UdpLink(0), host);
                }
                else
                {
                    if (!ulong.TryParse(target, NumberStyles.None, CultureInfo.InvariantCulture, out var lobby) || lobby == 0)
                    {
                        Fail("Numéro de lobby Steam invalide.", $"'{target}'");
                        return false;
                    }
                    if (!EnsureSteam()) { _error = "Steam indisponible."; return false; }
                    var matchmaking = SteamNative.SteamAPI_SteamMatchmaking_v009();
                    SteamCallbacks.PendingCall = SteamNative.SteamAPI_ISteamMatchmaking_JoinLobby(matchmaking, lobby);
                    _pending = NetState.Joining;
                    Plugin.Log.LogInfo("[NET] entree dans le lobby Steam...");
                }
            }
            catch (Exception e)
            {
                Fail(mode == NetMode.Udp ? "Adresse invalide ou introuvable : attendu ip:port (ex. 192.168.1.10:27777)." : "Impossible de rejoindre via Steam.",
                    $"'{target}' : {e.Message}");
                return false;
            }
            Refresh();
            return true;
        }

        public void Leave()
        {
            _pending = NetState.Idle;
            SteamCallbacks.PendingCall = 0;
            Core.Stop();
            CloseLobby();
            Refresh();
        }

        /// <summary>Ouvre l'invitation d'amis de l'overlay Steam (F11 ou le salon).</summary>
        public bool InviteFriends()
        {
            if (_steam == null) { Plugin.Log.LogInfo("[NET] aucun lobby Steam (F10 d'abord)"); return false; }
            try
            {
                SteamNative.SteamAPI_ISteamFriends_ActivateGameOverlayInviteDialog(SteamNative.SteamAPI_SteamFriends_v017(), _steam.Lobby);
                return true;
            }
            catch (Exception e) { Fail("Impossible d'ouvrir l'invitation Steam.", e.Message); return false; }
        }

        /// <summary>Lobby recu au lancement du jeu (+connect_lobby).</summary>
        internal void QueueInvite(ulong lobby) => _invite = lobby;

        internal void Tick()
        {
            // au lancement via invitation, on attend que le jeu ait initialise Steam
            if (_invite != 0 && SteamAvailable)
            {
                var lobby = _invite;
                _invite = 0;
                Join(NetMode.Steam, lobby.ToString(CultureInfo.InvariantCulture));
            }
            if (_steam != null && Environment.TickCount64 >= _nextLobbyRefresh)
            {
                _nextLobbyRefresh = Environment.TickCount64 + 250;
                _steam.RefreshMembers(Core.PeerGone);
            }
            Core.Poll();
            // session fermee par le reseau (hote parti, delai) : quitter aussi le lobby
            if (_steam != null && !Core.IsRunning) CloseLobby();
            Refresh();
        }

        // Pas de remplacement a chaud : la session (S4) doit d'abord voir passer Idle.
        bool CanStart()
        {
            if (State == NetState.Idle) return true;
            _error = "Déjà en session : quitte d'abord.";
            Plugin.Log.LogInfo($"[NET] deja en session ({State}) : quitter d'abord (F9)");
            return false;
        }

        // Message lisible pour le joueur ; le detail technique ne va que dans le log.
        void Fail(string message, string detail = null)
        {
            _error = message;
            Plugin.Log.LogError(detail == null ? $"[NET] {message}" : $"[NET] {message} ({detail})");
        }

        void ClearError()
        {
            _error = null;
            Core.ClearError();
        }

        static (string, int) ParseAddress(string target)
        {
            int colon = target?.LastIndexOf(':') ?? -1;
            if (colon < 0) return (string.IsNullOrWhiteSpace(target) ? NetModule.Address.Value : target.Trim(), NetModule.Port.Value);
            return (target.Substring(0, colon).Trim(), int.Parse(target.Substring(colon + 1), CultureInfo.InvariantCulture));
        }

        void OnLobbyCreated(ulong lobby)
        {
            _pending = NetState.Idle;
            if (lobby == 0) Fail("Steam a refusé la création du lobby.");
            else try
            {
                _steam = new SteamLink(lobby);
                Core.StartHost(_steam);
                Plugin.Log.LogInfo($"[NET] lobby Steam {lobby} pret (F11 pour inviter)");
            }
            catch (Exception e) { Fail("Impossible d'héberger via Steam.", e.Message); }
            Refresh();
        }

        void OnLobbyEntered(ulong lobby)
        {
            _pending = NetState.Idle;
            if (lobby == 0) Fail("Impossible d'entrer dans le lobby Steam (numéro faux, lobby fermé ou plein).");
            else try
            {
                _steam = new SteamLink(lobby);
                Core.StartClient(_steam, _steam.Owner);
            }
            catch (Exception e) { Fail("Impossible de se connecter à l'hôte Steam.", e.Message); }
            Refresh();
        }

        void CloseLobby()
        {
            _steam?.Close();
            _steam = null;
        }

        void Refresh()
        {
            var state = _pending != NetState.Idle ? _pending
                : !Core.IsRunning ? NetState.Idle
                : Core.IsHost ? (Core.PlayerIds.Count > 1 ? NetState.Connected : NetState.Hosting)
                : Core.IsConnected ? NetState.Connected : NetState.Joining;
            if (state == State) return;
            State = state;
            Plugin.Log.LogInfo($"[NET] etat : {state}");
            try { OnStateChanged?.Invoke(state); }
            catch (Exception e) { Plugin.Log.LogError($"[NET] erreur dans un abonne OnStateChanged : {e}"); }
        }
    }
}
