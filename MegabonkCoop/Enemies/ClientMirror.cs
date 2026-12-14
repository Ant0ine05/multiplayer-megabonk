using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using MultiplayerMegabonk.Contracts;

namespace MultiplayerMegabonk.Enemies
{
    /// <summary>
    /// Cote client : l'etat "voulu" des ennemis d'apres l'hote, avec interpolation. Le jeu (ClientWorld)
    /// reconcilie ensuite ses objets avec cet etat. Aucun type Unity ici.
    /// </summary>
    internal sealed class ClientMirror
    {
        public const double InterpDelay = 0.2;      // ~2,4 ticks : absorbe une perte et la gigue
        private const double HoldGap = 0.25;
        private const float TeleportDistance = 15f;
        private const double ReadyRetry = 1.0;

        internal struct Pose { public double Time; public Vector3 Position; public float Yaw; }

        internal sealed class Enemy
        {
            public uint Id;
            public byte Type;
            public int Flags;
            public float Scale, HpRatio;
            private readonly List<Pose> _poses = new List<Pose>(8);

            public void Add(double time, Vector3 position, float yaw)
            {
                if (_poses.Count > 0)
                {
                    var last = _poses[_poses.Count - 1];
                    if (time <= last.Time) return;    // paquet en retard
                    // apres un silence (ennemi immobile ou peu prioritaire), on reste sur place puis on bouge
                    if (time - last.Time > HoldGap)
                        _poses.Add(new Pose { Time = time - HostReplicator.TickInterval, Position = last.Position, Yaw = last.Yaw });
                }
                _poses.Add(new Pose { Time = time, Position = position, Yaw = yaw });
                while (_poses.Count > 8) _poses.RemoveAt(0);
            }

            public void Sample(double hostTime, out Vector3 position, out float yaw)
            {
                while (_poses.Count > 2 && _poses[1].Time <= hostTime) _poses.RemoveAt(0);
                var a = _poses[0];
                var b = _poses.Count > 1 ? _poses[1] : a;
                double span = b.Time - a.Time;
                float k = span > 1e-6 ? (float)Math.Clamp((hostTime - a.Time) / span, 0.0, 1.0) : 1f;
                if (Vector3.Distance(a.Position, b.Position) > TeleportDistance) k = k < 1f ? 0f : 1f;
                position = Vector3.Lerp(a.Position, b.Position, k);
                float turn = ((b.Yaw - a.Yaw) % 360f + 540f) % 360f - 180f;
                yaw = a.Yaw + turn * k;
            }
        }

        public readonly Dictionary<uint, Enemy> Enemies = new Dictionary<uint, Enemy>();
        /// <summary>Retraits pas encore appliques par le jeu (id, tue).</summary>
        public readonly List<(uint id, bool killed)> Removed = new List<(uint, bool)>();
        /// <summary>Coups recus de l'hote, pas encore appliques au joueur local.</summary>
        public readonly List<(float damage, Vector3 direction)> Hits = new List<(float, Vector3)>();

        private readonly Dictionary<uint, float> _damage = new Dictionary<uint, float>();
        private byte _nonce;
        private int _generation = -1;          // -1 : pas encore d'annonce de l'hote
        private double _nextReady;
        private double _offset = double.MaxValue;

        public bool Synced => _generation >= 0;
        public long BytesReceived { get; private set; }
        public long SnapshotEntries { get; private set; }

        /// <summary>Le monde local vient d'etre (re)charge : on oublie tout et on redemande.</summary>
        public void NewWorld()
        {
            Forget();
            _nonce++;
            _generation = -1;
            _nextReady = 0;
        }

        private void Forget()
        {
            foreach (var id in Enemies.Keys) Removed.Add((id, false));
            Enemies.Clear();
            Hits.Clear();
            _damage.Clear();
            _offset = double.MaxValue;
        }

        public void AddDamage(uint id, float amount)
        {
            if (!Enemies.ContainsKey(id) || !(amount > 0) || !float.IsFinite(amount)) return;
            _damage.TryGetValue(id, out var sum);
            _damage[id] = sum + amount;
        }

        /// <summary>Envois periodiques : demande d'etat tant que l'hote n'a pas repondu, degats groupes.</summary>
        public void Flush(double now, INetTransport net)
        {
            if (!net.IsConnected) return;
            if (!Synced)
            {
                if (now < _nextReady) return;
                _nextReady = now + ReadyRetry;
                net.Send(0, Channels.Enemies, new[] { (byte)EnemyMsg.Ready, _nonce }, true);
                return;
            }
            if (_damage.Count == 0) return;
            using var ms = new MemoryStream(Wire.MaxDatagram);
            using var w = new BinaryWriter(ms);
            Wire.WriteHeader(w, EnemyMsg.Damage, _nonce, (ushort)_generation);
            var sent = new List<uint>();
            foreach (var pair in _damage)
            {
                // 256 : limite lue par l'hote ; le reste partira au prochain envoi
                if (ms.Length + 9 > Wire.MaxDatagram || sent.Count == 256) break;
                Wire.WriteVar(w, pair.Key);
                w.Write(pair.Value);
                sent.Add(pair.Key);
            }
            foreach (var id in sent) _damage.Remove(id);
            net.Send(0, Channels.Enemies, ms.ToArray(), true);
        }

        /// <summary>Message hote -> client. false s'il est mal forme.</summary>
        public bool Receive(double now, ArraySegment<byte> data)
        {
            if (data.Array == null || data.Count < 4) return false;
            BytesReceived += data.Count + Wire.Overhead;
            try
            {
                using var ms = new MemoryStream(data.Array, data.Offset, data.Count, false);
                using var r = new BinaryReader(ms);
                var type = (EnemyMsg)r.ReadByte();
                byte nonce = r.ReadByte();
                ushort generation = r.ReadUInt16();
                if (nonce != _nonce) return true;        // reponse a un monde precedent

                if (generation != _generation)
                {
                    // seul un message fiable (ordonne) peut changer de monde
                    if (type != EnemyMsg.Spawn) return true;
                    if (_generation >= 0 && (short)(generation - _generation) < 0) return true;
                    Forget();
                    _generation = generation;
                }

                switch (type)
                {
                    case EnemyMsg.Spawn: ReadSpawns(r, ms); break;
                    case EnemyMsg.Despawn:
                        while (ms.Position < ms.Length)
                        {
                            uint id = (uint)Wire.ReadVar(r);
                            bool killed = r.ReadBoolean();
                            if (Enemies.Remove(id)) Removed.Add((id, killed));
                            _damage.Remove(id);
                        }
                        break;
                    case EnemyMsg.Snapshot: ReadSnapshot(now, r, ms); break;
                    case EnemyMsg.Hit:
                        float damage = r.ReadSingle();
                        var direction = new Vector3(r.ReadSingle(), 0f, r.ReadSingle());
                        if (damage > 0 && float.IsFinite(damage)) Hits.Add((damage, direction));
                        break;
                    default: return false;
                }
                return true;
            }
            catch (Exception e) when (e is IOException || e is FormatException)
            {
                return false;
            }
        }

        private void ReadSpawns(BinaryReader r, MemoryStream ms)
        {
            while (ms.Position < ms.Length)
            {
                var enemy = new Enemy { Id = (uint)Wire.ReadVar(r), Type = r.ReadByte(), Flags = (int)Wire.ReadVar(r) };
                var position = Wire.ReadPosition(r);
                float yaw = Wire.Yaw(r.ReadByte());
                enemy.HpRatio = r.ReadByte() / 255f;
                enemy.Scale = r.ReadUInt16() / 100f;
                // pose "tres ancienne" : affichee telle quelle jusqu'au premier snapshot
                enemy.Add(double.MinValue, position, yaw);
                Enemies[enemy.Id] = enemy;
            }
        }

        private void ReadSnapshot(double now, BinaryReader r, MemoryStream ms)
        {
            double time = r.ReadUInt32() / 1000.0;
            // ecart d'horloge : on garde le paquet le plus rapide, avec une derive lente
            double sample = now - time;
            if (sample < _offset || sample - _offset > 2.0) _offset = sample;
            else _offset += (sample - _offset) * 0.01;

            uint id = 0;
            while (ms.Position < ms.Length)
            {
                ulong key = Wire.ReadVar(r);
                id += (uint)(key >> 1);
                var position = Wire.ReadPosition(r);
                float yaw = Wire.Yaw(r.ReadByte());
                float? hp = (key & 1) != 0 ? r.ReadByte() / 255f : null;
                if (!Enemies.TryGetValue(id, out var enemy)) continue;    // pas encore apparu ou deja retire
                enemy.Add(time, position, yaw);
                if (hp.HasValue) enemy.HpRatio = hp.Value;
                SnapshotEntries++;
            }
        }

        /// <summary>Instant de l'hote a afficher maintenant.</summary>
        public double RenderTime(double now) => _offset == double.MaxValue ? 0 : now - _offset - InterpDelay;
    }
}
