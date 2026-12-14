using System;
using System.IO;
using System.Numerics;

namespace MultiplayerMegabonk.Enemies
{
    // Aucun type Unity dans ce fichier : compile aussi dans le banc d'essai (Bench/).

    /// <summary>
    /// Tout passe sur Channels.Enemies. Seul Snapshot est non fiable.
    /// En-tete (sauf Ready) : type, nonce du monde client, generation du monde hote (u16).
    /// </summary>
    internal enum EnemyMsg : byte
    {
        Ready = 1,     // client -> hote : mon monde est charge, renvoie-moi tout (nonce)
        Spawn = 2,     // hote -> client : apparitions (peut etre vide : annonce d'un monde)
        Despawn = 3,   // hote -> client : morts / retraits
        Snapshot = 4,  // hote -> client : positions, yaw, hp
        Damage = 5,    // client -> hote : degats infliges
        Hit = 6        // hote -> client : "tu es touche"
    }

    /// <summary>Un ennemi tel que l'hote le voit a l'instant du tick.</summary>
    internal struct EnemySample
    {
        public uint Id;
        public byte Type;        // EEnemy
        public int Flags;        // EEnemyFlag
        public Vector3 Position;
        public float Yaw;        // degres
        public float HpRatio;    // 0..1
        public float Scale;
    }

    internal static class Wire
    {
        public const int MaxDatagram = 1100;   // sous le MTU : pas de fragmentation
        public const int Overhead = 34;        // IP/UDP (28) + UdpLink (1) + NetCore (5)
        public const float PositionUnit = 1f / 32f;   // ~3 cm, portee +-1023 m

        public static short Quantize(float v)
            => (short)Math.Clamp((int)MathF.Round(v / PositionUnit), short.MinValue, short.MaxValue);

        public static byte QuantizeYaw(float degrees)
        {
            float turns = degrees / 360f;
            turns -= MathF.Floor(turns);
            return (byte)((int)MathF.Round(turns * 256f) & 255);
        }

        public static float Yaw(byte q) => q * (360f / 256f);

        /// <summary>Un ennemi vivant n'affiche jamais 0.</summary>
        public static byte QuantizeHp(float ratio)
            => (byte)Math.Clamp((int)MathF.Ceiling(ratio * 255f), 1, 255);

        public static void WriteVar(BinaryWriter w, ulong v)
        {
            while (v >= 0x80) { w.Write((byte)(v | 0x80)); v >>= 7; }
            w.Write((byte)v);
        }

        public static ulong ReadVar(BinaryReader r)
        {
            ulong v = 0;
            for (int shift = 0; shift < 40; shift += 7)
            {
                byte b = r.ReadByte();
                v |= (ulong)(b & 0x7F) << shift;
                if (b < 0x80) return v;
            }
            throw new FormatException("varint trop long");
        }

        public static void WritePosition(BinaryWriter w, Vector3 p)
        {
            w.Write(Quantize(p.X)); w.Write(Quantize(p.Y)); w.Write(Quantize(p.Z));
        }

        public static Vector3 ReadPosition(BinaryReader r)
            => new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * PositionUnit;

        public static void WriteHeader(BinaryWriter w, EnemyMsg type, byte nonce, ushort generation)
        {
            w.Write((byte)type); w.Write(nonce); w.Write(generation);
        }
    }
}
