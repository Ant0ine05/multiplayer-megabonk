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
        internal static ConfigEntry<bool> UseFakeTransport;
        internal static ConfigEntry<NetMode> Mode;
        internal static ConfigEntry<string> Target;
        internal static ConfigEntry<bool> ImmediateStart;
        internal static ConfigEntry<int> ReadyTimeout;

        /// <summary>Appele une fois par Plugin.cs.</summary>
        public static void Init(Harmony harmony)
        {
            var config = new ConfigFile(Path.Combine(Paths.ConfigPath, "multiplayer.megabonk.session.cfg"), true);
            FixedSeed = config.Bind("Session", "Seed", 0, "Seed imposee par l'hote (0 = aleatoire a chaque run).");
            ImmediateStart = config.Bind("Session", "DemarrageImmediat", false, "true : les clients demarrent aussitot, sans etape pret (pour tester).");
            ReadyTimeout = config.Bind("Session", "DelaiPretSecondes", 60, "Temps maximum laisse aux clients pour etre prets.");
            Mode = config.Bind("Reseau", "Mode", NetMode.Udp, "Transport utilise par F1/F2 : Udp ou Steam.");
            Target = config.Bind("Reseau", "Cible", "127.0.0.1:27777", "Cible de F2 : ip:port en UDP, identifiant de lobby en Steam.");
            UseFakeTransport = config.Bind("Debug", "FauxTransport", false, "true : teste sans S1, l'autre joueur est simule.");
            FakeLatencyMs = config.Bind("Debug", "FakeLatencyMs", 100, "Latence simulee du faux transport.");

            Current = new CoopSession();
            Coop.Session = Current;
            SessionPatches.Apply(harmony);
            IL2CPPChainloader.AddUnityComponent<SessionBehaviour>();

            Plugin.Log.LogInfo("[SESSION] module charge - F1 heberger, F2 rejoindre, F3 annuler le pret (ou hote simule), F4 quitter");
        }
    }
}
