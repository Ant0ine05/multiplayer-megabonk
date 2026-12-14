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
            PatchAllSafe(harmony);   // tous les [HarmonyPatch] de tous les dossiers ; un patch casse ne bloque plus les autres

            Net.NetModule.Init(harmony);                     // S1
            Players.PlayersModule.Init(harmony);             // S2
            Enemies.EnemiesModule.Init(harmony);             // S3
            Session.SessionModule.Init(harmony);             // S4
            World.WorldModule.Init(harmony);                 // S5
            Progression.ProgressionModule.Init(harmony);     // S6
            Safety.SafetyModule.Init(harmony);               // S7
            Debug.DebugModule.Init(harmony);                 // S7
            Lobby.LobbyModule.Init(harmony);                 // S8
        }

        private static void PatchAllSafe(Harmony harmony)
        {
            int ok = 0, ko = 0;
            foreach (var type in typeof(Plugin).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), true).Length == 0) continue;
                try { harmony.CreateClassProcessor(type).Patch(); ok++; }
                catch (System.Exception e) { ko++; Log.LogError($"[PATCH] echec {type.FullName} : {e.InnerException?.Message ?? e.Message}"); }
            }
            Log.LogInfo($"[PATCH] {ok} classes patchees, {ko} en echec");
        }
    }
}
