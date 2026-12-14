using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MultiplayerMegabonk.Session
{
    internal enum Msg : byte { StartRun = 1, NextStage = 2, MapReady = 3, Go = 4, EndRun = 5, Ready = 7, ReadyState = 8, Profile = 9 }

    /// <summary>RunConfig sous forme transmissible : les assets sont designes par identifiant.</summary>
    internal struct RunSetup
    {
        public int Seed;
        public int Map;          // EMap
        public int Stage;        // index dans MapData.stages
        public int Tier;
        public int Music;
        public string Challenge; // nom interne, "" si aucun
    }

    /// <summary>Un interactable de la map, pour dire lequel differe.</summary>
    internal struct MapObject
    {
        public string Name;
        public float X, Y, Z;

        public float Distance(MapObject o)
            => MathF.Sqrt((X - o.X) * (X - o.X) + (Y - o.Y) * (Y - o.Y) + (Z - o.Z) * (Z - o.Z));

        public override string ToString() => FormattableString.Invariant($"{Name}({X:F1};{Y:F1};{Z:F1})");
    }

    internal struct MapPrint
    {
        public int Tiles, Objects, Meshes, Interactables;
        public bool Simulated;
        public MapObject[] List;

        /// <summary>
        /// Apparie chaque interactable au plus proche de meme nom. onlyMine / onlyTheirs : sans pendant a
        /// moins de 'tolerance' metres ; shifted : apparies mais pas exactement au meme endroit.
        /// </summary>
        public static void Compare(MapObject[] mine, MapObject[] theirs, float tolerance,
            List<string> onlyMine, List<string> onlyTheirs, List<string> shifted)
        {
            var left = new List<MapObject>(theirs ?? Array.Empty<MapObject>());
            foreach (var a in mine ?? Array.Empty<MapObject>())
            {
                int best = -1;
                float distance = float.MaxValue;
                for (int i = 0; i < left.Count; i++)
                    if (left[i].Name == a.Name && a.Distance(left[i]) < distance) { best = i; distance = a.Distance(left[i]); }

                if (best < 0 || distance > tolerance) { onlyMine.Add(a.ToString()); continue; }
                if (distance > 0.01f) shifted.Add(FormattableString.Invariant($"{a} de {distance:F2} m"));
                left.RemoveAt(best);
            }
            onlyTheirs.AddRange(left.Select(o => o.ToString()));
        }

        public override string ToString() => $"tuiles={Tiles:X8} interactables={Objects:X8} (n={Interactables}) meshes={Meshes:X8}";
    }

    /// <summary>Format : [type][epoch][charge utile]. L'epoch augmente a chaque chargement de map decide par l'hote.</summary>
    internal static class Protocol
    {
        public static byte[] Write(Msg type, int epoch, Action<BinaryWriter> body = null)
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write((byte)type);
            w.Write(epoch);
            body?.Invoke(w);
            w.Flush();
            return stream.ToArray();
        }

        public static BinaryReader Read(byte[] data, out Msg type, out int epoch)
        {
            var r = new BinaryReader(new MemoryStream(data));
            type = (Msg)r.ReadByte();
            epoch = r.ReadInt32();
            return r;
        }

        public static void WriteSetup(BinaryWriter w, RunSetup s)
        {
            w.Write(s.Seed); w.Write(s.Map); w.Write(s.Stage); w.Write(s.Tier); w.Write(s.Music);
            w.Write(s.Challenge ?? "");
        }

        public static RunSetup ReadSetup(BinaryReader r) => new RunSetup
        {
            Seed = r.ReadInt32(), Map = r.ReadInt32(), Stage = r.ReadInt32(), Tier = r.ReadInt32(), Music = r.ReadInt32(),
            Challenge = r.ReadString()
        };

        public static void WriteIds(BinaryWriter w, System.Collections.Generic.List<int> ids)
        {
            w.Write((byte)ids.Count);
            foreach (var id in ids) w.Write((byte)id);
        }

        public static System.Collections.Generic.List<int> ReadIds(BinaryReader r)
        {
            int count = r.ReadByte();
            var ids = new System.Collections.Generic.List<int>(count);
            for (int i = 0; i < count; i++) ids.Add(r.ReadByte());
            return ids;
        }

        public static void WritePrint(BinaryWriter w, MapPrint p)
        {
            w.Write(p.Tiles); w.Write(p.Objects); w.Write(p.Meshes); w.Write(p.Interactables); w.Write(p.Simulated);
            int count = Math.Min(p.List?.Length ?? 0, 1000); // reste loin de la taille maximale d'un message
            w.Write(count);
            for (int i = 0; i < count; i++)
            {
                var o = p.List[i];
                w.Write(o.Name); w.Write(o.X); w.Write(o.Y); w.Write(o.Z);
            }
        }

        public static MapPrint ReadPrint(BinaryReader r)
        {
            var print = new MapPrint
            {
                Tiles = r.ReadInt32(), Objects = r.ReadInt32(), Meshes = r.ReadInt32(), Interactables = r.ReadInt32(), Simulated = r.ReadBoolean()
            };
            print.List = new MapObject[r.ReadInt32()];
            for (int i = 0; i < print.List.Length; i++)
                print.List[i] = new MapObject { Name = r.ReadString(), X = r.ReadSingle(), Y = r.ReadSingle(), Z = r.ReadSingle() };
            return print;
        }
    }
}
