using System;
using System.Runtime.InteropServices;

namespace MultiplayerMegabonk.Net
{
    /// <summary>
    /// Steamworks.NET (le jeu) depile les callbacks via SteamAPI_ManualDispatch_GetNextCallback et ignore
    /// ceux qu'il n'a pas enregistres. On observe cette file sans la modifier pour lire les notres.
    /// </summary>
    internal static class SteamCallbacks
    {
        const int GameLobbyJoinRequested = 333, ApiCallCompleted = 703;
        const int LobbyEnter = 504, LobbyCreated = 513;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        delegate bool GetNextCallback(int pipe, IntPtr msg);

        // Dobby est la bibliotheque de detours native livree avec BepInEx (core\dobby.dll, deja chargee).
        [DllImport("dobby", CallingConvention = CallingConvention.Cdecl)] static extern int DobbyPrepare(IntPtr target, IntPtr replacement, out IntPtr original);
        [DllImport("dobby", CallingConvention = CallingConvention.Cdecl)] static extern int DobbyCommit(IntPtr target);

        static bool _installed;
        static GetNextCallback _original, _hook; // gardes en champ : appeles depuis le natif

        /// <summary>Appel asynchrone attendu (0 = aucun).</summary>
        internal static ulong PendingCall;
        internal static event Action<ulong> LobbyInviteAccepted;
        internal static event Action<ulong> Created; // 0 = echec
        internal static event Action<ulong> Entered; // 0 = echec

        internal static bool Installed => _installed;

        internal static void Install()
        {
            if (_installed) return;
            var lib = NativeLibrary.Load("steam_api64", typeof(SteamCallbacks).Assembly, null);
            var target = NativeLibrary.GetExport(lib, "SteamAPI_ManualDispatch_GetNextCallback");
            _hook = Hook;
            if (DobbyPrepare(target, Marshal.GetFunctionPointerForDelegate(_hook), out var original) != 0)
                throw new InvalidOperationException("DobbyPrepare a echoue");
            _original = Marshal.GetDelegateForFunctionPointer<GetNextCallback>(original); // avant Commit
            if (DobbyCommit(target) != 0) throw new InvalidOperationException("DobbyCommit a echoue");
            _installed = true;
        }

        static bool Hook(int pipe, IntPtr msg)
        {
            bool got = _original(pipe, msg);
            if (!got) return false;
            try { Inspect(pipe, msg); }
            catch (Exception e) { Plugin.Log.LogError($"[NET] callback Steam : {e}"); } // ne jamais lever vers le natif
            return true;
        }

        // CallbackMsg_t : hSteamUser@0, iCallback@4, pubParam@8, cubParam@16
        static void Inspect(int pipe, IntPtr msg)
        {
            int id = Marshal.ReadInt32(msg, 4);
            var param = Marshal.ReadIntPtr(msg, 8);
            if (id == GameLobbyJoinRequested)
                LobbyInviteAccepted?.Invoke((ulong)Marshal.ReadInt64(param, 0));
            else if (id == ApiCallCompleted && PendingCall != 0 && (ulong)Marshal.ReadInt64(param, 0) == PendingCall)
            {
                int result = Marshal.ReadInt32(param, 8); // id du callback resultat
                int size = Marshal.ReadInt32(param, 12);
                if (result != LobbyCreated && result != LobbyEnter) return;
                var buf = Marshal.AllocHGlobal(size);
                try
                {
                    bool ok = SteamNative.SteamAPI_ManualDispatch_GetAPICallResult(pipe, PendingCall, buf, size, result, out bool failed) && !failed;
                    PendingCall = 0;
                    if (result == LobbyCreated) // EResult@0 (1 = OK), lobby@8
                        Created?.Invoke(ok && Marshal.ReadInt32(buf, 0) == 1 ? (ulong)Marshal.ReadInt64(buf, 8) : 0);
                    else                        // lobby@0, EChatRoomEnterResponse@16 (1 = succes)
                        Entered?.Invoke(ok && Marshal.ReadInt32(buf, 16) == 1 ? (ulong)Marshal.ReadInt64(buf, 0) : 0);
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }
    }
}
