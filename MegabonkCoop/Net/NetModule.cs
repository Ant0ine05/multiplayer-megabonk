using HarmonyLib;

namespace MultiplayerMegabonk.Net
{
    /// <summary>S1 - Transport reseau. Seul ce dossier est modifiable par cet objectif.</summary>
    public static class NetModule
    {
        /// <summary>Appele une fois par Plugin.cs. Les classes [HarmonyPatch] sont deja appliquees par PatchAll.</summary>
        public static void Init(Harmony harmony)
        {
            Plugin.Log.LogInfo("[NET] module charge");
        }
    }
}
