using System;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Game.Other;
using Assets.Scripts.Managers;
using Assets.Scripts.MapGeneration.ProceduralTiles;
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
            Patch(h, typeof(MapSelectionUi), nameof(MapSelectionUi.StartMap), prefix: nameof(StartMapButton));
            Patch(h, typeof(MainMenu), nameof(MainMenu.GoToMapSelection), prefix: nameof(CharacterConfirm));
            Patch(h, typeof(MapController), nameof(MapController.RestartRun), prefix: nameof(Restart));
            Patch(h, typeof(MapController), nameof(MapController.LoadNextStage), prefix: nameof(NextStage));
            Patch(h, typeof(MapController), nameof(MapController.LoadFinalStage), prefix: nameof(FinalStage));
            Patch(h, typeof(InteractablePortal), nameof(InteractablePortal.Interact), prefix: nameof(HostOnlyInteract));
            Patch(h, typeof(InteractableBossSpawnerFinal), nameof(InteractableBossSpawnerFinal.Interact), prefix: nameof(HostOnlyInteract));

            foreach (var owner in new[] { typeof(MapGenerationController), typeof(MapGenerationFinalBoss) })
            {
                var coroutine = owner.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
                    .FirstOrDefault(t => t.Name.Contains("GenerateMap"));
                if (coroutine == null) Plugin.Log.LogError($"[SESSION] coroutine GenerateMap introuvable sur {owner.Name}");
                else Patch(h, coroutine, "MoveNext", prefix: nameof(BeforeGenerationStep), postfix: nameof(AfterGenerationStep));
            }

            // methodes qui recoivent leur graine en argument : on la remplace
            Patch(h, typeof(MapGenerator), nameof(MapGenerator.GenerateMap), nameof(SeedArg0), nameof(AfterPhase), new[] { typeof(int) });
            Patch(h, typeof(MapGenerationController), nameof(MapGenerationController.CryptGeneration), nameof(SeedArg0), nameof(AfterPhase));
            Patch(h, typeof(Maze), nameof(Maze.Generate), nameof(SeedArg2), nameof(AfterPhase));
            Patch(h, typeof(MazeHeightGenerator), nameof(MazeHeightGenerator.GenerateHeight), nameof(SeedArg2), nameof(AfterPhase));
            Patch(h, typeof(MazeHeightGenerator), nameof(MazeHeightGenerator.GenerateHeightHein), nameof(SeedArg2), nameof(AfterPhase));
            Patch(h, typeof(MazeHeightGenerator), nameof(MazeHeightGenerator.GenerateHeightMe), nameof(SeedArg2), nameof(AfterPhase));

            // methodes qui tirent dans les generateurs globaux : on les reinitialise avant
            Seeded(h, typeof(ProceduralTileGeneration), nameof(ProceduralTileGeneration.Generate));
            Seeded(h, typeof(GenerateTileObjects), nameof(GenerateTileObjects.Generate));
            Seeded(h, typeof(RandomObjectPlacer), nameof(RandomObjectPlacer.GenerateInteractables));
            Seeded(h, typeof(SpawnInteractables), nameof(SpawnInteractables.SpawnChests));
            Seeded(h, typeof(SpawnInteractables), nameof(SpawnInteractables.SpawnShrines));
            Seeded(h, typeof(SpawnInteractables), nameof(SpawnInteractables.SpawnOther));
            Seeded(h, typeof(SpawnInteractables), nameof(SpawnInteractables.SpawnRails));
        }

        private static void Seeded(Harmony h, Type type, string method)
            => Patch(h, type, method, nameof(SeedGlobals), nameof(AfterPhase));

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

        private static CoopSession S => SessionModule.Current;

        // pendant un chargement, les appels internes du jeu (StartNewMap -> LoadNextStage) font partie de l'ordre en cours
        private static bool Blocked => Coop.IsClient && !S.Applying && !S.Loading;
        private static bool ShouldAnnounce => Coop.IsHost && !S.Loading;

        // ---- flux de run ----

        // clic "lancer" du menu : retenu tant que les joueurs ne sont pas prets
        private static bool StartMapButton(MapSelectionUi __instance)
            => !Coop.Active || S.HasPendingLaunch || __instance.runConfig?.mapData == null
               || !S.HoldStart(__instance.runConfig, __instance);

        // "Confirmer" de l'ecran de personnage : chez le client il vaut "pret", la map est choisie par l'hote
        private static bool CharacterConfirm()
        {
            if (!Coop.Active) return true;
            try { return !S.HoldCharacterConfirm(); }
            catch (Exception e)
            {
                Plugin.Log.LogError($"[SESSION] confirmation du personnage : {e}");
                return true;
            }
        }

        private static bool StartNewMap(ref RunConfig __0)
        {
            if (!Coop.Active) return true;
            var launch = S.ConsumeLaunch();
            if (launch != null)
            {
                if (Coop.IsClient) { __0 = launch; return true; } // map et tier de l'hote, personnage du client
            }
            else if (MapController.IsMainMenu() && S.HoldStart(__0, null)) return false;

            if (Blocked) { Plugin.Log.LogInfo("[SESSION] seul l'hote lance la run"); return false; }
            if (ShouldAnnounce) S.AnnounceRun(RunSetups.From(__0));
            return true;
        }

        private static bool Restart()
        {
            if (!Coop.Active) return true;
            if (Blocked) return false;
            if (ShouldAnnounce) S.AnnounceRun(RunSetups.From(MapController.runConfig));
            return true;
        }

        private static bool NextStage() => Stage(false);
        private static bool FinalStage() => Stage(true);

        private static bool Stage(bool final)
        {
            if (!Coop.Active) return true;
            if (Blocked) return false;
            if (ShouldAnnounce) S.AnnounceStage(final);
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

        private static void BeforeGenerationStep() { if (Coop.Active) ApplyGlobals("etape-coroutine", 1); }

        private static void AfterGenerationStep(bool __result)
        {
            if (!Coop.Active) return;
            GenTrace.After("etape-coroutine");
            if (__result) return;
            // les Start() des derniers objets crees tournent a l'image suivante : ils doivent tirer les memes
            // nombres partout. Le hasard propre a chacun revient apres l'empreinte (CoopSession).
            ApplyGlobals("apres-generation", Salt("apres-generation"));
            S.MapGenerated();
        }

        private static void SeedGlobals(MethodBase __originalMethod)
        {
            if (!Coop.Active) return;
            string phase = Phase(__originalMethod);
            ApplyGlobals(phase, Salt(phase));
        }

        private static void SeedArg0(MethodBase __originalMethod, ref int __0) => ReplaceSeed(__originalMethod, ref __0);
        private static void SeedArg2(MethodBase __originalMethod, ref int __2) => ReplaceSeed(__originalMethod, ref __2);

        private static void AfterPhase(MethodBase __originalMethod)
        {
            if (Coop.Active) GenTrace.After(Phase(__originalMethod));
        }

        private static void ApplyGlobals(string phase, int salt)
        {
            GenTrace.Before(phase, MapSync.Seed(salt), GenTrace.State());
            MapSync.Reseed(salt);
        }

        private static void ReplaceSeed(MethodBase method, ref int seed)
        {
            if (!Coop.Active) return;
            string phase = Phase(method);
            int ours = MapSync.Seed(Salt(phase));
            GenTrace.Before(phase, ours, $"graine={seed}");
            seed = ours;
        }

        private static string Phase(MethodBase method) => $"{method.DeclaringType.Name}.{method.Name}";

        /// <summary>Sel stable, identique sur les deux machines (string.GetHashCode ne l'est pas).</summary>
        private static int Salt(string phase)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (var c in phase) h = (h ^ c) * 16777619u;
                return (int)h;
            }
        }
    }
}
