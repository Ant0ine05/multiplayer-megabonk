using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Assets.Scripts._Data.MapsAndStages;
using Assets.Scripts.Game.Other;
using Assets.Scripts.Managers;
using Assets.Scripts.Saves___Serialization.Progression.Unlocks;
using Assets.Scripts.Steam;
using MultiplayerMegabonk.Safety;
using UnityEngine;

namespace MultiplayerMegabonk.Debug
{
    /// <summary>
    /// Test automatique, uniquement avec MEGABONK_COOP_SELFTEST=1 : simule la coop, tente des sauvegardes,
    /// lance une run, joue les commandes de test, meurt puis quitte. Resultats sous [SELFTEST].
    /// </summary>
    internal static class SelfTest
    {
        static readonly bool enabled = Environment.GetEnvironmentVariable("MEGABONK_COOP_SELFTEST") == "1";
        static int step;
        static float next = 15f;
        static string before;

        public static void Tick()
        {
            if (!enabled || step < 0 || Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 8f;
            try { Step(); }
            catch (Exception e) { Log($"KO etape {step} : {e}"); step = -1; }
        }

        static void Step()
        {
            var saves = SaveManager.Instance;
            switch (step)
            {
                case 0:
                    if (saves == null || !SaveManager.loaded) return;
                    before = Snapshot();
                    DebugState.Manual = true;
                    Check("patchs de securite tous appliques", SaveGuard.MissingPatches == 0);
                    SaveGuard.Latch("self-test");

                    saves.SaveProgression();
                    var progressionBlocked = SaveGuard.BlockedCount("SaveManager.SaveProgression") > 0;
                    Check("SaveProgression bloque", progressionBlocked);
                    if (!progressionBlocked) { step = -1; return; }   // ne surtout pas aller plus loin
                    saves.SaveStats();
                    Check("SaveStats bloque", SaveGuard.BlockedCount("SaveManager.SaveStats") > 0);

                    saves.progression.AddSilver(1000);   // gain "coop" en memoire : ne doit jamais etre ecrit
                    saves.SaveProgression();

                    MyAchievements.TryUnlock("SELFTEST_FAKE");
                    Check("MyAchievements.TryUnlock bloque", SaveGuard.BlockedCount("MyAchievements.TryUnlock") > 0);
                    SteamAchievementsManager.TryUnlockAchievement("SELFTEST_FAKE");
                    Check("succes Steam bloque", SaveGuard.BlockedCount("SteamAchievementsManager.TryUnlockAchievement") > 0);
                    Check("fichiers de save intacts (menu)", Snapshot() == before);

                    Log(DebugCommands.Run("/seed 12345"));
                    var map = DataManager.Instance.GetMap(EMap.Forest);
                    var config = new RunConfig { mapData = map, stageData = map.stages[0], mapTierIndex = 0 };
                    MapController.StartNewMap(config);
                    Log("run demandee");
                    break;
                case 1:
                case 2:
                    break;   // laisser la run demarrer
                case 3:
                    Log(DebugCommands.Run("/spawn Skeleton 10"));
                    Log(DebugCommands.Run("/tp up 10"));
                    break;
                case 4:
                    
                    Log($"mapSeed du MapGenerationController = {MapGenerationController.mapSeed}");
                    var shot = Path.Combine(BepInEx.Paths.BepInExRootPath, "selftest.png");
                    ScreenCapture.CaptureScreenshot(shot);
                    Log("capture : " + shot);
                    break;
                case 5:
                    if (GameManager.Instance != null) { GameManager.Instance.OnDied(); Log("mort du joueur declenchee"); }
                    else Log("KO pas de GameManager : la run n'a pas demarre");
                    break;
                case 6:
                    break;
                default:
                    Check("fichiers de save intacts (fin de run)", Snapshot() == before);
                    Log($"termine, {SaveGuard.BlockedCalls} appels bloques, fermeture du jeu");
                    step = -1;
                    Application.Quit();
                    return;
            }
            step++;
        }

        static string Snapshot()
        {
            var dir = Path.Combine(Application.persistentDataPath, "Saves", "CloudDir");
            using var sha = SHA256.Create();
            return string.Join(";", Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
                .Where(f => Path.GetFileName(f).StartsWith("progression") || Path.GetFileName(f).StartsWith("stats"))
                .OrderBy(f => f)
                .Select(f => Path.GetFileName(f) + ":" + File.GetLastWriteTimeUtc(f).Ticks + ":" + Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(f)))));
        }

        static void Check(string what, bool ok) => Log($"{(ok ? "OK" : "KO")} {what}");
        static void Log(string message) => Plugin.Log.LogInfo("[SELFTEST] " + message);
    }
}
