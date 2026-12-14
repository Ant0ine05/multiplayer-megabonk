using System;
using System.Collections.Generic;
using MultiplayerMegabonk.Contracts;

namespace MultiplayerMegabonk.Players
{
    /// <summary>
    /// Faux transport de test (tant que S1 n'est pas pret) : ce qu'on diffuse revient comme si le
    /// joueur 1 l'avait envoye, apres une latence + gigue + perte simulees. Le decalage lateral du
    /// fantome est applique a la reception par GhostManager.
    /// </summary>
    internal sealed class FakeTransport : INetTransport
    {
        private struct Packet { public double At; public byte Channel; public byte[] Data; }

        private readonly List<Packet> _queue = new List<Packet>();
        private readonly Random _random = new Random(1234);
        private readonly double _latency, _jitter, _loss;
        private readonly Func<double> _clock;
        private bool _joined;

        public FakeTransport(Func<double> clock, double latency, double jitter, double loss)
        {
            _clock = clock;
            _latency = latency;
            _jitter = jitter;
            _loss = loss;
        }

        public bool IsHost => true;
        public bool IsConnected => true;
        public int LocalPlayerId => 0;
        public IReadOnlyList<int> PlayerIds { get; } = new[] { 0, 1 };

        public event Action<int, byte, ArraySegment<byte>> OnMessage;
        public event Action<int> OnPlayerJoined;
        public event Action<int> OnPlayerLeft { add { } remove { } }

        public void Send(int toPlayer, byte channel, ReadOnlySpan<byte> data, bool reliable)
        {
            if (toPlayer == 1) Broadcast(channel, data, reliable);
        }

        public void Broadcast(byte channel, ReadOnlySpan<byte> data, bool reliable)
        {
            if (!reliable && _random.NextDouble() < _loss) return;
            _queue.Add(new Packet { At = _clock() + _latency + _random.NextDouble() * _jitter, Channel = channel, Data = data.ToArray() });
        }

        /// <summary>Livre les paquets arrives a echeance (la gigue peut les desordonner, comme en UDP).</summary>
        public void Poll()
        {
            if (!_joined) { _joined = true; OnPlayerJoined?.Invoke(1); }
            double now = _clock();
            for (int i = 0; i < _queue.Count; i++)
            {
                var p = _queue[i];
                if (p.At > now) continue;
                _queue.RemoveAt(i--);
                OnMessage?.Invoke(1, p.Channel, new ArraySegment<byte>(p.Data));
            }
        }
    }
}
