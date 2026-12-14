using System;
using System.Collections.Generic;
using System.Diagnostics;
using MultiplayerMegabonk.Contracts;

namespace MultiplayerMegabonk.Net
{
    /// <summary>
    /// INetTransport en etoile au-dessus d'un ILink : l'hote attribue les ids et relaie entre clients.
    /// Aucune dependance a Unity ni au jeu. Tout se passe sur le thread qui appelle Poll().
    /// L'instance survit aux sessions : on peut s'abonner aux evenements une fois pour toutes.
    /// </summary>
    public sealed class NetCore : INetTransport
    {
        public const byte ProtocolVersion = 1;
        public const int MaxPayload = 60000;
        const int TimeoutMs = 15000, HeartbeatMs = 1000, ToAll = 255;
        const byte Hello = 1, Welcome = 2, PeerJoined = 3, PeerLeft = 4, Data = 5, Bye = 6, Heartbeat = 7, Reject = 8, Ping = 9, Pong = 10;
        const int DataHeader = 5; // type, from, to, channel, reliable

        readonly Action<string> _log;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        readonly List<int> _ids = new List<int>();
        // hote : les clients connectes
        readonly Dictionary<ulong, int> _peerIds = new Dictionary<ulong, int>();
        // hote : un par client ; client : uniquement l'hote
        readonly Dictionary<ulong, long> _lastSeen = new Dictionary<ulong, long>();

        // aller-retour mesure par pair, en ms
        readonly Dictionary<ulong, int> _rtt = new Dictionary<ulong, int>();

        ILink _link;
        ulong _hostPeer;
        long _lastPoll, _lastBeat;

        public int MaxPlayers = 4;
        public bool IsRunning => _link != null;
        public bool IsHost { get; private set; }
        public bool IsConnected => _link != null && LocalPlayerId >= 0;
        /// <summary>-1 tant qu'un client n'est pas accepte.</summary>
        public int LocalPlayerId { get; private set; } = -1;
        public IReadOnlyList<int> PlayerIds => _ids;
        /// <summary>Derniere erreur lisible (affichee au joueur), null si aucune.</summary>
        public string Error { get; private set; }
        public void ClearError() => Error = null;

        /// <summary>Ping en ms, -1 si inconnu. Un client ne mesure que l'hote.</summary>
        public int PingMs(int playerId)
        {
            if (!IsConnected || playerId == LocalPlayerId) return -1;
            if (!IsHost) return playerId == 0 && _rtt.TryGetValue(_hostPeer, out int toHost) ? toHost : -1;
            foreach (var kv in _peerIds)
                if (kv.Value == playerId) return _rtt.TryGetValue(kv.Key, out int ms) ? ms : -1;
            return -1;
        }

        public event Action<int, byte, ArraySegment<byte>> OnMessage;
        public event Action<int> OnPlayerJoined;
        public event Action<int> OnPlayerLeft;

        public NetCore(Action<string> log) { _log = log; }

        public void StartHost(ILink link)
        {
            Stop();
            Error = null;
            _link = link;
            IsHost = true;
            LocalPlayerId = 0;
            _ids.Add(0);
            _lastPoll = _clock.ElapsedMilliseconds;
            _log("hote pret (joueur 0)");
        }

        public void StartClient(ILink link, ulong hostPeer)
        {
            Stop();
            Error = null;
            _link = link;
            IsHost = false;
            _hostPeer = hostPeer;
            _lastPoll = _clock.ElapsedMilliseconds;
            _lastSeen[hostPeer] = _lastPoll;
            link.Send(hostPeer, new[] { Hello, ProtocolVersion }, true);
            _log("connexion a l'hote...");
        }

        public void Stop()
        {
            var link = _link;
            if (link == null) return;
            var targets = IsHost ? new List<ulong>(_peerIds.Keys) : new List<ulong> { _hostPeer };
            foreach (var peer in targets)
                for (int i = 0; i < 3; i++) link.Send(peer, new[] { Bye }, false);

            var left = new List<int>(_ids);
            left.Remove(LocalPlayerId);
            _link = null;
            _ids.Clear();
            _peerIds.Clear();
            _lastSeen.Clear();
            _rtt.Clear();
            LocalPlayerId = -1;
            IsHost = false;
            link.Close();
            foreach (var id in left) Raise(OnPlayerLeft, id);
            _log("session reseau fermee");
        }

        public void Poll()
        {
            var link = _link;
            if (link == null) return;
            long now = _clock.ElapsedMilliseconds;
            // Apres un gel (chargement de map), on laisse une chance aux pairs avant de les expirer.
            if (now - _lastPoll > 2000)
                foreach (var p in new List<ulong>(_lastSeen.Keys)) _lastSeen[p] = now;
            _lastPoll = now;

            link.Poll(OnPacket);
            if (_link != link) return;

            if (now - _lastBeat >= HeartbeatMs)
            {
                _lastBeat = now;
                if (IsHost) foreach (var p in _peerIds.Keys) Beat(link, p);
                else if (IsConnected) Beat(link, _hostPeer);
            }

            foreach (var kv in new List<KeyValuePair<ulong, long>>(_lastSeen))
            {
                if (now - kv.Value <= TimeoutMs) continue;
                _log(IsConnected ? "pair expire (plus de reponse)" : "connexion impossible (delai depasse)");
                if (!IsHost) Error = IsConnected ? "Connexion perdue avec l'hôte." : "Hôte injoignable : vérifie l'adresse, le port et que la partie est hébergée.";
                else if (_peerIds.TryGetValue(kv.Key, out int lost)) Error = $"Joueur {lost + 1} ne répond plus : déconnecté.";
                PeerGone(kv.Key);
                if (_link != link) return;
            }
        }

        /// <summary>Signale la perte d'un pair (Bye, delai, depart du lobby Steam).</summary>
        public void PeerGone(ulong peer)
        {
            if (_link == null) return;
            if (!IsHost)
            {
                if (peer != _hostPeer) return;
                Error ??= "Connexion perdue avec l'hôte.";
                Stop();
                return;
            }
            _lastSeen.Remove(peer);
            if (!_peerIds.TryGetValue(peer, out int id)) return;
            _peerIds.Remove(peer);
            _rtt.Remove(peer);
            _ids.Remove(id);
            _link.Drop(peer);
            foreach (var p in _peerIds.Keys) _link.Send(p, new[] { PeerLeft, (byte)id }, true);
            _log($"joueur {id} parti");
            Raise(OnPlayerLeft, id);
        }

        public void Send(int toPlayer, byte channel, ReadOnlySpan<byte> data, bool reliable)
        {
            if (!IsConnected || toPlayer == LocalPlayerId || !_ids.Contains(toPlayer)) return;
            var packet = Pack(toPlayer, channel, data, reliable);
            if (packet == null) return;
            if (!IsHost) _link.Send(_hostPeer, packet, reliable);
            else foreach (var kv in _peerIds)
                if (kv.Value == toPlayer) _link.Send(kv.Key, packet, reliable);
        }

        public void Broadcast(byte channel, ReadOnlySpan<byte> data, bool reliable)
        {
            if (!IsConnected) return;
            var packet = Pack(ToAll, channel, data, reliable);
            if (packet == null) return;
            if (!IsHost) _link.Send(_hostPeer, packet, reliable);
            else foreach (var p in _peerIds.Keys) _link.Send(p, packet, reliable);
        }

        // Battement de coeur + mesure du ping : [Ping][horloge de l'emetteur], renvoye tel quel en Pong.
        void Beat(ILink link, ulong peer)
        {
            link.Send(peer, new[] { Heartbeat }, false);
            var ping = new byte[5];
            ping[0] = Ping;
            BitConverter.TryWriteBytes(ping.AsSpan(1), (int)_clock.ElapsedMilliseconds);
            link.Send(peer, ping, false);
        }

        void OnPing(ulong peer, byte[] buf, int len)
        {
            if (len < 5) return;
            if (buf[0] == Ping) _link.Send(peer, new[] { Pong, buf[1], buf[2], buf[3], buf[4] }, false);
            else _rtt[peer] = Math.Max(0, (int)_clock.ElapsedMilliseconds - BitConverter.ToInt32(buf, 1));
        }

        byte[] Pack(int to, byte channel, ReadOnlySpan<byte> data, bool reliable)
        {
            if (data.Length > MaxPayload)
            {
                _log($"message trop gros ignore : {data.Length} octets (max {MaxPayload})");
                return null;
            }
            var packet = new byte[DataHeader + data.Length];
            packet[0] = Data;
            packet[1] = (byte)LocalPlayerId;
            packet[2] = (byte)to;
            packet[3] = channel;
            packet[4] = (byte)(reliable ? 1 : 0);
            data.CopyTo(packet.AsSpan(DataHeader));
            return packet;
        }

        void OnPacket(ulong peer, byte[] buf, int len)
        {
            if (_link == null || len < 1) return;
            if (IsHost) OnHostPacket(peer, buf, len);
            else if (peer == _hostPeer) OnClientPacket(buf, len);
        }

        void OnHostPacket(ulong peer, byte[] buf, int len)
        {
            bool known = _peerIds.TryGetValue(peer, out int from);
            if (buf[0] == Hello)
            {
                if (!known && len >= 2) Accept(peer, buf[1]);
                return;
            }
            if (!known) return;
            _lastSeen[peer] = _clock.ElapsedMilliseconds;

            if (buf[0] == Bye) PeerGone(peer);
            else if (buf[0] == Ping || buf[0] == Pong) OnPing(peer, buf, len);
            else if (buf[0] == Data && len >= DataHeader)
            {
                buf[1] = (byte)from; // on ne fait pas confiance a l'expediteur declare
                int to = buf[2];
                bool reliable = buf[4] != 0;
                if (to != 0)
                {
                    var copy = new byte[len];
                    Buffer.BlockCopy(buf, 0, copy, 0, len);
                    foreach (var kv in _peerIds)
                        if (kv.Value != from && (to == ToAll || kv.Value == to)) _link.Send(kv.Key, copy, reliable);
                }
                if (to == 0 || to == ToAll) Deliver(from, buf, len);
            }
        }

        void Accept(ulong peer, byte version)
        {
            int id = 1;
            while (_ids.Contains(id)) id++;
            if (version != ProtocolVersion || id >= MaxPlayers)
            {
                _log(version != ProtocolVersion ? "refus : version du mod differente" : "refus : partie pleine");
                _link.Send(peer, new[] { Reject }, false);
                _link.Drop(peer);
                return;
            }
            _peerIds[peer] = id;
            _lastSeen[peer] = _clock.ElapsedMilliseconds;
            _ids.Add(id);

            var welcome = new byte[3 + _ids.Count];
            welcome[0] = Welcome;
            welcome[1] = (byte)id;
            welcome[2] = (byte)_ids.Count;
            for (int i = 0; i < _ids.Count; i++) welcome[3 + i] = (byte)_ids[i];
            _link.Send(peer, welcome, true);
            foreach (var p in _peerIds.Keys)
                if (p != peer) _link.Send(p, new[] { PeerJoined, (byte)id }, true);
            _log($"joueur {id} connecte");
            Raise(OnPlayerJoined, id);
        }

        void OnClientPacket(byte[] buf, int len)
        {
            _lastSeen[_hostPeer] = _clock.ElapsedMilliseconds;
            switch (buf[0])
            {
                case Welcome when !IsConnected && len >= 3 && len >= 3 + buf[2]:
                {
                    LocalPlayerId = buf[1];
                    var others = new List<int>();
                    for (int i = 0; i < buf[2]; i++)
                    {
                        _ids.Add(buf[3 + i]);
                        if (buf[3 + i] != LocalPlayerId) others.Add(buf[3 + i]);
                    }
                    _log($"connecte en tant que joueur {LocalPlayerId}");
                    foreach (var id in others) Raise(OnPlayerJoined, id);
                    break;
                }
                case PeerJoined when IsConnected && len >= 2 && !_ids.Contains(buf[1]):
                    _ids.Add(buf[1]);
                    Raise(OnPlayerJoined, buf[1]);
                    break;
                case PeerLeft when IsConnected && len >= 2 && _ids.Remove(buf[1]):
                    Raise(OnPlayerLeft, buf[1]);
                    break;
                case Data when IsConnected && len >= DataHeader && _ids.Contains(buf[1]):
                    Deliver(buf[1], buf, len);
                    break;
                case Ping:
                case Pong:
                    OnPing(_hostPeer, buf, len);
                    break;
                case Reject:
                    Error = "Refusé par l'hôte : partie pleine ou version du mod différente.";
                    _log("refuse par l'hote (partie pleine ou version differente)");
                    Stop();
                    break;
                case Bye:
                    Error = "L'hôte a fermé la partie.";
                    _log("l'hote a ferme la partie");
                    Stop();
                    break;
            }
        }

        // Une exception d'un abonne ne doit pas casser le transport des autres objectifs.
        void Deliver(int from, byte[] buf, int len)
        {
            try { OnMessage?.Invoke(from, buf[3], new ArraySegment<byte>(buf, DataHeader, len - DataHeader)); }
            catch (Exception e) { _log($"erreur dans OnMessage (canal {buf[3]}) : {e}"); }
        }

        void Raise(Action<int> evt, int id)
        {
            try { evt?.Invoke(id); }
            catch (Exception e) { _log($"erreur dans un abonne join/leave : {e}"); }
        }
    }
}
