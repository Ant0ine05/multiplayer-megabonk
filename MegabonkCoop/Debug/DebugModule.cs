using HarmonyLib;

namespace MultiplayerMegabonk.Debug
{
    /// <summary>S7 - Outils de debug. Seul ce dossier est modifiable par cet objectif.</summary>
    public static class DebugModule
    {
        /// <summary>Appele une fois par Plugin.cs. Les classes [HarmonyPatch] sont deja appliquees par PatchAll.</summary>
        public static void Init(Harmony harmony)
        {
            Plugin.Log.LogInfo("[DEBUG] module charge");
        }
    }
}
