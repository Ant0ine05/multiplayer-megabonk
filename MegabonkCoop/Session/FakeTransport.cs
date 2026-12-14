using System;
using System.Collections.Generic;
using MultiplayerMegabonk.Contracts;
using UnityEngine;

namespace MultiplayerMegabonk.Session
{
    /// <summary>
    /// Faux transport interne (en attendant S1) : un seul jeu, l'autre joueur est simule avec de la latence.
    /// Hote : un client fantome rejoint et repond "map prete". Client : un hote fantome lance la run et donne le depart.
    /// </summary>
    internal sealed class FakeTransport : INetTransport
    {
        private readonly List<(float at, Action action)> queue = new();
        private readonly List<int> players = new();
        private int hostEpoch;

        public FakeTransport(bool host)
        {
            IsHost = host;
            LocalPlayerId = host ? 0 : 1;
            players.Add(LocalPlayerId);
            Later(() => { players.Add(1 - LocalPlayerId); OnPlayerJoined?.Invoke(1 - LocalPlayerId); });
        }

        public bool IsHost { get; }
        public bool IsConnected => true;
        public int LocalPlayerId { get; }
        public IReadOnlyList<int> PlayerIds => players;

        public event Action<int, byte, ArraySegment<byte>> OnMessage;
        public event Action<int> OnPlayerJoined;
        public event Action<int> OnPlayerLeft { add { } remove { } }

        public void Send(int toPlayer, byte channel, ReadOnlySpan<byte> data, bool reliable) => Broadcast(channel, data, reliable);

        public void Broadcast(byte channel, ReadOnlySpan<byte> data, bool reliable)
        {
            if (channel != Channels.Session) return;
            var copy = data.ToArray();
            Later(() => PeerReceives(copy));
        }

        /// <summary>Client seulement : l'hote fantome annonce une run.</summary>
        public void SimulateStartRun(RunSetup setup)
            => Deliver(Protocol.Write(Msg.StartRun, ++hostEpoch, w => Protocol.WriteSetup(w, setup)));

        public void Pump()
        {
            while (queue.Count > 0 && queue[0].at <= Time.unscaledTime)
            {
                var action = queue[0].action;
                queue.RemoveAt(0);
                action();
            }
        }

        private void PeerReceives(byte[] data)
        {
            Protocol.Read(data, out var type, out var epoch);
            if (IsHost && (type == Msg.StartRun || type == Msg.NextStage))
                Deliver(Protocol.Write(Msg.MapReady, epoch, w => Protocol.WritePrint(w, new MapPrint { Simulated = true })));
            else if (!IsHost && type == Msg.MapReady)
                Deliver(Protocol.Write(Msg.Go, epoch));
        }

        private void Deliver(byte[] data)
            => Later(() => OnMessage?.Invoke(1 - LocalPlayerId, Channels.Session, new ArraySegment<byte>(data)));

        private void Later(Action action)
            => queue.Add((Time.unscaledTime + SessionModule.FakeLatencyMs.Value / 1000f, action));
    }
}
