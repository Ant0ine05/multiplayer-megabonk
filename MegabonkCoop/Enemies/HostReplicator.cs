using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using MultiplayerMegabonk.Contracts;

namespace MultiplayerMegabonk.Enemies
{
    /// <summary>
    /// Cote hote : compare la liste des ennemis vivants a ce que chaque client connait.
    /// Apparitions et retraits en fiable, positions en non fiable sous un budget d'octets par client
    /// (les plus proches du joueur et les plus en retard passent d'abord). Aucun type Unity ici.
    /// </summary>
    internal sealed class HostReplicator
    {
        public const double TickInterval = 1.0 / 12.0;
        public const int BytesPerSecond = 28500;        // octets reseau, en-tetes compris (cible : 30 Ko/s)
        private const double RefreshAfter = 1.0;        // repare la perte du dernier etat d'un ennemi immobile
        private const float NearDistance = 20f, MidDistance = 45f;

        private sealed class Known
        {
            public short X, Y, Z;
            public byte Yaw, Hp;
            public double SentAt;
            public float Priority;
        }

        private sealed class Peer
        {
            public byte Nonce;
            public bool Announce = true;
            public double Tokens;
            public readonly Dictionary<uint, Known> Known = new Dictionary<uint, Known>();
        }

        private readonly Dictionary<int, Peer> _peers = new Dictionary<int, Peer>();
        private readonly Dictionary<uint, EnemySample> _alive = new Dictionary<uint, EnemySample>();
        private readonly List<uint> _gone = new List<uint>();
        private readonly List<(float priority, uint id)> _candidates = new List<(float, uint)>();
        private readonly List<uint> _selected = new List<uint>();
        private ushort _generation = 1;
        private double _lastTick;

        public long BytesSent { get; private set; }     // cumul, tous clients, en-tetes compris
        public long SnapshotEntries { get; private set; }
        public int PeerCount => _peers.Count;
        public IEnumerable<int> Peers => _peers.Keys;

        public void OnReady(int from, byte nonce)
        {
            if (_peers.TryGetValue(from, out var peer) && peer.Nonce == nonce) return;
            _peers[from] = new Peer { Nonce = nonce };
        }

        public void RemovePeer(int id) => _peers.Remove(id);

        /// <summary>Le message d'un client porte-t-il sur le monde courant ?</summary>
        public bool Accepts(int from, byte nonce, ushort generation)
            => generation == _generation && _peers.TryGetValue(from, out var p) && p.Nonce == nonce;

        /// <summary>Nouvelle map / etape : les ids repartent, tout le monde est reannonce.</summary>
        public void NewWorld()
        {
            _generation++;
            foreach (var peer in _peers.Values)
            {
                peer.Known.Clear();
                peer.Announce = true;
            }
        }

        public void Clear()
        {
            _peers.Clear();
            _lastTick = 0;
        }

        /// <param name="killed">ids retires parce que tues (les autres sont de simples retraits)</param>
        /// <param name="playerPosition">position du joueur d'un client (priorite), null si inconnue</param>
        public void Tick(double now, INetTransport net, IReadOnlyList<EnemySample> enemies, ICollection<uint> killed,
            Func<int, Vector3?> playerPosition)
        {
            double dt = _lastTick > 0 ? Math.Min(now - _lastTick, 0.25) : TickInterval;
            _lastTick = now;

            _alive.Clear();
            foreach (var e in enemies) _alive[e.Id] = e;

            foreach (var pair in _peers)
            {
                var peer = pair.Value;
                peer.Tokens = Math.Min(peer.Tokens + BytesPerSecond * dt, BytesPerSecond * 0.15);
                SendDespawns(net, pair.Key, peer, killed);
                SendSpawns(net, pair.Key, peer, enemies, now);
                SendSnapshot(net, pair.Key, peer, now, playerPosition(pair.Key));
            }
        }

        public void SendHit(INetTransport net, int to, float damage, Vector3 direction)
        {
            if (!_peers.TryGetValue(to, out var peer)) return;
            using var ms = new MemoryStream(16);
            using var w = new BinaryWriter(ms);
            Wire.WriteHeader(w, EnemyMsg.Hit, peer.Nonce, _generation);
            w.Write(damage);
            w.Write(direction.X); w.Write(direction.Z);
            Send(net, to, peer, ms, true);
        }

        private void Send(INetTransport net, int to, Peer peer, MemoryStream ms, bool reliable)
        {
            var data = ms.ToArray();
            net.Send(to, Channels.Enemies, data, reliable);
            peer.Tokens -= data.Length + Wire.Overhead;
            BytesSent += data.Length + Wire.Overhead;
        }

        private void SendDespawns(INetTransport net, int to, Peer peer, ICollection<uint> killed)
        {
            _gone.Clear();
            foreach (var id in peer.Known.Keys)
                if (!_alive.ContainsKey(id)) _gone.Add(id);

            for (int i = 0; i < _gone.Count;)
            {
                using var ms = new MemoryStream(Wire.MaxDatagram);
                using var w = new BinaryWriter(ms);
                Wire.WriteHeader(w, EnemyMsg.Despawn, peer.Nonce, _generation);
                for (; i < _gone.Count && ms.Length + 6 <= Wire.MaxDatagram; i++)
                {
                    uint id = _gone[i];
                    Wire.WriteVar(w, id);
                    w.Write(killed.Contains(id));
                    peer.Known.Remove(id);
                }
                Send(net, to, peer, ms, true);
            }
        }

        // Au plus la moitie du budget disponible : une vague enorme s'etale sur plusieurs ticks.
        private void SendSpawns(INetTransport net, int to, Peer peer, IReadOnlyList<EnemySample> enemies, double now)
        {
            double allowance = peer.Tokens * 0.5;
            MemoryStream ms = null;
            BinaryWriter w = null;
            foreach (var e in enemies)
            {
                if (peer.Known.ContainsKey(e.Id)) continue;
                if (ms != null && ms.Length + 24 > Wire.MaxDatagram)
                {
                    allowance -= ms.Length + Wire.Overhead;
                    Send(net, to, peer, ms, true);
                    ms = null;
                }
                if (ms == null)
                {
                    if (allowance <= 0) break;
                    ms = new MemoryStream(Wire.MaxDatagram);
                    w = new BinaryWriter(ms);
                    Wire.WriteHeader(w, EnemyMsg.Spawn, peer.Nonce, _generation);
                }
                byte hp = Wire.QuantizeHp(e.HpRatio), yaw = Wire.QuantizeYaw(e.Yaw);
                Wire.WriteVar(w, e.Id);
                w.Write(e.Type);
                Wire.WriteVar(w, (uint)e.Flags);
                Wire.WritePosition(w, e.Position);
                w.Write(yaw);
                w.Write(hp);
                w.Write((ushort)Math.Clamp((int)MathF.Round(e.Scale * 100f), 1, ushort.MaxValue));
                peer.Known[e.Id] = new Known
                {
                    X = Wire.Quantize(e.Position.X), Y = Wire.Quantize(e.Position.Y), Z = Wire.Quantize(e.Position.Z),
                    Yaw = yaw, Hp = hp, SentAt = now
                };
                if (ms.Length + Wire.Overhead >= allowance) break;
            }

            if (ms == null && peer.Announce)
            {
                ms = new MemoryStream(8);
                w = new BinaryWriter(ms);
                Wire.WriteHeader(w, EnemyMsg.Spawn, peer.Nonce, _generation);
            }
            if (ms == null) return;
            peer.Announce = false;
            Send(net, to, peer, ms, true);
        }

        private void SendSnapshot(INetTransport net, int to, Peer peer, double now, Vector3? player)
        {
            _candidates.Clear();
            foreach (var pair in peer.Known)
            {
                var k = pair.Value;
                if (k.SentAt == now || !_alive.TryGetValue(pair.Key, out var e)) continue;
                bool changed = k.X != Wire.Quantize(e.Position.X) || k.Y != Wire.Quantize(e.Position.Y)
                    || k.Z != Wire.Quantize(e.Position.Z) || k.Yaw != Wire.QuantizeYaw(e.Yaw) || k.Hp != Wire.QuantizeHp(e.HpRatio);
                if (!changed && now - k.SentAt < RefreshAfter) continue;

                float weight = 1f;
                if (player.HasValue)
                {
                    float d = Vector3.Distance(player.Value, e.Position);
                    weight = d < NearDistance ? 1f : d < MidDistance ? 0.5f : 0.2f;
                }
                k.Priority += weight;
                _candidates.Add((k.Priority, pair.Key));
            }
            if (_candidates.Count == 0) return;
            _candidates.Sort((a, b) => b.priority.CompareTo(a.priority));

            // Entree au pire : delta d'id (3) + position (6) + yaw (1) + hp (1).
            const int EntryMax = 11, EntryTypical = 8, Header = 8;
            int perPacket = (Wire.MaxDatagram - Header) / EntryMax;
            double room = peer.Tokens;
            int count = 0;
            while (count < _candidates.Count)
            {
                double cost = EntryTypical + (count % perPacket == 0 ? Header + Wire.Overhead : 0);
                if (room < cost) break;
                room -= cost;
                count++;
            }
            if (count == 0) return;

            _selected.Clear();
            for (int i = 0; i < count; i++) _selected.Add(_candidates[i].id);
            _selected.Sort();

            uint time = (uint)(long)(now * 1000.0);
            for (int i = 0; i < _selected.Count;)
            {
                using var ms = new MemoryStream(Wire.MaxDatagram);
                using var w = new BinaryWriter(ms);
                Wire.WriteHeader(w, EnemyMsg.Snapshot, peer.Nonce, _generation);
                w.Write(time);
                uint previous = 0;
                for (int n = 0; i < _selected.Count && n < perPacket; i++, n++)
                {
                    uint id = _selected[i];
                    var e = _alive[id];
                    var k = peer.Known[id];
                    byte hp = Wire.QuantizeHp(e.HpRatio);
                    bool withHp = hp != k.Hp || now - k.SentAt >= RefreshAfter;
                    Wire.WriteVar(w, ((ulong)(id - previous) << 1) | (withHp ? 1UL : 0UL));
                    previous = id;
                    k.X = Wire.Quantize(e.Position.X); k.Y = Wire.Quantize(e.Position.Y); k.Z = Wire.Quantize(e.Position.Z);
                    k.Yaw = Wire.QuantizeYaw(e.Yaw);
                    w.Write(k.X); w.Write(k.Y); w.Write(k.Z);
                    w.Write(k.Yaw);
                    if (withHp) w.Write(hp);
                    k.Hp = hp;
                    k.SentAt = now;
                    k.Priority = 0f;
                    SnapshotEntries++;
                }
                Send(net, to, peer, ms, false);
            }
        }
    }
}
