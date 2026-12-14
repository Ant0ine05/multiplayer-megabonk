using System;
using System.IO;
using System.Numerics;
using System.Text;

namespace MultiplayerMegabonk.Players
{
    /// <summary>Etat d'un joueur tel qu'envoye sur Channels.Players. Aucun type Unity ici : testable hors du jeu.</summary>
    internal sealed class PlayerState
    {
        private const byte Version = 1;
        private const int MaxParams = 64;
        private const int MaxNameChars = 24;

        public uint Seq;
        public double Time;            // horloge de l'emetteur (secondes)
        public int Character;          // ECharacter
        public int Skin = -1;          // index dans DataManager.GetSkins(character), -1 = defaut
        public bool Dead;
        public string Name = "";
        public Vector3 Position;       // MyPlayer (gameplay : registre, ciblage)
        public Vector3 ModelPosition;  // modele 3D (affichage)
        public Quaternion ModelRotation = Quaternion.Identity;
        public Vector3 ModelScale = Vector3.One;
        public int AnimState;          // fullPathHash du layer 0
        public float AnimTime;         // normalizedTime
        public float[] AnimParams = Array.Empty<float>();  // dans l'ordre des parametres de l'Animator

        public byte[] Serialize()
        {
            using var ms = new MemoryStream(160);
            using var w = new BinaryWriter(ms, Encoding.UTF8);
            w.Write(Version);
            w.Write(Seq);
            w.Write(Time);
            w.Write((byte)Character);
            w.Write((short)Skin);
            w.Write(Dead);
            var name = Name ?? "";
            w.Write(name.Length > MaxNameChars ? name.Substring(0, MaxNameChars) : name);
            Write(w, Position);
            Write(w, ModelPosition);
            w.Write(ModelRotation.X); w.Write(ModelRotation.Y); w.Write(ModelRotation.Z); w.Write(ModelRotation.W);
            Write(w, ModelScale);
            w.Write(AnimState);
            w.Write(AnimTime);
            int n = Math.Min(AnimParams.Length, MaxParams);
            w.Write((byte)n);
            for (int i = 0; i < n; i++) w.Write(AnimParams[i]);
            w.Flush();
            return ms.ToArray();
        }

        /// <summary>false si le paquet est tronque, d'une autre version ou contient des nombres invalides.</summary>
        public static bool TryParse(ArraySegment<byte> data, out PlayerState state)
        {
            state = null;
            if (data.Array == null) return false;
            try
            {
                using var ms = new MemoryStream(data.Array, data.Offset, data.Count, false);
                using var r = new BinaryReader(ms, Encoding.UTF8);
                if (r.ReadByte() != Version) return false;
                var s = new PlayerState
                {
                    Seq = r.ReadUInt32(),
                    Time = r.ReadDouble(),
                    Character = r.ReadByte(),
                    Skin = r.ReadInt16(),
                    Dead = r.ReadBoolean(),
                    Name = r.ReadString(),
                    Position = ReadVector(r),
                    ModelPosition = ReadVector(r),
                    ModelRotation = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                    ModelScale = ReadVector(r),
                    AnimState = r.ReadInt32(),
                    AnimTime = r.ReadSingle()
                };
                int n = r.ReadByte();
                if (n > MaxParams) return false;
                s.AnimParams = new float[n];
                for (int i = 0; i < n; i++) s.AnimParams[i] = r.ReadSingle();

                if (!double.IsFinite(s.Time) || !Finite(s.Position) || !Finite(s.ModelPosition) || !Finite(s.ModelScale)
                    || !float.IsFinite(s.ModelRotation.LengthSquared()) || !float.IsFinite(s.AnimTime))
                    return false;
                if (s.Name.Length > MaxNameChars) s.Name = s.Name.Substring(0, MaxNameChars);
                state = s;
                return true;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException)
            {
                return false;
            }
        }

        private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
        private static void Write(BinaryWriter w, Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
        private static Vector3 ReadVector(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }
}
