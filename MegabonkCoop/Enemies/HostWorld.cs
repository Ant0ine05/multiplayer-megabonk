using System;
using System.Collections.Generic;
using Assets.Scripts.Actors;
using Assets.Scripts.Actors.Enemies;
using Assets.Scripts.Managers;
using MultiplayerMegabonk.Contracts;
using UnityEngine;
using V3 = System.Numerics.Vector3;

namespace MultiplayerMegabonk.Enemies
{
    /// <summary>Cote hote : lit les ennemis du jeu, applique les degats des clients, touche les fantomes.</summary>
    internal sealed class HostWorld
    {
        private const double HitInterval = 0.5;
        private const float PlayerRadius = 0.7f, ContactHeight = 2.5f;
        private const float KeepAliveRange = 90f;    // l'anneau de spawn du jeu monte a 80 m

        public readonly HostReplicator Replicator = new HostReplicator();
        public readonly SpawnSpread Spawns = new SpawnSpread();
        public readonly HashSet<uint> Killed = new HashSet<uint>();

        /// <summary>Fantomes vivants, rafraichis a chaque image (lus par les patchs de ciblage).</summary>
        public readonly List<PlayerInfo> Remotes = new List<PlayerInfo>(4);
        private Vector3 _local;
        private bool _localAlive;

        private readonly List<EnemySample> _samples = new List<EnemySample>(512);
        private readonly List<(float radius, float damage)> _contact = new List<(float, float)>(512);
        private readonly Dictionary<int, double> _lastHit = new Dictionary<int, double>();
        private double _nextTick;

        public int Alive => _samples.Count;
        public long DamageApplied { get; private set; }
        public long HitsSent { get; private set; }

        public void NewWorld()
        {
            Replicator.NewWorld();
            Spawns.Reset();
            Killed.Clear();
            _samples.Clear();
            _lastHit.Clear();
        }

        public void Clear()
        {
            Replicator.Clear();
            Spawns.Reset();
            Killed.Clear();
            Remotes.Clear();
            _samples.Clear();
            _lastHit.Clear();
            _nextTick = 0;
        }

        public void RefreshPlayers()
        {
            Remotes.Clear();
            _localAlive = false;
            var registry = Coop.Players;
            if (registry == null) return;
            foreach (var p in registry.All)
            {
                if (p.IsLocal) { _local = p.Position; _localAlive = !p.IsDead; }
                else if (!p.IsDead) Remotes.Add(p);
            }
        }

        /// <summary>Position a viser pour un ennemi situe en 'from' : celle d'un fantome s'il est le plus proche.</summary>
        public bool TryGetRemoteTarget(Vector3 from, out Vector3 target)
        {
            target = default;
            float best = _localAlive ? (_local - from).sqrMagnitude : float.MaxValue;
            bool found = false;
            foreach (var p in Remotes)
            {
                float d = (p.Position - from).sqrMagnitude;
                if (d < best) { best = d; target = p.Position; found = true; }
            }
            return found;
        }

        /// <summary>Facteur de quantite ; 1 sans joueur distant.</summary>
        public float SpawnFactor => SpawnRules.Factor(Spawns.PerPlayer, Remotes.Count);

        public bool PlaceSpawn(out Vector3 position)
            => Spawns.TryPlaceRemote(Coop.Session.LocalPlayerId, _local, _localAlive, Remotes, out position);

        public bool HasRemoteNear(Vector3 from)
        {
            foreach (var p in Remotes)
                if ((p.Position - from).sqrMagnitude < KeepAliveRange * KeepAliveRange) return true;
            return false;
        }

        public void Tick(double now, INetTransport net, EnemyManager manager)
        {
            if (now < _nextTick) return;
            _nextTick = Math.Max(_nextTick + HostReplicator.TickInterval, now);
            if (Replicator.PeerCount == 0) return;

            Gather(manager);
            Replicator.Tick(now, net, _samples, Killed, PlayerPosition);
            Contacts(now, net);
        }

        private void Gather(EnemyManager manager)
        {
            _samples.Clear();
            _contact.Clear();
            var values = manager.enemies.Values.GetEnumerator();
            while (values.MoveNext())
            {
                var enemy = values.Current;
                if (enemy == null) continue;
                uint id = enemy.id;
                if (enemy.IsDead()) { Killed.Add(id); continue; }
                var data = enemy.enemyData;
                if (data == null) continue;

                var transform = enemy.transform;
                var p = transform.position;
                float scale = transform.localScale.x;
                float max = enemy.maxHp;
                _samples.Add(new EnemySample
                {
                    Id = id,
                    Type = (byte)data.enemyName,
                    Flags = (int)enemy.enemyFlag,
                    Position = new V3(p.x, p.y, p.z),
                    Yaw = transform.eulerAngles.y,
                    HpRatio = max > 0 ? Mathf.Clamp01(enemy.hp / max) : 1f,
                    Scale = scale
                });
                _contact.Add((data.colliderRadius * scale, Remotes.Count > 0 ? data.GetDamage() : 0f));
            }
        }

        private V3? PlayerPosition(int id)
        {
            foreach (var p in Remotes)
                if (p.PlayerId == id) return new V3(p.Position.x, p.Position.y, p.Position.z);
            return null;
        }

        // Les fantomes n'ont pas de collider : l'hote detecte le contact et previent le client,
        // qui applique les degats avec sa propre armure / esquive / invulnerabilite.
        private void Contacts(double now, INetTransport net)
        {
            if (Time.timeScale <= 0f) return;
            foreach (var player in Remotes)
            {
                if (_lastHit.TryGetValue(player.PlayerId, out var last) && now - last < HitInterval) continue;
                var at = new V3(player.Position.x, player.Position.y, player.Position.z);
                float worst = 0f;
                var direction = V3.Zero;
                for (int i = 0; i < _samples.Count; i++)
                {
                    var d = at - _samples[i].Position;
                    if (Math.Abs(d.Y) > ContactHeight) continue;
                    float reach = _contact[i].radius + PlayerRadius;
                    if (d.X * d.X + d.Z * d.Z > reach * reach || _contact[i].damage <= worst) continue;
                    worst = _contact[i].damage;
                    direction = new V3(d.X, 0f, d.Z);
                }
                if (worst <= 0f) continue;
                if (direction.LengthSquared() > 1e-4f) direction = V3.Normalize(direction);
                Replicator.SendHit(net, player.PlayerId, worst, direction);
                _lastHit[player.PlayerId] = now;
                HitsSent++;
            }
        }

        public void ApplyDamage(EnemyManager manager, uint id, float amount)
        {
            if (!manager.enemies.ContainsKey(id)) return;
            var enemy = manager.enemies[id];
            if (enemy == null || enemy.IsDead()) return;
            var container = new DamageContainer(1f, "coop");
            container.damage = amount;
            container.enemy = enemy;
            enemy.Damage(container);
            DamageApplied++;
        }
    }
}
