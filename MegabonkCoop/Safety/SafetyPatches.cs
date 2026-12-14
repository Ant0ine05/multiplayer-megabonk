using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Assets.Scripts.Saves___Serialization.Progression.Stats;
using Assets.Scripts.Saves___Serialization.Progression.Unlocks;
using Assets.Scripts.Steam;
using Steamworks;

namespace MultiplayerMegabonk.Safety
{
    /// <summary>
    /// Patchs appliques un par un (pas par PatchAll) : une methode disparue apres une mise a jour
    /// du jeu est signalee sans empecher les autres protections.
    /// </summary>
    internal static class SafetyPatches
    {
        public static void Apply(Harmony harmony)
        {
            // Sauvegardes de progression (la config et les controles restent enregistres)
            Block(harmony, typeof(SaveManager), "SaveProgression", "SaveStats");
            Patch(harmony, typeof(SaveManager), "SaveTemp", nameof(PrefixSaveTemp));

            // Succes et stats Steam
            Block(harmony, typeof(SteamAchievementsManager), "TryUnlockAchievement", "QueueUpload", "TryUploadAchievements", "CheckAchievements");
            Block(harmony, typeof(SteamStatsManager), "OnStatUpdated", "SetCachedStats", "QueueUpload", "TryUploadStats");
            Block(harmony, typeof(MyAchievements), "SyncToSteamAchievements");
            Patch(harmony, typeof(MyAchievements), "TryUnlock", nameof(PrefixBool));
            Block(harmony, typeof(MyStats), "SynToSteamStats");

            // Classements
            Block(harmony, typeof(Leaderboards), "UploadScore");
            Block(harmony, typeof(SteamLeaderboardsManagerNew), "QueueLeaderboardUpload", "UploadLeaderboardScore", "CheckUploadQueue");

            // Dernier filet : l'API Steamworks elle-meme
            Patch(harmony, typeof(SteamUserStats), "SetAchievement", nameof(PrefixBool));
            Patch(harmony, typeof(SteamUserStats), "SetStat", nameof(PrefixBool));
            Patch(harmony, typeof(SteamUserStats), "StoreStats", nameof(PrefixBool));
            Block(harmony, typeof(SteamUserStats), "UploadLeaderboardScore");
        }

        static void Block(Harmony harmony, Type type, params string[] methods)
        {
            foreach (var m in methods) Patch(harmony, type, m, nameof(Prefix));
        }

        static void Patch(Harmony harmony, Type type, string name, string prefix)
        {
            var targets = AccessTools.GetDeclaredMethods(type).Where(m => m.Name == name).ToList();
            if (targets.Count == 0)
            {
                SaveGuard.MissingPatches++;
                Plugin.Log.LogError($"[SAFETY] methode introuvable : {type.Name}.{name}");
                return;
            }
            var hm = new HarmonyMethod(typeof(SafetyPatches).GetMethod(prefix, BindingFlags.Static | BindingFlags.NonPublic));
            foreach (var target in targets)
            {
                try { harmony.Patch(target, prefix: hm); }
                catch (Exception e)
                {
                    SaveGuard.MissingPatches++;
                    Plugin.Log.LogError($"[SAFETY] patch impossible sur {type.Name}.{name} : {e.Message}");
                }
            }
        }

        static bool Prefix(MethodBase __originalMethod) => !SaveGuard.Block(__originalMethod);

        static bool PrefixBool(MethodBase __originalMethod, ref bool __result)
        {
            if (!SaveGuard.Block(__originalMethod)) return true;
            __result = false;
            return false;
        }

        // Filet sous SaveProgression/SaveStats : seuls les fichiers de progression et de stats sont refuses.
        static bool PrefixSaveTemp(MethodBase __originalMethod, string filePath)
        {
            if (filePath == null) return true;
            var file = System.IO.Path.GetFileName(filePath);
            if (!file.StartsWith("progression", StringComparison.OrdinalIgnoreCase) &&
                !file.StartsWith("stats", StringComparison.OrdinalIgnoreCase)) return true;
            return !SaveGuard.Block(__originalMethod);
        }
    }
}
