using System;
using System.Collections.Generic;
using System.IO;

namespace MultiplayerMegabonk.Enemies
{
    /// <summary>Lecture du message "degats" d'un client (donnees non sures : tout est borne).</summary>
    internal static class DamageReader
    {
        public static bool TryRead(ArraySegment<byte> data, out byte nonce, out ushort generation, out List<(uint id, float amount)> hits)
        {
            nonce = 0;
            generation = 0;
            hits = null;
            if (data.Array == null || data.Count < 4 || data.Array[data.Offset] != (byte)EnemyMsg.Damage) return false;
            try
            {
                using var ms = new MemoryStream(data.Array, data.Offset + 1, data.Count - 1, false);
                using var r = new BinaryReader(ms);
                nonce = r.ReadByte();
                generation = r.ReadUInt16();
                hits = new List<(uint, float)>();
                while (ms.Position < ms.Length && hits.Count < 256)
                {
                    uint id = (uint)Wire.ReadVar(r);
                    float amount = r.ReadSingle();
                    if (amount > 0 && amount <= 1e9f) hits.Add((id, amount));
                }
                return true;
            }
            catch (Exception e) when (e is IOException || e is FormatException)
            {
                return false;
            }
        }
    }
}
