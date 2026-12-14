using System;
using System.Collections.Generic;
using Actors.Enemies;
using Assets.Scripts.Actors;
using Assets.Scripts.Actors.Enemies;
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Game.Combat;
using Assets.Scripts.Managers;
using UnityEngine;
using Enemy = Assets.Scripts.Actors.Enemies.Enemy;

namespace MultiplayerMegabonk.Enemies
{
    /// <summary>Cote client : fait correspondre les ennemis du jeu a l'etat voulu par l'hote (ClientMirror).</summary>
    internal sealed class ClientWorld
    {
        private const int SpawnsPerFrame = 15;
        private const double RetryDelay = 1.0, SweepInterval = 0.5, DeathDuration = 4.0, FlashDuration = 0.1;

        private sealed class Puppet
        {
            public Enemy Enemy;
            public uint LocalId;
            public int Tick;
        }

        public readonly ClientMirror Mirror = new ClientMirror();
        private readonly Dictionary<uint, Puppet> _puppets = new Dictionary<uint, Puppet>();   // par id hote
        private readonly Dictionary<uint, uint> _hostIds = new Dictionary<uint, uint>();        // id local -> id hote
        private readonly Dictionary<uint, double> _retryAt = new Dictionary<uint, double>();
        private readonly List<Rigidbody> _frozen = new List<Rigidbody>();
        private readonly List<Enemy> _strays = new List<Enemy>();
        private readonly Dictionary<uint, double> _dying = new Dictionary<uint, double>();     // id local -> fin de l'animation
        private readonly Dictionary<uint, (Enemy enemy, double until)> _flashing = new Dictionary<uint, (Enemy, double)>();
        private readonly List<uint> _flashed = new List<uint>();
        private double _nextSweep, _nextError;

        /// <summary>Vrai pendant nos propres appels au jeu : les patchs client laissent passer.</summary>
        public bool Applying { get; private set; }
        public int Puppets => _puppets.Count;
        public long DamageReported { get; private set; }
        public long HitsTaken { get; private set; }
        public long Failures { get; private set; }
        public int Animating { get; private set; }
        public int Animated { get; private set; }

        /// <summary>La scene a change : les objets sont deja detruits, on ne garde que la demande d'etat.</summary>
        public void NewWorld()
        {
            _puppets.Clear();
            _hostIds.Clear();
            _retryAt.Clear();
            _frozen.Clear();
            _dying.Clear();
            _flashing.Clear();
            Animating = Animated = 0;
            Mirror.NewWorld();
            Mirror.Removed.Clear();
        }

        /// <summary>Fin de coop : rend la physique aux objets recycles par le jeu.</summary>
        public void Restore()
        {
            foreach (var body in _frozen)
                if (body != null) body.isKinematic = false;
            try { EndFlashes(double.MaxValue); }
            catch (Exception e) { Report("materiau", e); }
            NewWorld();
        }

        public void Reconcile(double now, EnemyManager manager)
        {
            foreach (var (id, killed) in Mirror.Removed)
            {
                if (_puppets.TryGetValue(id, out var puppet)) Remove(id, puppet, manager, killed);
                _retryAt.Remove(id);
            }
            Mirror.Removed.Clear();

            int budget = SpawnsPerFrame;
            double time = Mirror.RenderTime(now);
            foreach (var pair in Mirror.Enemies)
            {
                if (_puppets.TryGetValue(pair.Key, out var puppet))
                {
                    if (Valid(puppet)) continue;
                    _hostIds.Remove(puppet.LocalId);     // recycle par le jeu : on le recree plus tard
                    _puppets.Remove(pair.Key);
                    _retryAt[pair.Key] = now + RetryDelay;
                    continue;
                }
                if (budget <= 0 || (_retryAt.TryGetValue(pair.Key, out var at) && now < at)) continue;
                budget--;
                if (!Spawn(manager, pair.Value, time)) { _retryAt[pair.Key] = now + RetryDelay; Failures++; }
            }

            if (now >= _nextSweep)
            {
                _nextSweep = now + SweepInterval;
                Sweep(manager);
                CountAnimation();
            }
            EndFlashes(Time.unscaledTimeAsDouble);
            ApplyHits();
        }

        public void Move(double now)
        {
            double time = Mirror.RenderTime(now);
            foreach (var pair in _puppets)
            {
                if (!Mirror.Enemies.TryGetValue(pair.Key, out var state) || !Valid(pair.Value)) continue;
                state.Sample(time, out var p, out var yaw);
                var transform = pair.Value.Enemy.transform;
                transform.position = new Vector3(p.X, p.Y, p.Z);
                transform.eulerAngles = new Vector3(0f, yaw, 0f);
            }
        }

        /// <summary>Le joueur local a touche un ennemi : on le signale, l'hote decide.</summary>
        public void ReportDamage(Enemy enemy, float amount)
        {
            if (!_hostIds.TryGetValue(enemy.id, out var hostId)) return;
            Mirror.AddDamage(hostId, amount);
            DamageReported++;
            enemy.MakeWhite();
            _flashing[enemy.id] = (enemy, Time.unscaledTimeAsDouble + FlashDuration);
        }

        // Flash blanc : dans le jeu, c'est Enemy.MyFixedUpdate qui remet le materiau, or il est bloque chez le client.
        private void EndFlashes(double now)
        {
            if (_flashing.Count == 0) return;
            _flashed.Clear();
            foreach (var pair in _flashing)
                if (now >= pair.Value.until) _flashed.Add(pair.Key);
            foreach (var id in _flashed)
            {
                var enemy = _flashing[id].enemy;
                _flashing.Remove(id);
                // recycle entre-temps : InitEnemy a deja remis le bon materiau
                if (enemy != null && enemy.id == id) enemy.ResetMaterial();
            }
        }

        // Les ennemis s'animent seuls (AnimatedMesh.Update). Aucun etat ne les fige chez le client : on les relance.
        private void KeepAnimating(Enemy enemy)
        {
            var mesh = enemy.animatedMesh;
            if (mesh == null) return;
            if (!mesh.enabled) mesh.enabled = true;
            if (mesh.paused) mesh.paused = false;
        }

        /// <summary>Compteur de debug : combien d'ennemis affiches ont change d'image depuis le dernier releve.</summary>
        private void CountAnimation()
        {
            int advancing = 0, total = 0;
            foreach (var puppet in _puppets.Values)
            {
                if (!Valid(puppet)) continue;
                var mesh = puppet.Enemy.animatedMesh;
                if (mesh == null) continue;
                total++;
                int tick = mesh.Tick;
                if (tick != puppet.Tick) advancing++;
                puppet.Tick = tick;
                KeepAnimating(puppet.Enemy);
            }
            Animating = advancing;
            Animated = total;
        }

        private static bool Valid(Puppet puppet)
            => puppet.Enemy != null && puppet.Enemy.gameObject.activeInHierarchy && puppet.Enemy.id == puppet.LocalId;

        private bool Spawn(EnemyManager manager, ClientMirror.Enemy state, double time)
        {
            try
            {
                var data = DataManager.Instance != null ? DataManager.Instance.GetEnemyData((EEnemy)state.Type) : null;
                if (data == null) return false;
                state.Sample(time, out var p, out _);

                Enemy enemy;
                Applying = true;
                try { enemy = manager.SpawnEnemy(data, new Vector3(p.X, p.Y, p.Z), 0, true, (EEnemyFlag)state.Flags, false, 1f); }
                finally { Applying = false; }
                if (enemy == null) return false;

                _puppets[state.Id] = new Puppet { Enemy = enemy, LocalId = enemy.id };
                _hostIds[enemy.id] = state.Id;
                enemy.DisableSpecialAttacks();
                KeepAnimating(enemy);
                enemy.transform.localScale = Vector3.one * state.Scale;
                var body = enemy.rb;
                if (body != null)
                {
                    body.interpolation = RigidbodyInterpolation.None;
                    body.isKinematic = true;
                    _frozen.Add(body);
                }
                return true;
            }
            catch (Exception e) { Report("apparition", e); return false; }
        }

        private void Remove(uint hostId, Puppet puppet, EnemyManager manager, bool killed)
        {
            _puppets.Remove(hostId);
            _hostIds.Remove(puppet.LocalId);
            try
            {
                if (!Valid(puppet)) return;
                Applying = true;
                if (killed)
                {
                    _dying[puppet.LocalId] = Time.unscaledTimeAsDouble + DeathDuration;
                    puppet.Enemy.EnemyDied();      // animation et effets de mort du jeu
                }
                else Release(manager, puppet.Enemy);
            }
            catch (Exception e) { Report("retrait", e); }
            finally { Applying = false; }
        }

        private static void Release(EnemyManager manager, Enemy enemy)
        {
            manager.RemoveEnemy(enemy);
            if (enemy.gameObject.activeSelf) enemy.ReleaseToPool();
        }

        // Tout ennemi que l'hote n'a pas demande (spawn passe a travers les patchs) est retire : pas de doublon.
        private void Sweep(EnemyManager manager)
        {
            try
            {
                _strays.Clear();
                var values = manager.enemies.Values.GetEnumerator();
                while (values.MoveNext())
                {
                    var enemy = values.Current;
                    if (enemy == null || _hostIds.ContainsKey(enemy.id) || enemy.IsDead()) continue;
                    if (_dying.TryGetValue(enemy.id, out var until) && Time.unscaledTimeAsDouble < until) continue;
                    _strays.Add(enemy);
                }
                Applying = true;
                foreach (var enemy in _strays) Release(manager, enemy);
            }
            catch (Exception e) { Report("balayage", e); }
            finally { Applying = false; }
        }

        private void ApplyHits()
        {
            if (Mirror.Hits.Count == 0) return;
            try
            {
                var player = MyPlayer.Instance;
                var health = player != null && player.inventory != null ? player.inventory.playerHealth : null;
                if (health == null || player.IsDead()) return;
                foreach (var (damage, d) in Mirror.Hits)
                {
                    health.DamagePlayerExternal(damage, 0f, new Vector3(d.X, d.Y, d.Z), false, "coop",
                        DcFlags.None, EDamageEffect.None, null);
                    HitsTaken++;
                }
            }
            catch (Exception e) { Report("degats recus", e); }
            finally { Mirror.Hits.Clear(); }
        }

        private void Report(string what, Exception e)
        {
            double now = Time.unscaledTimeAsDouble;
            if (now < _nextError) return;
            _nextError = now + 5;
            Plugin.Log.LogError($"[ENEMY] {what} : {e}");
        }
    }
}
