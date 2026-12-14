using System;
using System.Globalization;
using Actors.Enemies;
using Assets.Scripts.Actors.Enemies;
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Managers;
using MultiplayerMegabonk.Safety;
using UnityEngine;

namespace MultiplayerMegabonk.Debug
{
    /// <summary>
    /// Commandes de test. Toute commande qui triche verrouille SaveGuard :
    /// meme en solo, rien de ce qu'elle provoque ne doit atteindre la sauvegarde.
    /// </summary>
    internal static class DebugCommands
    {
        const int MaxSpawn = 500;

        public static string Run(string line)
        {
            var args = line.Trim().TrimStart('/').Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (args.Length == 0) return "";
            string result;
            try
            {
                switch (args[0].ToLowerInvariant())
                {
                    case "spawn": result = Spawn(args); break;
                    case "seed": result = Seed(args); break;
                    case "tp": result = Teleport(args); break;
                    case "help": result = "/spawn <ennemi> [n] | /seed [n|off] | /tp <x y z> | /tp up [h]"; break;
                    default: result = "commande inconnue (/help)"; break;
                }
            }
            catch (Exception e) { result = "erreur : " + e.Message; }
            Plugin.Log.LogInfo($"[DEBUG] {line} -> {result}");
            return result;
        }

        static string Spawn(string[] args)
        {
            if (args.Length < 2 || !Enum.TryParse(args[1], true, out EEnemy type) || !Enum.IsDefined(typeof(EEnemy), type))
                return "usage : /spawn <ennemi> [n], ex. /spawn Skeleton 10";
            var count = 1;
            if (args.Length > 2 && (!int.TryParse(args[2], out count) || count < 1)) return "nombre invalide";
            count = Math.Min(count, MaxSpawn);

            var player = MyPlayer.Instance;
            var manager = EnemyManager.Instance;
            var data = DataManager.Instance != null ? DataManager.Instance.GetEnemyData(type) : null;
            if (player == null || manager == null) return "pas de run en cours";
            if (data == null) return $"donnees introuvables pour {type}";

            SaveGuard.Latch("commande de test /spawn");
            var done = 0;
            for (var i = 0; i < count; i++)
            {
                var angle = i * Mathf.PI * 2f / count;
                var pos = player.transform.position + new Vector3(Mathf.Cos(angle) * 8f, 2f, Mathf.Sin(angle) * 8f);
                if (manager.SpawnEnemy(data, pos, 0, true, EEnemyFlag.None, false, 1f) != null) done++;
            }
            return $"{done}/{count} {type}";
        }

        static string Seed(string[] args)
        {
            if (args.Length < 2)
                return DebugState.SeedOverride.HasValue ? $"seed imposee : {DebugState.SeedOverride}" : "aucune seed imposee";
            if (args[1].Equals("off", StringComparison.OrdinalIgnoreCase))
            {
                DebugState.SeedOverride = null;
                return "seed du jeu retablie";
            }
            if (!int.TryParse(args[1], out var seed)) return "usage : /seed <entier|off>";
            SaveGuard.Latch("commande de test /seed");
            DebugState.Manual = true;   // sinon la seed imposee serait ignoree hors coop
            DebugState.SeedOverride = seed;
            return $"seed {seed} imposee a MapGenerator (sans effet sur la foret, voir journal)";
        }

        static string Teleport(string[] args)
        {
            var player = MyPlayer.Instance;
            if (player == null || player.playerMovement == null) return "pas de run en cours";
            Vector3 target;
            if (args.Length >= 2 && args[1].Equals("up", StringComparison.OrdinalIgnoreCase))
            {
                var height = 20f;
                if (args.Length > 2 && !TryFloat(args[2], out height)) return "hauteur invalide";
                target = player.transform.position + Vector3.up * height;
            }
            else
            {
                if (args.Length < 4 || !TryFloat(args[1], out var x) || !TryFloat(args[2], out var y) || !TryFloat(args[3], out var z))
                    return "usage : /tp <x y z> ou /tp up [h]";
                target = new Vector3(x, y, z);
            }
            SaveGuard.Latch("commande de test /tp");
            player.playerMovement.TeleportPlayer(target);
            return $"teleporte en {target.ToString()}";
        }

        static bool TryFloat(string s, out float value)
            => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
