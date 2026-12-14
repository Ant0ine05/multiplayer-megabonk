using System.Collections.Generic;
using System.Text;
using Assets.Scripts.Game.Spawning;
using MultiplayerMegabonk.Contracts;
using UnityEngine;
using V3 = System.Numerics.Vector3;

namespace MultiplayerMegabonk.Enemies
{
    /// <summary>
    /// Cote hote : le jeu ne fait apparaitre les ennemis qu'autour de MyPlayer. On attribue les spawns a tour
    /// de role aux joueurs vivants ; pour un joueur distant, le jeu calcule lui-meme un point au sol dans son
    /// anneau habituel, centre sur ce joueur.
    /// </summary>
    internal sealed class SpawnSpread
    {
        private const int Tries = 6, AttemptsPerTry = 10;

        public float PerPlayer = 1.5f;

        private readonly List<V3> _positions = new List<V3>(4);
        private readonly SortedDictionary<int, int> _spawns = new SortedDictionary<int, int>();
        private int _turn;

        /// <summary>Joueur du spawn en cours, -1 hors repartition.</summary>
        public int Current { get; private set; } = -1;
        /// <summary>Aucun point valide pres du joueur distant : spawn laisse pres de l'hote.</summary>
        public int Fallbacks { get; private set; }

        public void Reset()
        {
            _spawns.Clear();
            _turn = 0;
            Current = -1;
            Fallbacks = 0;
        }

        /// <summary>
        /// Choisit le joueur du prochain spawn. true : 'position' est pres d'un joueur distant ;
        /// false : laisser le jeu faire (tour de l'hote, ou aucun sol valide).
        /// </summary>
        public bool TryPlaceRemote(int localId, Vector3 local, bool localAlive, List<PlayerInfo> remotes, out Vector3 position)
        {
            position = default;
            int count = remotes.Count + (localAlive ? 1 : 0);
            if (count == 0) { Current = -1; return false; }

            int index = (int)((uint)_turn++ % (uint)count);
            if (localAlive && index == 0) { Current = localId; return false; }
            var target = remotes[index - (localAlive ? 1 : 0)];

            _positions.Clear();
            if (localAlive) _positions.Add(new V3(local.x, local.y, local.z));
            foreach (var p in remotes) _positions.Add(new V3(p.Position.x, p.Position.y, p.Position.z));

            SpawnPositions.GetSpawnDistances(out float min, out float max);    // anneau du jeu (grandit avec le temps)
            var at = target.Position;
            var center = new V3(at.x, at.y, at.z);
            var invalid = SpawnPositions.INVALID_POS;
            for (int i = 0; i < Tries; i++)
            {
                // sol seulement, comme les spawns normaux
                var p = SpawnPositions.GetEnemySpawnPositionAroundPoint(at, min, max, AttemptsPerTry, true, 999f);
                if (p.x == invalid.x && p.y == invalid.y && p.z == invalid.z) continue;
                if (!SpawnRules.Acceptable(new V3(p.x, p.y, p.z), center, _positions, min)) continue;
                position = p;
                Current = target.PlayerId;
                return true;
            }
            Fallbacks++;
            Current = localId;
            return false;
        }

        /// <summary>A appeler apres le spawn : compte l'ennemi reellement cree.</summary>
        public void Done(bool spawned)
        {
            if (spawned && Current >= 0)
            {
                _spawns.TryGetValue(Current, out var n);
                _spawns[Current] = n + 1;
            }
            Current = -1;
        }

        public string Describe(int remotes)
        {
            var text = new StringBuilder($"spawns (x{SpawnRules.Factor(PerPlayer, remotes):0.00}) :");
            foreach (var pair in _spawns) text.Append($" J{pair.Key + 1}={pair.Value}");
            return text.Append($", replis={Fallbacks}").ToString();
        }
    }
}
