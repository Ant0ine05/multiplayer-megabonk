using System;
using System.Collections.Generic;
using System.Numerics;

namespace MultiplayerMegabonk.Players
{
    /// <summary>
    /// Interpolation par snapshots : on affiche le joueur distant avec un leger retard (InterpDelay)
    /// pour avoir toujours deux etats entre lesquels interpoler, meme avec de la gigue ou une perte.
    /// La latence reseau est absorbee par l'estimation du decalage d'horloge. Aucun type Unity ici.
    /// </summary>
    internal sealed class SnapshotBuffer
    {
        public const double InterpDelay = 0.12;       // un peu plus de 2 paquets a 20 Hz
        public const double MaxExtrapolation = 0.15;
        private const float TeleportDistance = 15f;
        private const double ResetGap = 2.0;

        private readonly List<PlayerState> _states = new List<PlayerState>();
        private double _offset;                       // horloge locale - horloge distante (inclut la latence)
        private double _lastArrival;

        public PlayerState Latest => _states.Count == 0 ? null : _states[_states.Count - 1];

        public void Clear() => _states.Clear();

        /// <param name="now">horloge locale a la reception</param>
        public void Add(PlayerState s, double now)
        {
            // Long silence (chargement, reconnexion, emetteur relance) : on repart de zero.
            if (_states.Count > 0 && now - _lastArrival > ResetGap) _states.Clear();

            double sample = now - s.Time;
            if (_states.Count == 0) _offset = sample;
            else if (s.Seq <= Latest.Seq) return;                 // en retard ou duplique
            else if (sample < _offset) _offset = sample;          // paquet le plus rapide vu
            else _offset += (sample - _offset) * 0.01;            // derive lente si la latence monte
            _lastArrival = now;

            _states.Add(s);
            if (_states.Count > 32) _states.RemoveAt(0);
        }

        /// <summary>Etat interpole a afficher a l'instant local 'now'.</summary>
        public bool TrySample(double now, out Vector3 position, out Vector3 modelPosition, out Quaternion rotation, out float animTime, out PlayerState discrete)
        {
            position = modelPosition = default;
            rotation = Quaternion.Identity;
            animTime = 0f;
            discrete = null;
            if (_states.Count == 0) return false;

            double t = now - _offset - InterpDelay;
            while (_states.Count > 2 && _states[1].Time <= t) _states.RemoveAt(0);

            var a = _states[0];
            var b = _states.Count > 1 ? _states[1] : a;
            double span = b.Time - a.Time;
            float k = 0f;
            if (span > 1e-6)
            {
                double max = 1.0 + MaxExtrapolation / span;       // extrapole un peu si le paquet suivant manque
                k = (float)Math.Min(Math.Max((t - a.Time) / span, 0.0), max);
            }
            if (Vector3.Distance(a.ModelPosition, b.ModelPosition) > TeleportDistance) k = k < 1f ? 0f : 1f;

            position = Vector3.Lerp(a.Position, b.Position, k);
            modelPosition = Vector3.Lerp(a.ModelPosition, b.ModelPosition, k);
            rotation = Quaternion.Slerp(a.ModelRotation, b.ModelRotation, Math.Min(k, 1f));
            discrete = k >= 1f ? b : a;
            // Meme etat qui avance : on interpole. Changement d'etat ou redemarrage : on garde la valeur recue.
            animTime = a.AnimState == b.AnimState && b.AnimTime >= a.AnimTime
                ? a.AnimTime + (b.AnimTime - a.AnimTime) * k
                : discrete.AnimTime;
            return true;
        }
    }
}
