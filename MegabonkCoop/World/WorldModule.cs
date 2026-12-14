using HarmonyLib;

namespace MultiplayerMegabonk.World
{
    /// <summary>S5 - Monde : coffres, shrines, pickups, XP. Seul ce dossier est modifiable par cet objectif.</summary>
    public static class WorldModule
    {
        /// <summary>Appele une fois par Plugin.cs. Les classes [HarmonyPatch] sont deja appliquees par PatchAll.</summary>
        public static void Init(Harmony harmony)
        {
            Plugin.Log.LogInfo("[WORLD] module charge");
        }
    }
}
