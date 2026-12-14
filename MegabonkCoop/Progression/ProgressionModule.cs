using HarmonyLib;

namespace MultiplayerMegabonk.Progression
{
    /// <summary>S6 - Armes, items, level-up, mort. Seul ce dossier est modifiable par cet objectif.</summary>
    public static class ProgressionModule
    {
        /// <summary>Appele une fois par Plugin.cs. Les classes [HarmonyPatch] sont deja appliquees par PatchAll.</summary>
        public static void Init(Harmony harmony)
        {
            Plugin.Log.LogInfo("[PROG] module charge");
        }
    }
}
