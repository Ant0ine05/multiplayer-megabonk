using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using MultiplayerMegabonk.Contracts;
using UnityEngine;

namespace MultiplayerMegabonk.Lobby
{
    /// <summary>S8 - Salon et interface. Ne passe que par les contrats (Coop.Net, Coop.Session).</summary>
    public static class LobbyModule
    {
        internal static ConfigEntry<KeyCode> ToggleKey;
        internal static ConfigEntry<KeyCode> DumpKey;
        internal static ConfigEntry<NetMode> Mode;
        internal static ConfigEntry<string> UdpTarget;

        public static void Init(Harmony harmony)
        {
            var config = new ConfigFile(Path.Combine(Paths.ConfigPath, "multiplayer.megabonk.lobby.cfg"), true);
            ToggleKey = config.Bind("Salon", "Touche", KeyCode.PageUp, "Ouvre ou ferme le salon (nom de KeyCode Unity).");
            DumpKey = config.Bind("Debug", "ToucheDumpUi", KeyCode.F10, "En mode debug : ecrit la hierarchie du menu principal dans BepInEx/ui_dump.txt.");
            Mode = config.Bind("Salon", "Mode", NetMode.Udp, "Dernier mode choisi dans le salon : Udp ou Steam.");
            UdpTarget = config.Bind("Salon", "AdresseUdp", "127.0.0.1:27777", "Derniere adresse ip:port saisie dans le salon.");

            try
            {
                LobbyPanel.Install();
                Plugin.Log.LogInfo($"[LOBBY] module charge ({ToggleKey.Value} = salon)");
            }
            catch (Exception e) { Plugin.Log.LogError($"[LOBBY] salon indisponible : {e}"); }
        }
    }
}
