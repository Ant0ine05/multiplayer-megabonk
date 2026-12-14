using HarmonyLib;

namespace MultiplayerMegabonk.Safety
{
    /// <summary>S7 - Securite (scores, saves, succes). Seul ce dossier est modifiable par cet objectif.</summary>
    public static class SafetyModule
    {
        /// <summary>Appele une fois par Plugin.cs. Les classes [HarmonyPatch] sont deja appliquees par PatchAll.</summary>
        public static void Init(Harmony harmony)
        {
            Plugin.Log.LogInfo("[SAFETY] module charge");
        }
    }
}
