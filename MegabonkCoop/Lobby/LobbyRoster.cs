using System.Collections.Generic;
using MultiplayerMegabonk.Contracts;

namespace MultiplayerMegabonk.Lobby
{
    /// <summary>La liste des joueurs a afficher. Aucun type Unity ni du jeu ici.</summary>
    internal static class LobbyRoster
    {
        private const int MaxNameChars = 18;

        internal struct Row
        {
            public int Id;
            public string Name;
            public int Character;     // -1 = inconnu
            public bool HasProfile;   // false tant que S4 n'a rien envoye pour ce joueur
            public bool Ready;
        }

        /// <param name="localId">Notre id, -1 tant qu'il n'est pas connu.</param>
        public static List<Row> Build(ICoopSession session, INetControl net, out int localId)
        {
            var rows = new List<Row>();
            localId = -1;

            // S4 n'ouvre sa session qu'une fois connecte : avant, on lit le transport (hote seul).
            IReadOnlyList<int> ids = null;
            IReadOnlyList<LobbyPlayer> profiles = null;
            if (session != null && session.Active)
            {
                ids = session.PlayerIds;
                localId = session.LocalPlayerId;
                profiles = session.Players;
            }
            else if (net?.Transport is INetTransport transport && transport.IsConnected)
            {
                ids = transport.PlayerIds;
                localId = transport.LocalPlayerId;
            }
            if (ids == null) return rows;

            foreach (var id in ids)
            {
                var row = new Row { Id = id, Name = $"Joueur {id + 1}", Character = -1 };
                if (profiles != null)
                    foreach (var p in profiles)
                    {
                        if (p.PlayerId != id) continue;
                        var name = Clean(p.Name, MaxNameChars);
                        if (name.Length > 0) row.Name = name;
                        row.Character = p.Character;
                        row.Ready = p.Ready;
                        row.HasProfile = true;
                        break;
                    }
                rows.Add(row);
            }
            rows.Sort((a, b) => a.Id.CompareTo(b.Id));
            return rows;
        }

        /// <summary>Texte venu du reseau : pas de balises IMGUI ni de retours a la ligne.</summary>
        public static string Clean(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var clean = text.Replace("<", "").Replace(">", "").Replace('\n', ' ').Replace('\r', ' ').Trim();
            return clean.Length > max ? clean.Substring(0, max) : clean;
        }
    }
}
