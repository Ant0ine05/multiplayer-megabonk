using System;
using System.IO;

namespace MultiplayerMegabonk.Session
{
    internal enum Msg : byte { StartRun = 1, NextStage = 2, MapReady = 3, Go = 4, EndRun = 5, Prepare = 6, Ready = 7, ReadyState = 8, Profile = 9 }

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

    internal struct MapPrint
    {
        public int Tiles, Objects, Meshes, Interactables;
        public bool Simulated;

        public bool Matches(MapPrint o) => Tiles == o.Tiles && Objects == o.Objects && Interactables == o.Interactables;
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
        }

        public static MapPrint ReadPrint(BinaryReader r) => new MapPrint
        {
            Tiles = r.ReadInt32(), Objects = r.ReadInt32(), Meshes = r.ReadInt32(), Interactables = r.ReadInt32(), Simulated = r.ReadBoolean()
        };
    }
}
