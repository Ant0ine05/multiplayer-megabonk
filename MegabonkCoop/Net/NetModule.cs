using System;
using System.IO;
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
        internal static NetControl Control;
        internal static ConfigEntry<string> Address;
        internal static ConfigEntry<int> Port;

        /// <summary>Appele une fois par Plugin.cs. Les classes [HarmonyPatch] sont deja appliquees par PatchAll.</summary>
        public static void Init(Harmony harmony)
        {
            var config = new ConfigFile(Path.Combine(Paths.ConfigPath, "MultiplayerMegabonk.Net.cfg"), true);
            Address = config.Bind("UDP", "Address", "127.0.0.1", "Adresse de l'hote pour F7");
            Port = config.Bind("UDP", "Port", 27777, "Port UDP de l'hote");

            Control = new NetControl();
            Coop.Net = Control;

            try
            {
                NativeLibs.Register(
                    Path.Combine(Paths.GameRootPath, "Megabonk_Data", "Plugins", "x86_64", "steam_api64.dll"),
                    Path.Combine(Paths.BepInExAssemblyDirectory, "dobby.dll"));
                SteamCallbacks.Install();
            }
            catch (Exception e) { Plugin.Log.LogError($"[NET] Steam indisponible (UDP reste utilisable) : {e.Message}"); }

            // Steam lance le jeu avec "+connect_lobby <id>" quand on accepte une invitation, jeu ferme.
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out var id)) Control.QueueInvite(id);

            ClassInjector.RegisterTypeInIl2Cpp<NetBehaviour>();
            IL2CPPChainloader.AddUnityComponent(typeof(NetBehaviour));
            Plugin.Log.LogInfo("[NET] module charge (F6 heberger UDP, F7 rejoindre, F8 ping, F9 quitter, F10 lobby Steam, F11 inviter)");
        }
    }
}
