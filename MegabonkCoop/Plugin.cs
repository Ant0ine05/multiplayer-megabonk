using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace MultiplayerMegabonk
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "dev.local.multiplayer.megabonk";
        public const string Name = "Multiplayer Mégabonk";
        public const string Version = "0.1.0";

        internal new static ManualLogSource Log;

        // NE PAS MODIFIER depuis un objectif : chaque objectif expose XxxModule.Init() dans son dossier.
        public override void Load()
        {
            Log = base.Log;
            Log.LogInfo($"{Name} {Version} charge");

            var harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);   // applique tous les [HarmonyPatch] de tous les dossiers

            Net.NetModule.Init(harmony);                     // S1
            Players.PlayersModule.Init(harmony);             // S2
            Enemies.EnemiesModule.Init(harmony);             // S3
            Session.SessionModule.Init(harmony);             // S4
            World.WorldModule.Init(harmony);                 // S5
            Progression.ProgressionModule.Init(harmony);     // S6
            Safety.SafetyModule.Init(harmony);               // S7
            Debug.DebugModule.Init(harmony);                 // S7
        }
    }
}
