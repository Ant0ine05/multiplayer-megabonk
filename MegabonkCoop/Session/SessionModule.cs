using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using MultiplayerMegabonk.Contracts;

namespace MultiplayerMegabonk.Session
{
    /// <summary>S4 - Session, lobby et flux de run. Seul ce dossier est modifiable par cet objectif.</summary>
    public static class SessionModule
    {
        internal static CoopSession Current;
        internal static ConfigEntry<int> FixedSeed;
        internal static ConfigEntry<int> FakeLatencyMs;

        /// <summary>Appele une fois par Plugin.cs.</summary>
        public static void Init(Harmony harmony)
        {
            var config = new ConfigFile(Path.Combine(Paths.ConfigPath, "multiplayer.megabonk.session.cfg"), true);
            FixedSeed = config.Bind("Session", "Seed", 0, "Seed imposee par l'hote (0 = aleatoire a chaque run).");
            FakeLatencyMs = config.Bind("Debug", "FakeLatencyMs", 100, "Latence simulee du faux transport.");

            Current = new CoopSession();
            Coop.Session = Current;
            SessionPatches.Apply(harmony);
            IL2CPPChainloader.AddUnityComponent<SessionBehaviour>();

            Plugin.Log.LogInfo("[SESSION] module charge - F1 heberger, F2 rejoindre, F3 run de test (client simule), F4 quitter");
        }
    }
}
