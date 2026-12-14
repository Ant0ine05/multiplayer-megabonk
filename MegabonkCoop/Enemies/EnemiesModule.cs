using HarmonyLib;

namespace MultiplayerMegabonk.Enemies
{
    /// <summary>S3 - Ennemis (hote autoritaire). Seul ce dossier est modifiable par cet objectif.</summary>
    public static class EnemiesModule
    {
        /// <summary>Appele une fois par Plugin.cs. Les classes [HarmonyPatch] sont deja appliquees par PatchAll.</summary>
        public static void Init(Harmony harmony)
        {
            Plugin.Log.LogInfo("[ENEMY] module charge");
        }
    }
}
