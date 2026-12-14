using HarmonyLib;

namespace MultiplayerMegabonk.Players
{
    /// <summary>S2 - Joueur distant (fantome). Seul ce dossier est modifiable par cet objectif.</summary>
    public static class PlayersModule
    {
        /// <summary>Appele une fois par Plugin.cs. Les classes [HarmonyPatch] sont deja appliquees par PatchAll.</summary>
        public static void Init(Harmony harmony)
        {
            Plugin.Log.LogInfo("[GHOST] module charge");
        }
    }
}
