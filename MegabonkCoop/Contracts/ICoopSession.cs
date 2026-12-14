using System;
using System.Collections.Generic;

namespace MultiplayerMegabonk.Contracts
{
    /// <summary>Etat de la partie coop (fourni par S4).</summary>
    public interface ICoopSession
    {
        bool Active { get; }
        bool IsHost { get; }
        int LocalPlayerId { get; }
        IReadOnlyList<int> PlayerIds { get; }
        int RunSeed { get; }
        INetTransport Net { get; }

        event Action OnRunStart;
        event Action OnRunEnd;
    }
}
