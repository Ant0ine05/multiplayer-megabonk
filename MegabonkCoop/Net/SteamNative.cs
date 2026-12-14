using System;
using System.Runtime.InteropServices;

namespace MultiplayerMegabonk.Net
{
    /// <summary>
    /// API C "flat" de steam_api64.dll (deja chargee et initialisee par le jeu). On evite ainsi
    /// l'interop IL2CPP de Steamworks.NET (callbacks generiques non garantis, reference absente du csproj).
    /// </summary>
    internal static class SteamNative
    {
        const string Dll = "steam_api64";
        const CallingConvention C = CallingConvention.Cdecl;

        [DllImport(Dll, CallingConvention = C)] internal static extern IntPtr SteamAPI_SteamMatchmaking_v009();
        [DllImport(Dll, CallingConvention = C)] internal static extern IntPtr SteamAPI_SteamNetworkingMessages_SteamAPI_v002();
        [DllImport(Dll, CallingConvention = C)] internal static extern IntPtr SteamAPI_SteamFriends_v017();
        [DllImport(Dll, CallingConvention = C)] internal static extern IntPtr SteamAPI_SteamUser_v023();

        [DllImport(Dll, CallingConvention = C)] internal static extern ulong SteamAPI_ISteamUser_GetSteamID(IntPtr self);
        [DllImport(Dll, CallingConvention = C)] internal static extern ulong SteamAPI_ISteamMatchmaking_CreateLobby(IntPtr self, int lobbyType, int maxMembers);
        [DllImport(Dll, CallingConvention = C)] internal static extern ulong SteamAPI_ISteamMatchmaking_JoinLobby(IntPtr self, ulong lobby);
        [DllImport(Dll, CallingConvention = C)] internal static extern void SteamAPI_ISteamMatchmaking_LeaveLobby(IntPtr self, ulong lobby);
        [DllImport(Dll, CallingConvention = C)] internal static extern int SteamAPI_ISteamMatchmaking_GetNumLobbyMembers(IntPtr self, ulong lobby);
        [DllImport(Dll, CallingConvention = C)] internal static extern ulong SteamAPI_ISteamMatchmaking_GetLobbyMemberByIndex(IntPtr self, ulong lobby, int index);
        [DllImport(Dll, CallingConvention = C)] internal static extern ulong SteamAPI_ISteamMatchmaking_GetLobbyOwner(IntPtr self, ulong lobby);
        [DllImport(Dll, CallingConvention = C)] internal static extern void SteamAPI_ISteamFriends_ActivateGameOverlayInviteDialog(IntPtr self, ulong lobby);

        [DllImport(Dll, CallingConvention = C)] internal static extern void SteamAPI_SteamNetworkingIdentity_SetSteamID64(IntPtr identity, ulong steamId);
        [DllImport(Dll, CallingConvention = C)] internal static extern int SteamAPI_ISteamNetworkingMessages_SendMessageToUser(IntPtr self, IntPtr identity, byte[] data, uint size, int flags, int channel);
        [DllImport(Dll, CallingConvention = C)] internal static extern int SteamAPI_ISteamNetworkingMessages_ReceiveMessagesOnChannel(IntPtr self, int channel, [Out] IntPtr[] messages, int max);
        [DllImport(Dll, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)]
        internal static extern bool SteamAPI_ISteamNetworkingMessages_AcceptSessionWithUser(IntPtr self, IntPtr identity);
        [DllImport(Dll, CallingConvention = C)] internal static extern void SteamAPI_SteamNetworkingMessage_t_Release(IntPtr message);

        [DllImport(Dll, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)]
        internal static extern bool SteamAPI_ManualDispatch_GetAPICallResult(int pipe, ulong call, IntPtr buffer, int size, int expected, [MarshalAs(UnmanagedType.I1)] out bool failed);

        // Disposition des structures Steam sous Windows x64
        internal const int IdentitySize = 136; // SteamNetworkingIdentity
        // SteamNetworkingMessage_t : m_pData@0, m_cbSize@8, m_identityPeer@16 (SteamID a +8 dans l'identite)
        internal const int MsgData = 0, MsgSize = 8, MsgPeerSteamId = 16 + 8;
    }
}
