using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace MultiplayerMegabonk.Enemies
{
    /// <summary>S3 - Ennemis (hote autoritaire). Seul ce dossier est modifiable par cet objectif.</summary>
    public static class EnemiesModule
    {
        internal static EnemySync Sync;

        /// <summary>Appele une fois par Plugin.cs.</summary>
        public static void Init(Harmony harmony)
        {
            var config = new ConfigFile(Path.Combine(Paths.ConfigPath, "multiplayer.megabonk.enemies.cfg"), true);
            var simulate = config.Bind("Test", "ClientSimule", false,
                "Hors coop : replique les ennemis vers un client simule (100 ms, 5 % de perte) pour mesurer le debit.");
            var panel = config.Bind("Debug", "Compteurs", false, "Affiche les compteurs au lancement (touche Fin pour basculer).");

            var perPlayer = config.Bind("Spawns", "EnnemisParJoueur", 1.5f,
                "Hote : chaque joueur distant ajoute (valeur - 1) fois le nombre d'ennemis du solo. 1 = total inchange (0,5 a 4).");
            Sync = new EnemySync { SimulateClient = simulate.Value, Visible = panel.Value };
            Sync.Host.Spawns.PerPlayer = perPlayer.Value;
            EnemyPatches.Init(harmony);     // aucun patch ici : poses par role, des que la coop est active
            IL2CPPChainloader.AddUnityComponent<EnemySyncBehaviour>();
            Plugin.Log.LogInfo("[ENEMY] module charge (Fin = compteurs)");
        }
    }
}
