using System;
using System.Collections.Generic;
using System.Reflection;
using Actors.Enemies;
using Assets.Scripts.Actors;
using Assets.Scripts.Actors.Enemies;
using Assets.Scripts.Game.Spawning.New;
using Assets.Scripts.Game.Spawning.New.Summoners;
using Assets.Scripts.Inventory__Items__Pickups;
using Assets.Scripts.Managers;
using HarmonyLib;
using MultiplayerMegabonk.Contracts;
using UnityEngine;
using Enemy = Assets.Scripts.Actors.Enemies.Enemy;

namespace MultiplayerMegabonk.Enemies
{
    internal enum EnemyRole { None, Client, Host }

    /// <summary>
    /// Patchs poses selon le role et retires ensuite : en solo, S3 n'en a aucun.
    ///
    /// NE JAMAIS patcher une methode au corps vide : IL2CPP fusionne les codes identiques, le detour
    /// attrape alors toutes les methodes fusionnees. EnemyMovementRb.MyUpdate partage son code avec
    /// 1453 methodes : les appels sans 'this' finissaient en NullReferenceException dans le trampoline.
    /// </summary>
    internal static class EnemyPatches
    {
        private static readonly List<(MethodBase target, MethodInfo hook)> Installed = new List<(MethodBase, MethodInfo)>();
        private static readonly Dictionary<string, float> NextError = new Dictionary<string, float>();
        private static Harmony _harmony;
        private static EnemyRole _role;
        private static int _failed;

        public static void Init(Harmony harmony) => _harmony = harmony;

        /// <summary>A appeler a chaque image : ne fait rien tant que le role ne change pas.</summary>
        public static void SetRole(EnemyRole role)
        {
            if (role == _role || _harmony == null) return;
            Remove();
            _role = role;
            _failed = 0;
            if (role == EnemyRole.Client) InstallClient();
            else if (role == EnemyRole.Host) InstallHost();
            Plugin.Log.LogInfo($"[ENEMY] role {role} : {Installed.Count} patchs, {_failed} en echec");
        }

        private static void InstallClient()
        {
            // aucun spawn local
            Patch(typeof(EnemyManager), nameof(EnemyManager.SpawnEnemy), prefix: nameof(BlockSpawn),
                args: new[] { typeof(EnemyData), typeof(int), typeof(bool), typeof(EEnemyFlag), typeof(bool) });
            Patch(typeof(EnemyManager), nameof(EnemyManager.SpawnEnemy), prefix: nameof(BlockSpawn),
                args: new[] { typeof(EnemyData), typeof(Vector3), typeof(int), typeof(bool), typeof(EEnemyFlag), typeof(bool), typeof(float) });
            Patch(typeof(EnemyManager), nameof(EnemyManager.SpawnBoss), prefix: nameof(BlockSpawn));
            Patch(typeof(SummonerController), nameof(SummonerController.Tick), prefix: nameof(BlockOnClient));
            Patch(typeof(SummonerController), nameof(SummonerController.SpawnStageBoss), prefix: nameof(BlockOnClient));
            Patch(typeof(InteractableBossSpawner), nameof(InteractableBossSpawner.Interact), prefix: nameof(BlockInteract));

            // aucune IA locale (EnemyMovementRb.MyUpdate est vide : rien a bloquer)
            foreach (var method in new[] { nameof(Enemy.MyFixedUpdate), nameof(Enemy.FindTarget), nameof(Enemy.VerifyPosition),
                         nameof(Enemy.TeleportToPlayer), nameof(Enemy.StartSpecialAttack), nameof(Enemy.TryTeleport), nameof(Enemy.TryDespawn) })
                Patch(typeof(Enemy), method, prefix: nameof(BlockOnClient));
            Patch(typeof(EnemyMovementRb), nameof(EnemyMovementRb.MyFixedUpdate), prefix: nameof(BlockOnClient));

            // les degats vont a l'hote, et les ennemis locaux ne blessent personne
            Patch(typeof(Enemy), nameof(Enemy.Damage), prefix: nameof(ForwardDamage));
            Patch(typeof(Enemy), nameof(Enemy.Kill), prefix: nameof(BlockKill));
            Patch(typeof(PlayerHealth), nameof(PlayerHealth.DamagePlayer), prefix: nameof(BlockOnClient));
        }

        // Hote : viser le joueur le plus proche, ne pas teleporter les ennemis d'un fantome, retenir les morts.
        private static void InstallHost()
        {
            Patch(typeof(EnemyMovementRb), nameof(EnemyMovementRb.GetTargetPosition), postfix: nameof(Retarget));
            Patch(typeof(Enemy), nameof(Enemy.TryTeleport), prefix: nameof(KeepNearPlayers));
            Patch(typeof(Enemy), nameof(Enemy.TryDespawn), prefix: nameof(KeepNearPlayers));
            Patch(typeof(Enemy), nameof(Enemy.EnemyDied), postfix: nameof(Died), args: Type.EmptyTypes);
            Patch(typeof(Enemy), nameof(Enemy.EnemyDied), postfix: nameof(Died), args: new[] { typeof(DamageContainer) });

            // repartir les spawns entre les joueurs, et en faire plus
            Patch(typeof(EnemyManager), nameof(EnemyManager.SpawnEnemy), prefix: nameof(SpreadSpawn), postfix: nameof(CountSpawn),
                args: new[] { typeof(EnemyData), typeof(int), typeof(bool), typeof(EEnemyFlag), typeof(bool) });
            Patch(typeof(BaseSummoner), nameof(BaseSummoner.GetMultiplier), postfix: nameof(ScaleCredits));
            Patch(typeof(StageSummoner), nameof(StageSummoner.GetNumTargetEnemies), postfix: nameof(ScaleTarget));
        }

        private static void Patch(Type type, string method, string prefix = null, string postfix = null, Type[] args = null)
        {
            try
            {
                var target = AccessTools.Method(type, method, args) ?? throw new MissingMethodException(type.Name, method);
                var before = prefix != null ? AccessTools.Method(typeof(EnemyPatches), prefix) : null;
                var after = postfix != null ? AccessTools.Method(typeof(EnemyPatches), postfix) : null;
                _harmony.Patch(target, before != null ? new HarmonyMethod(before) : null, after != null ? new HarmonyMethod(after) : null);
                if (before != null) Installed.Add((target, before));
                if (after != null) Installed.Add((target, after));
            }
            catch (Exception e)
            {
                _failed++;
                Plugin.Log.LogError($"[ENEMY] patch impossible {type.Name}.{method} : {e.Message}");
            }
        }

        private static void Remove()
        {
            foreach (var (target, hook) in Installed)
            {
                try { _harmony.Unpatch(target, hook); }
                catch (Exception e) { Plugin.Log.LogError($"[ENEMY] retrait impossible {target.Name} : {e.Message}"); }
            }
            Installed.Clear();
        }

        // ---- hooks : en cas d'erreur, le jeu s'execute normalement ----

        private static EnemySync S => EnemiesModule.Sync;

        private static bool Blocked => Coop.IsClient && !S.Client.Applying;

        private static void Fail(string hook, Exception e)
        {
            NextError.TryGetValue(hook, out var next);
            if (Time.unscaledTime < next) return;
            NextError[hook] = Time.unscaledTime + 5f;
            Plugin.Log.LogError($"[ENEMY] {hook} : {e}");
        }

        private static bool BlockSpawn()
        {
            try { return !Blocked; }
            catch (Exception e) { Fail(nameof(BlockSpawn), e); return true; }
        }

        private static bool BlockOnClient()
        {
            try { return !Coop.IsClient; }
            catch (Exception e) { Fail(nameof(BlockOnClient), e); return true; }
        }

        private static bool BlockKill()
        {
            try { return !Blocked; }
            catch (Exception e) { Fail(nameof(BlockKill), e); return true; }
        }

        private static bool BlockInteract(ref bool __result)
        {
            try
            {
                if (!Coop.IsClient) return true;
                Plugin.Log.LogInfo("[ENEMY] seul l'hote invoque le boss");
                __result = false;
                return false;
            }
            catch (Exception e) { Fail(nameof(BlockInteract), e); return true; }
        }

        private static bool ForwardDamage(Enemy __instance, DamageContainer __0)
        {
            try
            {
                if (!Blocked) return true;
                if (__0 != null) S.Client.ReportDamage(__instance, __0.damage);
                return false;
            }
            catch (Exception e) { Fail(nameof(ForwardDamage), e); return true; }
        }

        // le jeu ne regarde que la distance a l'hote
        private static bool KeepNearPlayers(Enemy __instance)
        {
            try { return !Coop.IsHost || S.Host.Remotes.Count == 0 || !S.Host.HasRemoteNear(__instance.transform.position); }
            catch (Exception e) { Fail(nameof(KeepNearPlayers), e); return true; }
        }

        private static void Retarget(EnemyMovementRb __instance, ref Vector3 __result)
        {
            try
            {
                if (!Coop.IsHost || S.Host.Remotes.Count == 0) return;
                if (S.Host.TryGetRemoteTarget(__instance.transform.position, out var target)) __result = target;
            }
            catch (Exception e) { Fail(nameof(Retarget), e); }
        }

        // Meme suite que le jeu dans SpawnEnemy(5) : position, puis la surcharge complete (canBeElite, taille 1).
        private static bool SpreadSpawn(EnemyManager __instance, EnemyData __0, int __1, bool __2, EEnemyFlag __3, ref Enemy __result)
        {
            bool spawned = false;
            try
            {
                if (!Coop.IsHost || S.Host.Remotes.Count == 0 || !S.Host.PlaceSpawn(out var position)) return true;
                spawned = true;
                __result = __instance.SpawnEnemy(__0, position, __1, __2, __3, true, 1f);
                return false;
            }
            catch (Exception e) { Fail(nameof(SpreadSpawn), e); return !spawned; }
        }

        private static void CountSpawn(Enemy __result)
        {
            try { S.Host.Spawns.Done(__result != null); }
            catch (Exception e) { Fail(nameof(CountSpawn), e); }
        }

        private static void ScaleCredits(ref float __result)
        {
            try { if (Coop.IsHost) __result *= S.Host.SpawnFactor; }
            catch (Exception e) { Fail(nameof(ScaleCredits), e); }
        }

        private static void ScaleTarget(ref int __result)
        {
            try { if (Coop.IsHost) __result = (int)MathF.Ceiling(__result * S.Host.SpawnFactor); }
            catch (Exception e) { Fail(nameof(ScaleTarget), e); }
        }

        private static void Died(Enemy __instance)
        {
            try { if (Coop.IsHost) S.Host.Killed.Add(__instance.id); }
            catch (Exception e) { Fail(nameof(Died), e); }
        }
    }
}
