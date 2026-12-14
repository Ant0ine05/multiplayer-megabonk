using HarmonyLib;

namespace MultiplayerMegabonk.Session
{
    /// <summary>S4 - Session, lobby et flux de run. Seul ce dossier est modifiable par cet objectif.</summary>
    public static class SessionModule
    {
        /// <summary>Appele une fois par Plugin.cs. Les classes [HarmonyPatch] sont deja appliquees par PatchAll.</summary>
        public static void Init(Harmony harmony)
        {
            Plugin.Log.LogInfo("[SESSION] module charge");
        }
    }
}
