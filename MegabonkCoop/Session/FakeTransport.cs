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
        private RunSetup hostSetup;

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

        /// <summary>Client seulement : l'hote fantome lance une run (avec ou sans etape "pret").</summary>
        public void SimulateStartRun(RunSetup setup, bool immediate)
        {
            hostSetup = setup;
            hostEpoch++;
            if (immediate) DeliverStart(true);
            else Deliver(Protocol.Write(Msg.Prepare, hostEpoch, w => { Protocol.WriteSetup(w, hostSetup); w.Write(60f); }));
        }

        private void DeliverStart(bool includeClient)
        {
            var ids = includeClient ? new List<int> { 0, 1 } : new List<int> { 0 };
            Deliver(Protocol.Write(Msg.StartRun, ++hostEpoch, w => { Protocol.WriteSetup(w, hostSetup); Protocol.WriteIds(w, ids); }));
        }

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
            using var r = Protocol.Read(data, out var type, out var epoch);
            if (type == Msg.Profile) { Deliver(Protocol.Write(Msg.Profile, epoch, w => { w.Write($"Joueur {2 - LocalPlayerId}"); w.Write(-1); })); return; }
            if (IsHost && type == Msg.Prepare) { Later(() => Deliver(Protocol.Write(Msg.Ready, epoch, w => w.Write(true))), 3f); return; }
            if (!IsHost && type == Msg.Ready) { DeliverStart(r.ReadBoolean()); return; }
            if (IsHost && (type == Msg.StartRun || type == Msg.NextStage))
                Deliver(Protocol.Write(Msg.MapReady, epoch, w => Protocol.WritePrint(w, new MapPrint { Simulated = true })));
            else if (!IsHost && type == Msg.MapReady)
                Deliver(Protocol.Write(Msg.Go, epoch));
        }

        private void Deliver(byte[] data)
            => Later(() => OnMessage?.Invoke(1 - LocalPlayerId, Channels.Session, new ArraySegment<byte>(data)));

        private void Later(Action action, float extra = 0f)
        {
            float at = Time.unscaledTime + SessionModule.FakeLatencyMs.Value / 1000f + extra;
            int index = queue.FindIndex(entry => entry.at > at); // file triee par echeance
            queue.Insert(index < 0 ? queue.Count : index, (at, action));
        }
    }
}
