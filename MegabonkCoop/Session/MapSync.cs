using System;
using System.Collections.Generic;
using Assets.Scripts.Managers;
using UnityEngine;

namespace MultiplayerMegabonk.Session
{
    /// <summary>Rend la generation deterministe et calcule une empreinte de la map pour verifier.</summary>
    internal static class MapSync
    {
        /// <summary>Graine propre a l'etape courante et a une phase de generation.</summary>
        public static int Seed(int salt)
        {
            int stage = MapController.IsFinalBossStage() ? 100 : MapController.GetStageIndex();
            unchecked
            {
                uint h = (uint)SessionModule.Current.RunSeed;
                h = (h ^ (uint)stage) * 16777619u;
                h = (h ^ (uint)salt) * 16777619u;
                return (int)(h & int.MaxValue);
            }
        }

        /// <summary>Reinitialise les generateurs aleatoires connus du jeu.</summary>
        public static void Reseed(int salt) => Init(Seed(salt));

        /// <summary>Apres la generation et le Start() des objets crees, chaque joueur retrouve son propre hasard (level-up, etc.).</summary>
        public static void Randomize() => Init(Guid.NewGuid().GetHashCode());

        private static void Init(int seed)
        {
            UnityEngine.Random.InitState(seed);
            Utility.MyRandom.random = new ConsistentRandom(seed);
        }

        public static MapPrint Fingerprint()
        {
            var tiles = new List<string>();
            var meshes = new List<string>();
            var objects = new List<string>();
            var list = new List<MapObject>();

            var generation = UnityEngine.Object.FindObjectOfType<ProceduralTileGeneration>();
            if (generation != null && generation.tilesParent != null)
                foreach (var t in generation.tilesParent.GetComponentsInChildren<Transform>())
                    tiles.Add(Describe(t.name, t.position));

            foreach (var interactable in UnityEngine.Object.FindObjectsOfType<BaseInteractable>())
            {
                var name = interactable.gameObject.name;
                var p = interactable.transform.position;
                objects.Add(Describe(name, p));
                list.Add(new MapObject { Name = name, X = p.x, Y = p.y, Z = p.z });
            }

            // indicatif seulement (particules, ennemis... peuvent differer) : aide au diagnostic
            foreach (var mesh in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
                meshes.Add(Describe(mesh.name, mesh.transform.position));

            return new MapPrint { Tiles = Hash(tiles), Objects = Hash(objects), Meshes = Hash(meshes), Interactables = objects.Count, List = list.ToArray() };
        }

        private static string Describe(string name, Vector3 p)
            => $"{name}:{Mathf.RoundToInt(p.x * 2f)}:{Mathf.RoundToInt(p.y * 2f)}:{Mathf.RoundToInt(p.z * 2f)}";

        private static int Hash(List<string> items)
        {
            items.Sort(StringComparer.Ordinal);
            unchecked
            {
                uint h = 2166136261u;
                foreach (var item in items)
                    foreach (var c in item)
                        h = (h ^ c) * 16777619u;
                return (int)h;
            }
        }
    }
}
