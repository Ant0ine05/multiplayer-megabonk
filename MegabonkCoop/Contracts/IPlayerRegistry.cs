using System.Collections.Generic;
using UnityEngine;

namespace MultiplayerMegabonk.Contracts
{
    public struct PlayerInfo
    {
        public int PlayerId;
        public bool IsLocal;
        public bool IsDead;
        public Vector3 Position;
    }

    /// <summary>Registre des joueurs, local + fantomes (fourni par S2, utilise par S3/S6).</summary>
    public interface IPlayerRegistry
    {
        IReadOnlyList<PlayerInfo> All { get; }
        bool TryGetNearest(Vector3 from, out PlayerInfo nearest);
    }
}
