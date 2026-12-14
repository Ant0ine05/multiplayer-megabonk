using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using MultiplayerMegabonk.Contracts;

namespace MultiplayerMegabonk.Net
{
    /// <summary>S1 - Transport reseau. Seul ce dossier est modifiable par cet objectif.</summary>
    public static class NetModule
    {
        static readonly NetCore Core = new NetCore(m => Plugin.Log.LogInfo("[NET] " + m));
        static SteamLink _steam;
        static ulong _pendingInvite;
        static long _nextLobbyRefresh;

        /// <summary>Le transport unique, UDP ou Steam. S'abonner une fois suffit.</summary>
        public static INetTransport Transport => Core;

        internal static ConfigEntry<string> Address;
        internal static ConfigEntry<int> Port;

        /// <summary>Appele une fois par Plugin.cs. Les classes [HarmonyPatch] sont deja appliquees par PatchAll.</summary>
        public static void Init(Harmony harmony)
        {
            var config = new ConfigFile(System.IO.Path.Combine(Paths.ConfigPath, "MultiplayerMegabonk.Net.cfg"), true);
            Address = config.Bind("UDP", "Address", "127.0.0.1", "Adresse de l'hote pour F7");
            Port = config.Bind("UDP", "Port", 27777, "Port UDP de l'hote");

            try
            {
                SteamCallbacks.Install();
                SteamCallbacks.Created += OnLobbyCreated;
                SteamCallbacks.Entered += OnLobbyEntered;
                SteamCallbacks.LobbyInviteAccepted += lobby => _pendingInvite = lobby; // traite au prochain Tick
            }
            catch (Exception e) { Plugin.Log.LogError($"[NET] Steam indisponible (UDP reste utilisable) : {e.Message}"); }

            // Steam lance le jeu avec "+connect_lobby <id>" quand on accepte une invitation, jeu ferme.
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out var id)) _pendingInvite = id;

            ClassInjector.RegisterTypeInIl2Cpp<NetBehaviour>();
            IL2CPPChainloader.AddUnityComponent(typeof(NetBehaviour));
            Plugin.Log.LogInfo("[NET] module charge (F6 heberger UDP, F7 rejoindre, F8 ping, F9 quitter, F10 lobby Steam, F11 inviter)");
        }

        public static void HostUdp() => Try("heberger en UDP", () =>
        {
            Leave();
            Core.StartHost(new UdpLink(Port.Value));
        });

        public static void JoinUdp(string address, int port) => Try("rejoindre en UDP", () =>
        {
            Leave();
            var host = UdpLink.Key(address, port);
            Core.StartClient(new UdpLink(0), host);
        });

        public static void HostSteam() => Try("creer le lobby Steam", () =>
        {
            RequireSteam();
            Leave();
            var matchmaking = SteamNative.SteamAPI_SteamMatchmaking_v009();
            SteamCallbacks.PendingCall = SteamNative.SteamAPI_ISteamMatchmaking_CreateLobby(matchmaking, 1 /* amis */, Core.MaxPlayers);
            Plugin.Log.LogInfo("[NET] creation du lobby Steam...");
        });

        public static void JoinSteam(ulong lobby) => Try("rejoindre le lobby Steam", () =>
        {
            RequireSteam();
            Leave();
            var matchmaking = SteamNative.SteamAPI_SteamMatchmaking_v009();
            SteamCallbacks.PendingCall = SteamNative.SteamAPI_ISteamMatchmaking_JoinLobby(matchmaking, lobby);
            Plugin.Log.LogInfo("[NET] entree dans le lobby Steam...");
        });

        public static void InviteFriends()
        {
            if (_steam == null) { Plugin.Log.LogInfo("[NET] aucun lobby Steam (F10 d'abord)"); return; }
            SteamNative.SteamAPI_ISteamFriends_ActivateGameOverlayInviteDialog(SteamNative.SteamAPI_SteamFriends_v017(), _steam.Lobby);
        }

        public static void Leave()
        {
            SteamCallbacks.PendingCall = 0;
            Core.Stop();
            _steam?.Close();
            _steam = null;
        }

        internal static void Tick()
        {
            // au lancement via invitation, on attend que le jeu ait initialise Steam
            if (_pendingInvite != 0 && SteamCallbacks.Installed && SteamNative.SteamAPI_SteamMatchmaking_v009() != IntPtr.Zero)
            {
                var lobby = _pendingInvite;
                _pendingInvite = 0;
                JoinSteam(lobby);
            }
            if (_steam != null && Environment.TickCount64 >= _nextLobbyRefresh)
            {
                _nextLobbyRefresh = Environment.TickCount64 + 250;
                _steam.RefreshMembers(Core.PeerGone);
            }
            Core.Poll();
            // session fermee par le reseau (hote parti, delai) : quitter aussi le lobby
            if (_steam != null && !Core.IsRunning) { _steam.Close(); _steam = null; }
        }

        static void OnLobbyCreated(ulong lobby) => Try("demarrer l'hote Steam", () =>
        {
            if (lobby == 0) { Plugin.Log.LogError("[NET] creation du lobby Steam refusee"); return; }
            _steam = new SteamLink(lobby);
            Core.StartHost(_steam);
            Plugin.Log.LogInfo($"[NET] lobby Steam {lobby} pret (F11 pour inviter)");
        });

        static void OnLobbyEntered(ulong lobby) => Try("se connecter a l'hote Steam", () =>
        {
            if (lobby == 0) { Plugin.Log.LogError("[NET] impossible d'entrer dans le lobby Steam"); return; }
            _steam = new SteamLink(lobby);
            Core.StartClient(_steam, _steam.Owner);
        });

        static void RequireSteam()
        {
            if (!SteamCallbacks.Installed || SteamNative.SteamAPI_SteamMatchmaking_v009() == IntPtr.Zero)
                throw new InvalidOperationException("Steam n'est pas initialise");
        }

        static void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Plugin.Log.LogError($"[NET] impossible de {what} : {e.Message}"); }
        }
    }
}
