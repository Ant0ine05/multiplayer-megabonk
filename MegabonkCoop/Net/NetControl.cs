using System;
using System.Globalization;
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

        public INetTransport Transport => State == NetState.Idle ? null : Core;
        public NetState State { get; private set; } = NetState.Idle;
        public event Action<NetState> OnStateChanged;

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

        // Seul endroit qui pose le hook natif : au premier Host/Join Steam, jamais en solo ni en UDP.
        static bool EnsureSteam()
        {
            if (!SteamReady()) { Plugin.Log.LogError("[NET] Steam indisponible"); return false; }
            SteamCallbacks.Install();
            return true;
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
            if (!CanStart()) return false;
            try
            {
                if (mode == NetMode.Udp) Core.StartHost(new UdpLink(NetModule.Port.Value));
                else
                {
                    if (!EnsureSteam()) return false;
                    var matchmaking = SteamNative.SteamAPI_SteamMatchmaking_v009();
                    SteamCallbacks.PendingCall = SteamNative.SteamAPI_ISteamMatchmaking_CreateLobby(matchmaking, 1 /* amis */, Core.MaxPlayers);
                    _pending = NetState.Hosting;
                    Plugin.Log.LogInfo("[NET] creation du lobby Steam...");
                }
            }
            catch (Exception e) { Plugin.Log.LogError($"[NET] impossible d'heberger ({mode}) : {e.Message}"); return false; }
            Refresh();
            return true;
        }

        public bool Join(NetMode mode, string target)
        {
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
                        Plugin.Log.LogError($"[NET] identifiant de lobby Steam invalide : '{target}'");
                        return false;
                    }
                    if (!EnsureSteam()) return false;
                    var matchmaking = SteamNative.SteamAPI_SteamMatchmaking_v009();
                    SteamCallbacks.PendingCall = SteamNative.SteamAPI_ISteamMatchmaking_JoinLobby(matchmaking, lobby);
                    _pending = NetState.Joining;
                    Plugin.Log.LogInfo("[NET] entree dans le lobby Steam...");
                }
            }
            catch (Exception e) { Plugin.Log.LogError($"[NET] impossible de rejoindre '{target}' ({mode}) : {e.Message}"); return false; }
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

        /// <summary>Hors contrat : ouvre l'invitation d'amis de l'overlay Steam (F11).</summary>
        internal void InviteFriends()
        {
            if (_steam == null) { Plugin.Log.LogInfo("[NET] aucun lobby Steam (F10 d'abord)"); return; }
            SteamNative.SteamAPI_ISteamFriends_ActivateGameOverlayInviteDialog(SteamNative.SteamAPI_SteamFriends_v017(), _steam.Lobby);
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
            Plugin.Log.LogInfo($"[NET] deja en session ({State}) : quitter d'abord (F9)");
            return false;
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
            if (lobby == 0) Plugin.Log.LogError("[NET] creation du lobby Steam refusee");
            else try
            {
                _steam = new SteamLink(lobby);
                Core.StartHost(_steam);
                Plugin.Log.LogInfo($"[NET] lobby Steam {lobby} pret (F11 pour inviter)");
            }
            catch (Exception e) { Plugin.Log.LogError($"[NET] impossible de demarrer l'hote Steam : {e.Message}"); }
            Refresh();
        }

        void OnLobbyEntered(ulong lobby)
        {
            _pending = NetState.Idle;
            if (lobby == 0) Plugin.Log.LogError("[NET] impossible d'entrer dans le lobby Steam");
            else try
            {
                _steam = new SteamLink(lobby);
                Core.StartClient(_steam, _steam.Owner);
            }
            catch (Exception e) { Plugin.Log.LogError($"[NET] impossible de se connecter a l'hote Steam : {e.Message}"); }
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
