using System;
using System.IO;
using Assets.Scripts.Actors.Player;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using MultiplayerMegabonk.Contracts;
using UnityEngine;

namespace MultiplayerMegabonk.Players
{
    /// <summary>S2 - Joueur distant (fantome). Seul ce dossier est modifiable par cet objectif.</summary>
    public static class PlayersModule
    {
        internal static readonly GhostManager Ghosts = new GhostManager();

        /// <summary>Appele une fois par Plugin.cs. Les classes [HarmonyPatch] sont deja appliquees par PatchAll.</summary>
        public static void Init(Harmony harmony)
        {
            var config = new ConfigFile(Path.Combine(Paths.ConfigPath, "multiplayer.megabonk.ghost.cfg"), true);
            var name = config.Bind("Joueur", "Nom", "", "Nom affiche au-dessus de la tete (vide = Joueur N)");
            var test = config.Bind("Test", "FauxFantome", false,
                "Affiche un fantome qui rejoue votre trajectoire, sans reseau (hors partie coop uniquement)");
            var latency = config.Bind("Test", "LatenceMs", 100, "Latence simulee du faux transport");
            var jitter = config.Bind("Test", "GigueMs", 30, "Gigue simulee du faux transport");
            var loss = config.Bind("Test", "PertePourcent", 5, "Perte de paquets simulee");

            Ghosts.LocalName = name.Value;
            if (test.Value)
                Ghosts.FakeFactory = () => new FakeTransport(() => Time.unscaledTimeAsDouble,
                    latency.Value / 1000.0, jitter.Value / 1000.0, loss.Value / 100.0);

            Coop.Players = Ghosts;
            try { NameTags.Install(); }
            catch (Exception e) { Plugin.Log.LogWarning($"[GHOST] noms desactives : {e.Message}"); }
            Plugin.Log.LogInfo($"[GHOST] module charge (faux fantome = {test.Value})");
        }
    }

    [HarmonyPatch(typeof(MyPlayer), nameof(MyPlayer.LateUpdate))]
    internal static class Patch_Player_LateUpdate_Ghosts
    {
        private static float _nextError;

        static void Postfix(MyPlayer __instance)
        {
            try { PlayersModule.Ghosts.Tick(__instance); }
            catch (Exception e)
            {
                if (Time.unscaledTime < _nextError) return;
                _nextError = Time.unscaledTime + 5f;
                Plugin.Log.LogError($"[GHOST] {e}");
            }
        }
    }
}
