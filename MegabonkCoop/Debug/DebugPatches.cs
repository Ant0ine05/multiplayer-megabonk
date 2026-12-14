using HarmonyLib;
using UnityEngine;
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Actors.Enemies;
using Assets.Scripts.Managers;

namespace MultiplayerMegabonk.Debug
{
    // Seed de la map : base de la synchro entre joueurs
    [HarmonyPatch(typeof(MapGenerationController), nameof(MapGenerationController.GenerateMap), new[] { typeof(int) })]
    internal static class Patch_GenerateMap_Seed
    {
        static void Postfix(MapGenerationController __instance, int seed)
            => Plugin.Log.LogInfo($"[MAP] GenerateMap(seed={seed})");
    }

    // Debut de run
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.Start))]
    internal static class Patch_GameManager_Start
    {
        static void Postfix() => Plugin.Log.LogInfo("[RUN] GameManager.Start");
    }

    // Spawn d'ennemis (surcharge avec position) : compteur
    [HarmonyPatch(typeof(EnemyManager), nameof(EnemyManager.SpawnEnemy),
        new[] { typeof(EnemyData), typeof(Vector3), typeof(int), typeof(bool), typeof(EEnemyFlag), typeof(bool), typeof(float) })]
    internal static class Patch_SpawnEnemy
    {
        static int count;
        static void Postfix(EnemyManager __instance, Vector3 pos)
        {
            count++;
            if (count % 50 == 1)
                Plugin.Log.LogInfo($"[ENEMY] spawn #{count} pos={pos} vivants={__instance.numEnemies}");
        }
    }

    // Position du joueur, loguee toutes les ~3 s
    [HarmonyPatch(typeof(MyPlayer), nameof(MyPlayer.Update))]
    internal static class Patch_Player_Update
    {
        static float next;
        static void Postfix(MyPlayer __instance)
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 3f;
            var p = __instance.transform.position;
            Plugin.Log.LogInfo($"[PLAYER] pos={p} char={__instance.character} dead={__instance.IsDead()}");
        }
    }
}
