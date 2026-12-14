using System;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Game.Other;
using Assets.Scripts.Managers;
using HarmonyLib;
using MultiplayerMegabonk.Contracts;

namespace MultiplayerMegabonk.Session
{
    /// <summary>
    /// Patchs appliques un par un (pas via [HarmonyPatch]) : une cible disparue apres une mise a jour
    /// ne doit pas empecher tout le mod de charger. Tous sont des no-op hors session.
    /// </summary>
    internal static class SessionPatches
    {
        public static void Apply(Harmony h)
        {
            Patch(h, typeof(MapController), nameof(MapController.StartNewMap), prefix: nameof(StartNewMap));
            Patch(h, typeof(MapController), nameof(MapController.RestartRun), prefix: nameof(BeforeRestart), postfix: nameof(AfterRestart));
            Patch(h, typeof(MapController), nameof(MapController.LoadNextStage), prefix: nameof(NextStage), postfix: nameof(AfterStage));
            Patch(h, typeof(MapController), nameof(MapController.LoadFinalStage), prefix: nameof(FinalStage), postfix: nameof(AfterStage));
            Patch(h, typeof(InteractablePortal), nameof(InteractablePortal.Interact), prefix: nameof(HostOnlyInteract));
            Patch(h, typeof(InteractableBossSpawnerFinal), nameof(InteractableBossSpawnerFinal.Interact), prefix: nameof(HostOnlyInteract));

            foreach (var owner in new[] { typeof(MapGenerationController), typeof(MapGenerationFinalBoss) })
            {
                var coroutine = owner.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
                    .FirstOrDefault(t => t.Name.Contains("GenerateMap"));
                if (coroutine == null) Plugin.Log.LogError($"[SESSION] coroutine GenerateMap introuvable sur {owner.Name}");
                else Patch(h, coroutine, "MoveNext", prefix: nameof(BeforeGenerationStep), postfix: nameof(AfterGenerationStep));
            }

            Patch(h, typeof(MapGenerator), nameof(MapGenerator.GenerateMap), prefix: nameof(TerrainSeed), args: new[] { typeof(int) });
            Patch(h, typeof(MapGenerationController), nameof(MapGenerationController.CryptGeneration), prefix: nameof(CryptSeed));
            Patch(h, typeof(ProceduralTileGeneration), nameof(ProceduralTileGeneration.Generate), prefix: nameof(SeedTiles));
            Patch(h, typeof(GenerateTileObjects), nameof(GenerateTileObjects.Generate), prefix: nameof(SeedTileObjects));
            Patch(h, typeof(RandomObjectPlacer), nameof(RandomObjectPlacer.GenerateInteractables), prefix: nameof(SeedPlacer));
            Patch(h, typeof(SpawnInteractables), nameof(SpawnInteractables.SpawnChests), prefix: nameof(SeedChests));
            Patch(h, typeof(SpawnInteractables), nameof(SpawnInteractables.SpawnShrines), prefix: nameof(SeedShrines));
            Patch(h, typeof(SpawnInteractables), nameof(SpawnInteractables.SpawnOther), prefix: nameof(SeedOther));
            Patch(h, typeof(SpawnInteractables), nameof(SpawnInteractables.SpawnRails), prefix: nameof(SeedRails));
        }

        private static void Patch(Harmony h, Type type, string method, string prefix = null, string postfix = null, Type[] args = null)
        {
            try
            {
                var target = AccessTools.Method(type, method, args) ?? throw new MissingMethodException(type.Name, method);
                h.Patch(target, Hook(prefix), Hook(postfix));
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"[SESSION] patch impossible {type.Name}.{method} : {e.Message}");
            }
        }

        private static HarmonyMethod Hook(string name)
            => name == null ? null : new HarmonyMethod(typeof(SessionPatches), name);

        private static int stageDepth; // > 0 pendant un chargement d'etape : les appels imbriques n'annoncent rien

        private static CoopSession S => SessionModule.Current;
        private static bool Blocked => Coop.IsClient && !S.Applying;

        // ---- flux de run ----

        private static bool StartNewMap(RunConfig __0)
        {
            if (!Coop.Active) return true;
            if (Blocked) { Plugin.Log.LogInfo("[SESSION] seul l'hote lance la run"); return false; }
            if (Coop.IsHost && stageDepth == 0) S.AnnounceRun(RunSetups.From(__0));
            return true;
        }

        private static bool BeforeRestart(out int __state)
        {
            __state = SessionModule.Current.Announcements;
            return !Coop.Active || !Blocked;
        }

        private static void AfterRestart(int __state)
        {
            // si RestartRun ne passe pas par StartNewMap, on annonce ici
            if (Coop.IsHost && S.Announcements == __state) S.AnnounceRun(RunSetups.From(MapController.runConfig));
        }

        private static bool NextStage(out bool __state) => Stage(false, out __state);
        private static bool FinalStage(out bool __state) => Stage(true, out __state);
        private static void AfterStage(bool __state) { if (__state) stageDepth--; }

        private static bool Stage(bool final, out bool entered)
        {
            entered = false;
            if (!Coop.Active) return true;
            if (Blocked) return false;
            if (Coop.IsHost && stageDepth == 0) S.AnnounceStage(final);
            stageDepth++;
            entered = true;
            return true;
        }

        private static bool HostOnlyInteract(ref bool __result)
        {
            if (!Coop.IsClient) return true;
            Plugin.Log.LogInfo("[SESSION] seul l'hote declenche le changement d'etape");
            __result = false;
            return false;
        }

        // ---- generation deterministe ----

        private static void BeforeGenerationStep() { if (Coop.Active) MapSync.Reseed(1); }

        private static void AfterGenerationStep(bool __result)
        {
            if (!Coop.Active || __result) return;
            MapSync.Randomize();
            S.MapGenerated();
        }

        private static void TerrainSeed(ref int __0) { if (Coop.Active) __0 = MapSync.Seed(2); }
        private static void CryptSeed(ref int __0) { if (Coop.Active) __0 = MapSync.Seed(3); }
        private static void SeedTiles() { if (Coop.Active) MapSync.Reseed(4); }
        private static void SeedTileObjects() { if (Coop.Active) MapSync.Reseed(5); }
        private static void SeedPlacer() { if (Coop.Active) MapSync.Reseed(6); }
        private static void SeedChests() { if (Coop.Active) MapSync.Reseed(7); }
        private static void SeedShrines() { if (Coop.Active) MapSync.Reseed(8); }
        private static void SeedOther() { if (Coop.Active) MapSync.Reseed(9); }
        private static void SeedRails() { if (Coop.Active) MapSync.Reseed(10); }
    }
}
