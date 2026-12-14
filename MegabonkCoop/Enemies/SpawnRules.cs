using System;
using System.Collections.Generic;
using System.Numerics;

namespace MultiplayerMegabonk.Enemies
{
    /// <summary>Regles de repartition des spawns entre joueurs. Aucun type Unity : teste par le banc.</summary>
    internal static class SpawnRules
    {
        public const float MaxHeightGap = 25f;    // au-dela : toit, falaise ou etage different
        private const float MinDistanceSlack = 0.95f;

        /// <summary>
        /// Multiplicateur du rythme et du nombre vise : chaque joueur distant ajoute (parJoueur - 1) fois le solo.
        /// parJoueur = 1 : total inchange.
        /// </summary>
        public static float Factor(float perPlayer, int remotes)
        {
            if (remotes <= 0 || !float.IsFinite(perPlayer)) return 1f;
            return Math.Max(0.5f, 1f + (Math.Clamp(perPlayer, 0.5f, 4f) - 1f) * remotes);
        }

        /// <summary>Un point autour du joueur vise doit rester a bonne hauteur et loin de TOUS les joueurs.</summary>
        public static bool Acceptable(Vector3 point, Vector3 target, IReadOnlyList<Vector3> players, float minDistance)
        {
            if (Math.Abs(point.Y - target.Y) > MaxHeightGap) return false;
            float min = minDistance * MinDistanceSlack;
            foreach (var p in players)
            {
                float dx = point.X - p.X, dz = point.Z - p.Z;
                if (dx * dx + dz * dz < min * min) return false;
            }
            return true;
        }
    }
}
