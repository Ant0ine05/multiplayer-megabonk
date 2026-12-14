using System;
using System.IO;
using System.Runtime.InteropServices;

namespace MultiplayerMegabonk.Net
{
    /// <summary>
    /// Les DLL natives ne sont pas dans le chemin de recherche du runtime : on les charge par chemin
    /// complet et on redirige les [DllImport] de notre assembly vers ces modules.
    /// </summary>
    internal static class NativeLibs
    {
        static IntPtr _steam, _dobby;
        static bool _registered;

        internal static IntPtr Steam => _steam;

        internal static void Register(string steamApiPath, string dobbyPath)
        {
            if (!_registered)
            {
                NativeLibrary.SetDllImportResolver(typeof(NativeLibs).Assembly, Resolve);
                _registered = true;
            }
            if (_steam == IntPtr.Zero) _steam = Load(steamApiPath);
            if (_dobby == IntPtr.Zero) _dobby = Load(dobbyPath);
        }

        // Zero = resolution normale (user32, etc.)
        static IntPtr Resolve(string name, System.Reflection.Assembly assembly, DllImportSearchPath? search) =>
            name == "steam_api64" ? _steam : name == "dobby" ? _dobby : IntPtr.Zero;

        static IntPtr Load(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException($"DLL native introuvable : {path}");
            return NativeLibrary.Load(path);
        }
    }
}
