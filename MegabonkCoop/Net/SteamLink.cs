using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using S = MultiplayerMegabonk.Net.SteamNative;

namespace MultiplayerMegabonk.Net
{
    /// <summary>Steam Networking Messages. Seuls les membres du lobby courant sont ecoutes.</summary>
    internal sealed class SteamLink : ILink
    {
        const int SteamChannel = 77;
        const int SendUnreliable = 0, SendReliable = 8, AutoRestartSession = 32;

        readonly IntPtr _matchmaking = S.SteamAPI_SteamMatchmaking_v009();
        readonly IntPtr _messages = S.SteamAPI_SteamNetworkingMessages_SteamAPI_v002();
        readonly IntPtr _identity = Marshal.AllocHGlobal(S.IdentitySize);
        readonly IntPtr[] _inbox = new IntPtr[64];
        readonly HashSet<ulong> _members = new HashSet<ulong>();
        readonly ulong _self = S.SteamAPI_ISteamUser_GetSteamID(S.SteamAPI_SteamUser_v023());
        byte[] _rx = new byte[4096];
        bool _closed;

        internal ulong Lobby { get; }
        internal ulong Owner => S.SteamAPI_ISteamMatchmaking_GetLobbyOwner(_matchmaking, Lobby);

        internal SteamLink(ulong lobby)
        {
            Lobby = lobby;
            RefreshMembers(null);
        }

        /// <summary>Relit la liste du lobby, accepte les sessions entrantes et signale les departs.</summary>
        internal void RefreshMembers(Action<ulong> onLeft)
        {
            if (_closed) return;
            var now = new HashSet<ulong>();
            int n = S.SteamAPI_ISteamMatchmaking_GetNumLobbyMembers(_matchmaking, Lobby);
            for (int i = 0; i < n; i++)
            {
                ulong id = S.SteamAPI_ISteamMatchmaking_GetLobbyMemberByIndex(_matchmaking, Lobby, i);
                if (id == _self) continue;
                now.Add(id);
                SetIdentity(id);
                S.SteamAPI_ISteamNetworkingMessages_AcceptSessionWithUser(_messages, _identity); // sans effet s'il n'y a rien a accepter
            }
            var left = new List<ulong>();
            foreach (var id in _members) if (!now.Contains(id)) left.Add(id);
            _members.Clear();
            _members.UnionWith(now);
            if (onLeft != null) foreach (var id in left) onLeft(id);
        }

        void SetIdentity(ulong id) => S.SteamAPI_SteamNetworkingIdentity_SetSteamID64(_identity, id);

        public void Send(ulong peer, byte[] packet, bool reliable)
        {
            if (_closed) return;
            SetIdentity(peer);
            int flags = (reliable ? SendReliable : SendUnreliable) | AutoRestartSession;
            int result = S.SteamAPI_ISteamNetworkingMessages_SendMessageToUser(_messages, _identity, packet, (uint)packet.Length, flags, SteamChannel);
            if (result != 1 && reliable) Plugin.Log.LogWarning($"[NET] envoi Steam fiable en echec (EResult {result})");
        }

        public void Poll(Action<ulong, byte[], int> onPacket)
        {
            int n;
            do
            {
                if (_closed) return;
                n = S.SteamAPI_ISteamNetworkingMessages_ReceiveMessagesOnChannel(_messages, SteamChannel, _inbox, _inbox.Length);
                for (int i = 0; i < n; i++)
                {
                    var msg = _inbox[i];
                    ulong peer = (ulong)Marshal.ReadInt64(msg, S.MsgPeerSteamId);
                    int size = Marshal.ReadInt32(msg, S.MsgSize);
                    if (size > _rx.Length) _rx = new byte[size];
                    Marshal.Copy(Marshal.ReadIntPtr(msg, S.MsgData), _rx, 0, size);
                    S.SteamAPI_SteamNetworkingMessage_t_Release(msg); // chaque message doit etre libere
                    // un membre tout juste arrive peut ecrire avant le prochain rafraichissement
                    if (!_closed && !_members.Contains(peer)) RefreshMembers(null);
                    if (!_closed && _members.Contains(peer)) onPacket(peer, _rx, size);
                }
            } while (n == _inbox.Length);
        }

        public void Drop(ulong peer) { }

        public void Close()
        {
            if (_closed) return;
            _closed = true;
            S.SteamAPI_ISteamMatchmaking_LeaveLobby(_matchmaking, Lobby);
            Marshal.FreeHGlobal(_identity);
        }
    }
}
