using System;
using System.Collections.Generic;

namespace MultiplayerMegabonk.Contracts
{
    /// <summary>Transport reseau (fourni par S1). Aucune connaissance du gameplay.</summary>
    public interface INetTransport
    {
        bool IsHost { get; }
        bool IsConnected { get; }
        /// <summary>0 = hote.</summary>
        int LocalPlayerId { get; }
        IReadOnlyList<int> PlayerIds { get; }

        void Send(int toPlayer, byte channel, ReadOnlySpan<byte> data, bool reliable);
        void Broadcast(byte channel, ReadOnlySpan<byte> data, bool reliable);

        /// <summary>from, channel, data (valide uniquement pendant l'appel : copier si besoin).</summary>
        event Action<int, byte, ArraySegment<byte>> OnMessage;
        event Action<int> OnPlayerJoined;
        event Action<int> OnPlayerLeft;
    }
}
