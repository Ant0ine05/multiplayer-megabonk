using System;
using System.Collections.Generic;
using System.Diagnostics;
using MultiplayerMegabonk.Contracts;

namespace MultiplayerMegabonk.Debug
{
    /// <summary>
    /// Ping et debit recu, via INetTransport seulement.
    /// Le ping utilise un canal prive (absent de Channels) : les autres objectifs l'ignorent.
    /// </summary>
    internal static class NetStats
    {
        const byte PingChannel = 250;
        const byte Ping = 0, Pong = 1;

        static INetTransport net;
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static readonly Dictionary<int, double> rtt = new Dictionary<int, double>();
        static long bytes;
        static double nextSecond;

        public static long BytesPerSecond { get; private set; }
        public static IReadOnlyDictionary<int, double> PingMs => rtt;

        public static void Tick()
        {
            var current = Coop.Active ? Coop.Session.Net : null;
            if (!ReferenceEquals(current, net))
            {
                if (net != null) net.OnMessage -= OnMessage;
                net = current;
                rtt.Clear();
                bytes = 0;
                BytesPerSecond = 0;
                if (net != null) net.OnMessage += OnMessage;
            }
            if (net == null || !net.IsConnected) return;

            var now = clock.Elapsed.TotalSeconds;
            if (now < nextSecond) return;
            nextSecond = now + 1;
            BytesPerSecond = bytes;
            bytes = 0;

            var msg = new byte[9];
            msg[0] = Ping;
            BitConverter.GetBytes(clock.Elapsed.TotalMilliseconds).CopyTo(msg, 1);
            net.Broadcast(PingChannel, msg, false);
        }

        static void OnMessage(int from, byte channel, ArraySegment<byte> data)
        {
            bytes += data.Count;
            if (channel != PingChannel || data.Count != 9) return;
            var msg = data.AsSpan().ToArray();
            if (msg[0] == Ping)
            {
                msg[0] = Pong;
                net.Send(from, PingChannel, msg, false);
            }
            else if (msg[0] == Pong)
                rtt[from] = clock.Elapsed.TotalMilliseconds - BitConverter.ToDouble(msg, 1);
        }
    }
}
