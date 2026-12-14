using HarmonyLib;
using UnityEngine;
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Actors.Enemies;
using Assets.Scripts.Managers;

namespace MultiplayerMegabonk.Debug
{
    // Seed de la map : elle est recue par MapGenerator (et non MapGenerationController)
    [HarmonyPatch(typeof(MapGenerator), nameof(MapGenerator.GenerateMap), new[] { typeof(int) })]
    internal static class Patch_GenerateMap_Seed
    {
        static void Prefix(ref int seed)
        {
            if (DebugState.Enabled && DebugState.SeedOverride.HasValue) seed = DebugState.SeedOverride.Value;
        }

        static void Postfix(int seed)
        {
            if (DebugState.Enabled) Plugin.Log.LogInfo($"[MAP] MapGenerator.GenerateMap(seed={seed})");
        }
    }

    [HarmonyPatch(typeof(MapGenerator), nameof(MapGenerator.GenerateMap), new[] { typeof(MapData), typeof(StageData), typeof(int) })]
    internal static class Patch_GenerateMap_Stage
    {
        static void Prefix(ref int seed)
        {
            if (DebugState.Enabled && DebugState.SeedOverride.HasValue) seed = DebugState.SeedOverride.Value;
        }

        static void Postfix(int seed)
        {
            if (DebugState.Enabled) Plugin.Log.LogInfo($"[MAP] MapGenerator.GenerateMap(stage, seed={seed})");
        }
    }

    // Debut de run
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.Start))]
    internal static class Patch_GameManager_Start
    {
        static void Postfix()
        {
            if (DebugState.Enabled) Plugin.Log.LogInfo("[RUN] GameManager.Start");
        }
    }

    // Spawn d'ennemis (surcharge avec position) : compteur
    [HarmonyPatch(typeof(EnemyManager), nameof(EnemyManager.SpawnEnemy),
        new[] { typeof(EnemyData), typeof(Vector3), typeof(int), typeof(bool), typeof(EEnemyFlag), typeof(bool), typeof(float) })]
    internal static class Patch_SpawnEnemy
    {
        static int count;
        static void Postfix(EnemyManager __instance, Vector3 pos)
        {
            if (!DebugState.Enabled) return;
            count++;
            if (count % 50 == 1)
                Plugin.Log.LogInfo($"[ENEMY] spawn #{count} pos={pos.ToString()} vivants={__instance.numEnemies}");
        }
    }

    // Position du joueur, loguee toutes les ~3 s
    [HarmonyPatch(typeof(MyPlayer), nameof(MyPlayer.Update))]
    internal static class Patch_Player_Update
    {
        static float next;
        static void Postfix(MyPlayer __instance)
        {
            if (!DebugState.Enabled || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 3f;
            var p = __instance.transform.position;
            Plugin.Log.LogInfo($"[PLAYER] pos={p.ToString()} char={__instance.character} dead={__instance.IsDead()}");
        }
    }

    // Pendant la saisie d'une commande, le jeu ne doit pas reagir au clavier
    [HarmonyPatch(typeof(MyInputManager))]
    internal static class Patch_Input_WhileTyping
    {
        [HarmonyPrefix, HarmonyPatch(nameof(MyInputManager.GetButton))]
        static bool Button(ref bool __result) => Swallow(ref __result);

        [HarmonyPrefix, HarmonyPatch(nameof(MyInputManager.GetButtonDown))]
        static bool ButtonDown(ref bool __result) => Swallow(ref __result);

        [HarmonyPrefix, HarmonyPatch(nameof(MyInputManager.GetAxis))]
        static bool Axis(ref float __result)
        {
            if (!DebugConsoleInput.Open) return true;
            __result = 0f;
            return false;
        }

        static bool Swallow(ref bool result)
        {
            if (!DebugConsoleInput.Open) return true;
            result = false;
            return false;
        }
    }
}
