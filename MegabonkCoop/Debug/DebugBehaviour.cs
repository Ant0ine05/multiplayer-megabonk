using System;
using System.Text;
using Assets.Scripts.Managers;
using MultiplayerMegabonk.Contracts;
using MultiplayerMegabonk.Safety;
using UnityEngine;

namespace MultiplayerMegabonk.Debug
{
    /// <summary>F5 = mode debug (overlay + logs), Inser = console, Origine = simuler la coop (test de la protection).</summary>
    public class DebugBehaviour : MonoBehaviour
    {
        public DebugBehaviour(IntPtr ptr) : base(ptr) { }

        string text = "";
        float nextRefresh;
        bool failed;

        void Update()
        {
            try
            {
                NetStats.Tick();
                SelfTest.Tick();
                if (DebugState.Enabled && Time.unscaledTime >= nextRefresh)
                {
                    nextRefresh = Time.unscaledTime + 0.5f;
                    text = Describe();
                }
            }
            catch (Exception e) { Report(e); }
        }

        void OnGUI()
        {
            try
            {
                var e = Event.current;
                if (e != null && e.type == EventType.KeyDown)
                {
                    if (e.keyCode == KeyCode.F5)
                    {
                        DebugState.Manual = !DebugState.Manual;
                        nextRefresh = 0;
                        if (!DebugState.Enabled) DebugConsoleInput.Close();
                        e.Use();
                    }
                    else if (DebugState.Enabled)
                    {
                        if (e.keyCode == KeyCode.Insert) { DebugConsoleInput.Toggle(); e.Use(); }
                        else if (e.keyCode == KeyCode.Home) { SaveGuard.Latch("coop simulee (Origine)"); nextRefresh = 0; e.Use(); }
                        else if (DebugConsoleInput.Open) DebugConsoleInput.HandleKey(e);
                    }
                }

                if (!DebugState.Enabled) return;
                const float height = 150f;
                GUI.Box(new Rect(10, 10, 420, height), "");
                GUI.Label(new Rect(18, 14, 410, height - 8), text);
                DebugConsoleInput.Draw(10 + height + 6);
            }
            catch (Exception ex) { Report(ex); }
        }

        static string Describe()
        {
            var sb = new StringBuilder("Multiplayer Megabonk - debug (F5 Inser Origine)\n");
            sb.Append(Coop.Active ? (Coop.IsHost ? "coop : hote" : "coop : client") : "coop : inactive").Append('\n');

            sb.Append("saves : ").Append(SaveGuard.Blocking ? $"BLOQUEES ({SaveGuard.BlockedCalls} appels)" : "normales");
            if (SaveGuard.MissingPatches > 0) sb.Append($"  ATTENTION {SaveGuard.MissingPatches} patchs manquants");
            sb.Append('\n');

            var enemies = EnemyManager.Instance;
            sb.Append("ennemis : ").Append(enemies != null ? enemies.numEnemies.ToString() : "-").Append('\n');

            var players = Coop.Active ? Coop.Session.PlayerIds.Count : 1;
            sb.Append("joueurs : ").Append(players).Append('\n');

            sb.Append("ping : ");
            if (NetStats.PingMs.Count == 0) sb.Append('-');
            foreach (var p in NetStats.PingMs) sb.Append($"J{p.Key} {p.Value:0} ms  ");
            sb.Append('\n');

            sb.Append("recu : ").Append(Coop.Active ? $"{NetStats.BytesPerSecond} octets/s" : "-");
            return sb.ToString();
        }

        void Report(Exception e)
        {
            if (failed) return;
            failed = true;
            Plugin.Log.LogError($"[DEBUG] {e}");
        }
    }
}
