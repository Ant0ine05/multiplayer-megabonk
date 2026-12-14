using System;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace MultiplayerMegabonk.Safety
{
    /// <summary>S7 - Securite (scores, saves, succes). Seul ce dossier est modifiable par cet objectif.</summary>
    public static class SafetyModule
    {
        /// <summary>Appele une fois par Plugin.cs. Les patchs de ce dossier sont appliques ici, un par un.</summary>
        public static void Init(Harmony harmony)
        {
            SafetyPatches.Apply(harmony);

            // Tests a deux instances : les deux partagent les memes fichiers de save.
            if (Environment.GetEnvironmentVariable("MEGABONK_COOP_NOSAVE") == "1")
                SaveGuard.Latch("MEGABONK_COOP_NOSAVE=1");

            ClassInjector.RegisterTypeInIl2Cpp<SafetyTicker>();
            var go = new GameObject("MultiplayerMegabonk.Safety") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<SafetyTicker>();

            Plugin.Log.LogInfo($"[SAFETY] module charge, patchs manquants : {SaveGuard.MissingPatches}");
        }
    }

    /// <summary>Verrouille des que la coop devient active, meme si aucune sauvegarde n'est tentee pendant la partie.</summary>
    public class SafetyTicker : MonoBehaviour
    {
        public SafetyTicker(IntPtr ptr) : base(ptr) { }

        void Update() { _ = SaveGuard.Blocking; }
    }
}
