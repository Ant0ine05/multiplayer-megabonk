using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Assets.Scripts.Managers;
using MultiplayerMegabonk.Contracts;
using UnityEngine;

namespace MultiplayerMegabonk.Enemies
{
    /// <summary>Orchestration (hors des types injectes dans IL2CPP) : transport, changements de scene, compteurs.</summary>
    internal sealed class EnemySync
    {
        private const double LogInterval = 5.0;

        public readonly HostWorld Host = new HostWorld();
        public readonly ClientWorld Client = new ClientWorld();

        private readonly Queue<(int from, byte[] data)> _inbox = new Queue<(int, byte[])>();
        private INetTransport _net;
        private bool _isHost;
        private int _world;                 // instance d'EnemyManager, 0 hors run
        private double _nextRate, _nextLog, _nextError;
        private long _lastSent, _lastReceived, _sentRate, _receivedRate;

        /// <summary>Test solo : un client simule recoit les vrais ennemis, pour mesurer le debit.</summary>
        public bool SimulateClient;
        private FakeLink _fake;
        private ClientMirror _fakeMirror;

        public bool Visible;

        private static double Now => Time.unscaledTimeAsDouble;

        public void Update()
        {
            try
            {
                // scrutation plutot que Coop.Net.OnStateChanged : la session (S4) ne devient active qu'apres lui
                EnemyPatches.SetRole(Coop.IsClient ? EnemyRole.Client : Coop.IsHost ? EnemyRole.Host : EnemyRole.None);
                Bind();
                if (_net == null) return;
                var manager = EnemyManager.Instance;
                int world = manager != null ? manager.GetInstanceID() : 0;
                if (world != _world)
                {
                    _world = world;
                    if (_isHost) Host.NewWorld();
                    else Client.NewWorld();
                }

                double now = Now;
                if (_fake != null) UpdateSimulation(now);
                if (_isHost) UpdateHost(now, manager);
                else if (manager != null)
                {
                    Client.Mirror.Flush(now, _net);
                    Client.Reconcile(now, manager);
                }
                Count(now);
            }
            catch (Exception e) { Report(e); }
        }

        public void LateUpdate()
        {
            if (_net == null || _isHost || _world == 0) return;
            try { Client.Move(Now); }
            catch (Exception e) { Report(e); }
        }

        private void UpdateHost(double now, EnemyManager manager)
        {
            Host.RefreshPlayers();
            while (_inbox.Count > 0)
            {
                var (from, data) = _inbox.Dequeue();
                if (data.Length == 2 && data[0] == (byte)EnemyMsg.Ready) Host.Replicator.OnReady(from, data[1]);
                else if (manager != null && DamageReader.TryRead(new ArraySegment<byte>(data), out var nonce, out var generation, out var hits)
                         && Host.Replicator.Accepts(from, nonce, generation))
                    foreach (var (id, amount) in hits) Host.ApplyDamage(manager, id, amount);
            }
            if (manager != null) Host.Tick(now, _net, manager);
        }

        // Le client simule n'a pas d'objets de jeu : il ne fait que decoder et compter.
        private void UpdateSimulation(double now)
        {
            _fake.Advance(now);
            if (_world != 0) _fakeMirror.Flush(now, _fake.Client);
            _fakeMirror.Removed.Clear();
            _fakeMirror.Hits.Clear();
        }

        private void Bind()
        {
            INetTransport net = null;
            bool host = false;
            if (Coop.Active)
            {
                net = Coop.Session.Net;
                host = Coop.Session.IsHost;
            }
            else if (SimulateClient)
            {
                if (_fake == null)
                {
                    _fake = new FakeLink(0.1, 0.03, 0.05);
                    _fakeMirror = new ClientMirror();
                    _fakeMirror.NewWorld();
                    _fake.Client.OnMessage += (from, channel, data) => _fakeMirror.Receive(Now, data);
                }
                net = _fake.Host;
                host = true;
            }
            if (ReferenceEquals(net, _net) && host == _isHost) return;

            if (_net != null)
            {
                _net.OnMessage -= Receive;
                _net.OnPlayerLeft -= Left;
                if (!_isHost) Client.Restore();
                if (_fake != null && ReferenceEquals(_net, _fake.Host)) { _fake = null; _fakeMirror = null; }
            }
            _inbox.Clear();
            Host.Clear();
            _net = net;
            _isHost = host;
            _world = 0;
            _lastSent = _lastReceived = _sentRate = _receivedRate = 0;
            if (_net == null) return;
            if (!_isHost) Client.NewWorld();
            _net.OnMessage += Receive;
            _net.OnPlayerLeft += Left;
        }

        private void Receive(int from, byte channel, ArraySegment<byte> data)
        {
            if (channel != Channels.Enemies) return;
            if (_isHost) _inbox.Enqueue((from, data.ToArray()));
            else if (from == 0 && !Client.Mirror.Receive(Now, data)) Plugin.Log.LogWarning("[ENEMY] message illisible");
        }

        private void Left(int id) => Host.Replicator.RemovePeer(id);

        // ---- compteurs ----

        private void Count(double now)
        {
            if (now < _nextRate) return;
            _nextRate = now + 1;
            long sent = Host.Replicator.BytesSent, received = Client.Mirror.BytesReceived;
            _sentRate = Math.Max(0, sent - _lastSent);
            _receivedRate = Math.Max(0, received - _lastReceived);
            _lastSent = sent;
            _lastReceived = received;

            if (now < _nextLog || _world == 0) return;
            _nextLog = now + LogInterval;
            Plugin.Log.LogInfo($"[ENEMY] {Describe().Replace("\n", " | ")}");
        }

        public string Describe()
        {
            if (_net == null) return "ennemis : hors coop";
            if (_isHost)
            {
                int peers = Host.Replicator.PeerCount;
                string text = $"ennemis : hote{(_fake != null ? " (client simule)" : "")}, {Host.Alive} vivants, {peers} client(s)\n"
                    + $"envoi : {_sentRate / 1000f:0.0} Ko/s au total, {_sentRate / 1000f / Math.Max(1, peers):0.0} par client\n"
                    + $"maj envoyees : {Host.Replicator.SnapshotEntries}\n"
                    + $"degats clients appliques : {Host.DamageApplied}, coups envoyes : {Host.HitsSent}\n"
                    + Host.Spawns.Describe(Host.Remotes.Count);
                if (_fakeMirror != null) text += $"\nclient simule : {_fakeMirror.Enemies.Count} ennemis";
                return text;
            }
            return $"ennemis : client{(Client.Mirror.Synced ? "" : " (en attente de l'hote)")}, {Client.Mirror.Enemies.Count} chez l'hote, {Client.Puppets} affiches\n"
                + $"recu : {_receivedRate / 1000f:0.0} Ko/s\n"
                + $"maj recues : {Client.Mirror.SnapshotEntries}, apparitions ratees : {Client.Failures}\n"
                + $"degats signales : {Client.DamageReported}, coups recus : {Client.HitsTaken}\n"
                + $"animation : {Client.Animating}/{Client.Animated} changent d'image";
        }

        private void Report(Exception e)
        {
            if (Now < _nextError) return;
            _nextError = Now + 5;
            Plugin.Log.LogError($"[ENEMY] {e}");
        }
    }

    /// <summary>Boucle et panneau de compteurs. Touche Fin : afficher / masquer (Win32, comme S4).</summary>
    public class EnemySyncBehaviour : MonoBehaviour
    {
        private const int End = 0x23;
        private bool _down;

        public EnemySyncBehaviour(IntPtr ptr) : base(ptr) { }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        private void Update()
        {
            var sync = EnemiesModule.Sync;
            if (sync == null) return;
            bool now = Application.isFocused && (GetAsyncKeyState(End) & 0x8000) != 0;
            if (now && !_down) sync.Visible = !sync.Visible;
            _down = now;
            sync.Update();
        }

        private void LateUpdate() => EnemiesModule.Sync?.LateUpdate();

        private void OnGUI()
        {
            var sync = EnemiesModule.Sync;
            if (sync == null || !sync.Visible) return;
            var area = new Rect(Screen.width - 450, 10, 440, 150);
            GUI.Box(area, "");
            GUI.Label(new Rect(area.x + 8, area.y + 4, area.width - 16, area.height - 8), sync.Describe());
        }
    }
}
