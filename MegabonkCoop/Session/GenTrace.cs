using System.Linq;
using Assets.Scripts.Managers;
using Assets.Scripts.Inventory__Items__Pickups;
using UnityEngine;

namespace MultiplayerMegabonk.Session
{
    /// <summary>
    /// Trace de generation, a comparer ligne a ligne entre hote et client (lignes [SESSION][GEN]).
    /// "recu" = etat/graine avant notre reinitialisation (peut differer sans consequence) ;
    /// "graine" et "apres" doivent etre identiques : la premiere ligne differente designe la phase fautive.
    /// </summary>
    internal static class GenTrace
    {
        private static int line;

        public static void Reset() => line = 0;

        public static void Before(string phase, int seed, string received)
            => Write($"avant {phase} graine={seed} stage={MapController.GetStageIndex()} recu[{received}]");

        public static void After(string phase) => Write($"apres {phase} {State()}");

        public static string State()
        {
            var u = UnityEngine.Random.state;
            var my = Utility.MyRandom.random?.TryCast<ConsistentRandom>();
            string mine = "?";
            if (my != null)
            {
                unchecked
                {
                    uint h = 2166136261u;
                    foreach (var v in my.SeedArray) h = (h ^ (uint)v) * 16777619u;
                    mine = $"{h:X8}/{my.inext}";
                }
            }
            return $"unity={u.s0:X8}.{u.s1:X8}.{u.s2:X8}.{u.s3:X8} myrandom={mine}";
        }

        /// <summary>Donnees joueur et comptages, pour expliquer une map differente.</summary>
        public static void Summary()
        {
            var player = Assets.Scripts.Actors.Player.MyPlayer.Instance;
            var items = RunUnlockables.availableItems;
            Write($"bilan stage={MapController.GetStageIndex()} mapSeed={MapGenerationController.mapSeed} " +
                  $"perso={(player != null ? player.character.ToString() : "?")} raretesEnPool={(items != null ? items.Count : -1)}");

            var names = Object.FindObjectsOfType<BaseInteractable>()
                .Select(i => i.gameObject.name)
                .GroupBy(n => n)
                .OrderBy(g => g.Key, System.StringComparer.Ordinal)
                .Select(g => $"{g.Key}={g.Count()}");
            Write("bilan interactables " + string.Join(", ", names));
        }

        private static void Write(string text) => Plugin.Log.LogInfo($"[SESSION][GEN] {++line:D2} {text}");
    }
}
