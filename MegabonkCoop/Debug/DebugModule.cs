using System;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using MultiplayerMegabonk.Contracts;
using UnityEngine;

namespace MultiplayerMegabonk.Debug
{
    /// <summary>S7 - Outils de debug. Seul ce dossier est modifiable par cet objectif.</summary>
    public static class DebugModule
    {
        /// <summary>Appele une fois par Plugin.cs. Les classes [HarmonyPatch] sont deja appliquees par PatchAll.</summary>
        public static void Init(Harmony harmony)
        {
            ClassInjector.RegisterTypeInIl2Cpp<DebugBehaviour>();
            var go = new GameObject("MultiplayerMegabonk.Debug") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<DebugBehaviour>();
            Plugin.Log.LogInfo("[DEBUG] module charge (F7 = mode debug)");
        }
    }

    /// <summary>Les outils de debug (logs, overlay, console) n'agissent qu'en coop ou en mode debug (F7).</summary>
    public static class DebugState
    {
        /// <summary>Active par F7, ou au lancement avec la variable d'environnement MEGABONK_COOP_DEBUG=1.</summary>
        public static bool Manual = Environment.GetEnvironmentVariable("MEGABONK_COOP_DEBUG") == "1";

        public static bool Enabled => Manual || Coop.Active;

        /// <summary>Seed imposee par /seed (null = seed du jeu).</summary>
        public static int? SeedOverride;
    }
}
