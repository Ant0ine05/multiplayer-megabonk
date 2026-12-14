using System;
using System.Collections.Generic;
using MultiplayerMegabonk.Contracts;
using UnityEngine;

namespace MultiplayerMegabonk.Session
{
    /// <summary>
    /// Faux transport interne : un seul jeu, l'autre joueur est simule avec de la latence.
    /// Hote : un client fantome rejoint, se declare pret (avant ou apres l'hote) et repond "map prete".
    /// Client : un hote fantome valide la partie (F3, ou quelques secondes apres mon pret) et donne le depart.
    /// </summary>
    internal sealed class FakeTransport : INetTransport
    {
        private const float GhostReadyDelay = 3f;
        private const float GhostHostDelay = 5f;

        private readonly List<(float at, Action action)> queue = new();
        private readonly List<int> players = new();
        private int hostEpoch;
        private RunSetup hostSetup;
        private bool hostReady;  // hote fantome
        private bool peerReady;  // hote fantome : le joueur local est pret

        public FakeTransport(bool host)
        {
            IsHost = host;
            LocalPlayerId = host ? 0 : 1;
            players.Add(LocalPlayerId);
            Later(() => { players.Add(1 - LocalPlayerId); OnPlayerJoined?.Invoke(1 - LocalPlayerId); });
            if (host) Later(GhostReady, GhostReadyDelay);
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

        /// <summary>Client seulement : l'hote fantome valide sa partie (avec ou sans etape "pret").</summary>
        public void HostConfirms(bool immediate)
        {
            hostSetup = RunSetups.Default(Environment.TickCount & int.MaxValue);
            if (immediate || peerReady) { DeliverStart(); return; }
            hostReady = true;
            DeliverReadyState();
        }

        private void DeliverStart()
        {
            hostReady = peerReady = false;
            Deliver(Protocol.Write(Msg.StartRun, ++hostEpoch, w => { Protocol.WriteSetup(w, hostSetup); Protocol.WriteIds(w, new List<int> { 0, 1 }); }));
            DeliverReadyState();
        }

        private void DeliverReadyState()
            => Deliver(Protocol.Write(Msg.ReadyState, hostEpoch, w =>
            {
                w.Write(hostReady);
                Protocol.WriteIds(w, peerReady ? new List<int> { 1 } : new List<int>());
                w.Write(hostReady ? 60f : -1f);
                if (hostReady) Protocol.WriteSetup(w, hostSetup);
            }));

        private void GhostReady() => Deliver(Protocol.Write(Msg.Ready, 0, w => w.Write(true)));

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

            if (IsHost)
            {
                if (type == Msg.StartRun) Later(GhostReady, GhostReadyDelay); // le fantome se redit pret pour la suivante
                if (type == Msg.StartRun || type == Msg.NextStage)
                    Deliver(Protocol.Write(Msg.MapReady, epoch, w => Protocol.WritePrint(w, new MapPrint { Simulated = true })));
                return;
            }

            if (type == Msg.MapReady) Deliver(Protocol.Write(Msg.Go, epoch));
            else if (type == Msg.Ready) PeerReady(r.ReadBoolean());
        }

        private void PeerReady(bool isReady)
        {
            if (isReady == peerReady) return;
            peerReady = isReady;
            if (isReady && hostReady) { DeliverStart(); return; }
            DeliverReadyState();
            if (isReady) Later(() => { if (peerReady) HostConfirms(false); }, GhostHostDelay);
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
