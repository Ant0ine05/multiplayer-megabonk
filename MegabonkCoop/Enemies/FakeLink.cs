using System;
using System.Collections.Generic;
using MultiplayerMegabonk.Contracts;

namespace MultiplayerMegabonk.Enemies
{
    /// <summary>
    /// Faux transport hote (0) &lt;-&gt; client (1) avec latence, gigue et perte. Le non fiable peut se perdre
    /// et se desordonner ; le fiable arrive toujours et dans l'ordre. Sert au banc d'essai et au test solo.
    /// </summary>
    internal sealed class FakeLink
    {
        private struct Packet { public double At; public byte Channel; public byte[] Data; public Side To; }

        internal sealed class Side : INetTransport
        {
            private readonly FakeLink _link;
            internal Side Other;
            internal double LastReliableAt;
            public Side(FakeLink link, int id) { _link = link; LocalPlayerId = id; }

            public bool IsHost => LocalPlayerId == 0;
            public bool IsConnected => true;
            public int LocalPlayerId { get; }
            public IReadOnlyList<int> PlayerIds { get; } = new[] { 0, 1 };
            public long Bytes { get; private set; }
            public int Largest { get; private set; }

            public event Action<int, byte, ArraySegment<byte>> OnMessage;
            public event Action<int> OnPlayerJoined { add { } remove { } }
            public event Action<int> OnPlayerLeft { add { } remove { } }

            public void Send(int toPlayer, byte channel, ReadOnlySpan<byte> data, bool reliable)
            {
                if (toPlayer == Other.LocalPlayerId) Broadcast(channel, data, reliable);
            }

            public void Broadcast(byte channel, ReadOnlySpan<byte> data, bool reliable)
            {
                Bytes += data.Length + Wire.Overhead;
                Largest = Math.Max(Largest, data.Length);
                _link.Enqueue(this, channel, data.ToArray(), reliable);
            }

            internal void Deliver(byte channel, byte[] data)
                => OnMessage?.Invoke(Other.LocalPlayerId, channel, new ArraySegment<byte>(data));
        }

        private readonly List<Packet> _queue = new List<Packet>();
        private readonly Random _random;
        private readonly double _latency, _jitter, _loss;
        private double _now;

        public readonly Side Host, Client;

        public FakeLink(double latency, double jitter, double loss, int seed = 1234)
        {
            _latency = latency;
            _jitter = jitter;
            _loss = loss;
            _random = new Random(seed);
            Host = new Side(this, 0);
            Client = new Side(this, 1);
            Host.Other = Client;
            Client.Other = Host;
        }

        private void Enqueue(Side from, byte channel, byte[] data, bool reliable)
        {
            if (!reliable && _random.NextDouble() < _loss) return;
            double at = _now + _latency + _random.NextDouble() * _jitter;
            if (reliable)
            {
                if (_random.NextDouble() < _loss) at += 2 * _latency + 0.15;    // renvoi
                at = Math.Max(at, from.LastReliableAt);
                from.LastReliableAt = at;
            }
            int index = _queue.FindIndex(p => p.At > at);
            _queue.Insert(index < 0 ? _queue.Count : index, new Packet { At = at, Channel = channel, Data = data, To = from.Other });
        }

        public void Advance(double now)
        {
            _now = now;
            while (_queue.Count > 0 && _queue[0].At <= now)
            {
                var p = _queue[0];
                _queue.RemoveAt(0);
                p.To.Deliver(p.Channel, p.Data);
            }
        }
    }
}
