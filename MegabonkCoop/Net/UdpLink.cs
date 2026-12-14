using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace MultiplayerMegabonk.Net
{
    /// <summary>
    /// Transport de dev (loopback / LAN IPv4). Fiable = numero de sequence + accuse + renvoi, livraison ordonnee.
    /// Ni chiffrement ni authentification : reserve aux tests sur un reseau de confiance.
    /// </summary>
    public sealed class UdpLink : ILink
    {
        const byte Unreliable = 0, Reliable = 1, Ack = 2;
        const int ResendMs = 150, Window = 1024;

        sealed class Pending { public byte[] Wire; public long SentAt; }
        sealed class Peer
        {
            public uint NextSend, NextExpected;
            public readonly Dictionary<uint, Pending> Unacked = new Dictionary<uint, Pending>();
            public readonly Dictionary<uint, byte[]> Early = new Dictionary<uint, byte[]>();
        }

        readonly Socket _socket;
        readonly Dictionary<ulong, Peer> _peers = new Dictionary<ulong, Peer>();
        readonly Stopwatch _clock = Stopwatch.StartNew();
        readonly byte[] _rx = new byte[65536];
        bool _closed;

        /// <param name="port">Port d'ecoute pour l'hote, 0 pour un client.</param>
        public UdpLink(int port)
        {
            _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            _socket.ReceiveBufferSize = _socket.SendBufferSize = 1 << 20;
            _socket.Bind(new IPEndPoint(IPAddress.Any, port));
        }

        public static ulong Key(string host, int port)
        {
            foreach (var ip in Dns.GetHostAddresses(host))
                if (ip.AddressFamily == AddressFamily.InterNetwork) return Key(new IPEndPoint(ip, port));
            throw new ArgumentException($"pas d'adresse IPv4 pour {host}");
        }

        static ulong Key(IPEndPoint ep)
        {
            var b = ep.Address.GetAddressBytes();
            return ((ulong)b[0] << 40) | ((ulong)b[1] << 32) | ((ulong)b[2] << 24) | ((ulong)b[3] << 16) | (ushort)ep.Port;
        }

        static IPEndPoint EndPointOf(ulong k) => new IPEndPoint(
            new IPAddress(new[] { (byte)(k >> 40), (byte)(k >> 32), (byte)(k >> 24), (byte)(k >> 16) }), (int)(k & 0xFFFF));

        Peer Get(ulong key)
        {
            if (!_peers.TryGetValue(key, out var p)) _peers[key] = p = new Peer();
            return p;
        }

        public void Send(ulong peer, byte[] packet, bool reliable)
        {
            if (_closed) return;
            if (!reliable)
            {
                var wire = new byte[1 + packet.Length];
                wire[0] = Unreliable;
                Buffer.BlockCopy(packet, 0, wire, 1, packet.Length);
                Raw(peer, wire);
                return;
            }
            var p = Get(peer);
            uint seq = p.NextSend++;
            var data = new byte[5 + packet.Length];
            data[0] = Reliable;
            BitConverter.TryWriteBytes(data.AsSpan(1), seq);
            Buffer.BlockCopy(packet, 0, data, 5, packet.Length);
            p.Unacked[seq] = new Pending { Wire = data, SentAt = _clock.ElapsedMilliseconds };
            Raw(peer, data);
        }

        void Raw(ulong peer, byte[] wire)
        {
            try { _socket.SendTo(wire, EndPointOf(peer)); }
            catch (SocketException) { } // tampon plein / port ferme : le renvoi ou le delai s'en charge
        }

        public void Poll(Action<ulong, byte[], int> onPacket)
        {
            EndPoint from = new IPEndPoint(IPAddress.Any, 0);
            for (int i = 0; i < 2000 && !_closed && _socket.Available > 0; i++)
            {
                int n;
                try { n = _socket.ReceiveFrom(_rx, ref from); }
                catch (SocketException) { continue; } // Windows remonte l'ICMP "port injoignable" ici
                if (n < 1) continue;
                ulong key = Key((IPEndPoint)from);

                if (_rx[0] == Unreliable)
                {
                    var copy = _rx.AsSpan(1, n - 1).ToArray();
                    onPacket(key, copy, copy.Length);
                }
                else if (_rx[0] == Ack && n >= 5)
                {
                    if (_peers.TryGetValue(key, out var p)) p.Unacked.Remove(BitConverter.ToUInt32(_rx, 1));
                }
                else if (_rx[0] == Reliable && n >= 5) OnReliable(onPacket, key, n);
            }

            if (_closed) return;
            long now = _clock.ElapsedMilliseconds;
            foreach (var kv in _peers)
                foreach (var u in kv.Value.Unacked.Values)
                    if (now - u.SentAt >= ResendMs) { u.SentAt = now; Raw(kv.Key, u.Wire); }
        }

        void OnReliable(Action<ulong, byte[], int> onPacket, ulong key, int n)
        {
            uint seq = BitConverter.ToUInt32(_rx, 1);
            var p = Get(key);
            if (seq >= p.NextExpected + Window) return; // hors fenetre : pas d'accuse, il sera renvoye

            var ack = new byte[5];
            ack[0] = Ack;
            BitConverter.TryWriteBytes(ack.AsSpan(1), seq);
            Raw(key, ack);

            if (seq < p.NextExpected) return; // doublon
            p.Early[seq] = _rx.AsSpan(5, n - 5).ToArray();
            // Le traitement d'un paquet peut fermer la liaison ou oublier le pair.
            while (!_closed && _peers.TryGetValue(key, out var cur) && cur == p && p.Early.TryGetValue(p.NextExpected, out var next))
            {
                p.Early.Remove(p.NextExpected++);
                onPacket(key, next, next.Length);
            }
        }

        public void Drop(ulong peer) => _peers.Remove(peer);

        public void Close()
        {
            if (_closed) return;
            _closed = true;
            _peers.Clear();
            _socket.Close();
        }
    }
}
