using System;
using System.Globalization;
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Managers;
using MultiplayerMegabonk.Contracts;
using UnityEngine;

namespace MultiplayerMegabonk.Lobby
{
    /// <summary>
    /// Contenu de la fenetre, en positions fixes. Les boutons indisponibles sont grises plutot que retires.
    /// </summary>
    internal sealed class LobbyView
    {
        private const float Width = 480f, Height = 478f;
        private const float Left = 12f, Inner = Width - 2 * Left;

        private readonly LobbyInput _udp = new LobbyInput(64, true, ".:-");
        private readonly LobbyInput _lobby = new LobbyInput(20, false, "");
        private string _notice = "";     // retour d'un bouton ("copie", etc.)
        private bool _placed;

        public LobbyView() => _udp.Set(LobbyModule.UdpTarget.Value);

        public bool Open { get; private set; }
        public Rect Window;

        public void Toggle()
        {
            Open = !Open;
            if (!Open) { Unfocus(); return; }

            // en haut a droite la premiere fois, loin des boutons du menu principal
            if (!_placed) Window = new Rect(Mathf.Max(0f, Screen.width - Width - 20f), 20f, Width, Height);
            _placed = true;
            _notice = "";
            if (LobbyModule.Mode.Value == NetMode.Steam) Coop.Net?.ArmSteam();
        }

        /// <summary>Clavier et clics hors de la fenetre, a appeler avant de la dessiner.</summary>
        public void HandleInput(Event e)
        {
            if (e.type == EventType.MouseDown && !Window.Contains(e.mousePosition)) Unfocus();
            if (e.type != EventType.KeyDown) return;
            if (_udp.Focused) _udp.HandleKey(e);
            else if (_lobby.Focused) _lobby.HandleKey(e);
        }

        public void Draw()
        {
            // un clic ailleurs quitte la saisie ; un clic sur le champ la reprend au relachement
            if (Event.current.type == EventType.MouseDown) Unfocus();
            if (GUI.Button(new Rect(Width - 30f, 2f, 24f, 18f), "X")) Toggle();

            var net = Coop.Net;
            var session = Coop.Session;
            if (net == null) Label(30f, "Réseau indisponible : voir les lignes [NET] du journal BepInEx.");
            else DrawContent(net, session);

            GUI.enabled = true;
            GUI.DragWindow(new Rect(0f, 0f, Width - 34f, 20f));
        }

        private void DrawContent(INetControl net, ICoopSession session)
        {
            var state = net.State;
            var mode = LobbyModule.Mode.Value;
            bool idle = state == NetState.Idle;
            bool menu = InMainMenu();
            var rows = LobbyRoster.Build(session, net, out int localId);
            bool isHost = !idle && (localId == 0 || state == NetState.Hosting);
            bool waiting = session != null && session.WaitingForReady;

            Label(26f, "Statut : " + Describe(state) + (idle ? "" : isHost ? "  -  tu es l'hôte" : "  -  tu es client"));

            // mode et cible
            GUI.enabled = idle;
            if (GUI.Button(new Rect(Left, 52f, 110f, 24f), mode == NetMode.Udp ? "> Local <" : "Local")) SetMode(NetMode.Udp);
            if (GUI.Button(new Rect(Left + 116f, 52f, 110f, 24f), mode == NetMode.Steam ? "> Steam <" : "Steam")) SetMode(NetMode.Steam);
            GUI.enabled = true;

            GUI.Label(new Rect(Left, 84f, 100f, 22f), mode == NetMode.Udp ? "Adresse ip:port" : "Numéro de lobby");
            var field = new Rect(Left + 104f, 82f, Inner - 190f, 24f);
            (mode == NetMode.Udp ? _udp : _lobby).Draw(field);
            if (GUI.Button(new Rect(Width - Left - 80f, 82f, 80f, 24f), "Coller")) Paste(mode);

            // actions
            float quarter = (Inner - 18f) / 4f;
            GUI.enabled = idle && menu;
            if (GUI.Button(new Rect(Left, 114f, quarter, 30f), "Héberger")) Host(net, mode);
            if (GUI.Button(new Rect(Left + quarter + 6f, 114f, quarter, 30f), "Rejoindre")) Join(net, mode);
            ulong lobby = net.LobbyId;
            GUI.enabled = lobby != 0;
            if (GUI.Button(new Rect(Left + 2 * (quarter + 6f), 114f, quarter, 30f), "Inviter"))
                _notice = net.InviteFriends() ? "Fenêtre d'invitation Steam demandée." : "";
            GUI.enabled = !idle;
            if (GUI.Button(new Rect(Left + 3 * (quarter + 6f), 114f, quarter, 30f), "Quitter")) { net.Leave(); _notice = ""; }
            GUI.enabled = true;

            if (lobby != 0)
            {
                var id = lobby.ToString(CultureInfo.InvariantCulture);
                GUI.Label(new Rect(Left, 152f, Inner - 90f, 22f), "Lobby Steam : " + id);
                if (GUI.Button(new Rect(Width - Left - 80f, 150f, 80f, 24f), "Copier"))
                {
                    GUIUtility.systemCopyBuffer = id;
                    _notice = "Numéro de lobby copié.";
                }
            }
            if (!menu && idle) Label(152f, "Héberger et rejoindre : depuis le menu principal.");
            else if (_notice.Length > 0) Label(176f, _notice);

            DrawPlayers(net, rows, localId, isHost, waiting);

            if (waiting)
            {
                float left = session.ReadyTimeLeft;
                Label(314f, left >= 0f ? $"En attente des joueurs : départ dans {Mathf.CeilToInt(left)} s au plus" : "En attente des joueurs...");
                if (!isHost)
                    Label(336f, IsReady(rows, localId)
                        ? "Tu es prêt."
                        : "Choisis ton personnage et lance depuis le menu du jeu pour être prêt.", 40f);
            }
            if (isHost) Label(378f, "Choisis la map et le tier dans le menu du jeu.");

            var error = LobbyRoster.Clean(net.LastError, 160);
            if (error.Length > 0)
            {
                GUI.color = new Color(1f, 0.55f, 0.45f);
                Label(404f, "Erreur : " + error, 44f);
                GUI.color = Color.white;
            }

            Label(Height - 24f, $"{LobbyModule.ToggleKey.Value} : fermer");
        }

        private void DrawPlayers(INetControl net, System.Collections.Generic.List<LobbyRoster.Row> rows, int localId, bool isHost, bool waiting)
        {
            GUI.Box(new Rect(Left - 4f, 198f, Inner + 8f, 112f), "");
            Cells(200f, "Joueur", "Rôle", "Personnage", "État", "Ping");
            if (rows.Count == 0) { Label(222f, "Aucun joueur."); return; }

            float y = 222f;
            foreach (var row in rows)
            {
                if (y > 288f) break; // 4 joueurs maximum
                bool self = row.Id == localId;
                // l'hote mesure chaque client ; un client ne mesure que l'hote
                int ping = self ? -1 : net.PingMs(row.Id);
                string ready = ReadyText(row, waiting);
                Cells(y,
                    self ? row.Name + " (toi)" : row.Name,
                    row.Id == 0 ? "hôte" : "client",
                    CharacterName(row.Character),
                    ready,
                    ping < 0 ? "-" : ping + " ms");
                y += 22f;
            }
        }

        internal static string ReadyText(LobbyRoster.Row row, bool waiting)
            // pendant l'attente, l'hote est celui qui a lance
            => waiting && row.Id == 0 ? "Prêt" : !row.HasProfile ? "-" : row.Ready ? "Prêt" : "Choisit...";

        private static void Cells(float y, string name, string role, string character, string ready, string ping)
        {
            GUI.Label(new Rect(Left, y, 170f, 22f), name);
            GUI.Label(new Rect(Left + 172f, y, 52f, 22f), role);
            GUI.Label(new Rect(Left + 226f, y, 108f, 22f), character);
            GUI.Label(new Rect(Left + 336f, y, 66f, 22f), ready);
            GUI.Label(new Rect(Left + 404f, y, 56f, 22f), ping);
        }

        private static void Label(float y, string text, float height = 22f)
            => GUI.Label(new Rect(Left, y, Inner, height), text);

        private void Host(INetControl net, NetMode mode)
        {
            _notice = "";
            net.Host(mode); // un echec est lu dans LastError
        }

        private void Join(INetControl net, NetMode mode)
        {
            _notice = "";
            var target = (mode == NetMode.Udp ? _udp : _lobby).Text;
            if (target.Length == 0) { _notice = mode == NetMode.Udp ? "Saisis l'adresse de l'hôte." : "Saisis le numéro de lobby."; return; }
            if (mode == NetMode.Udp) LobbyModule.UdpTarget.Value = target;
            net.Join(mode, target);
        }

        private void SetMode(NetMode mode)
        {
            LobbyModule.Mode.Value = mode;
            Unfocus();
            _notice = "";
            if (mode == NetMode.Steam) Coop.Net?.ArmSteam();
        }

        private void Paste(NetMode mode) => (mode == NetMode.Udp ? _udp : _lobby).Set(GUIUtility.systemCopyBuffer);

        private void Unfocus() => _udp.Focused = _lobby.Focused = false;

        internal static string Describe(NetState state) => state switch
        {
            NetState.Hosting => "hébergement, en attente d'un joueur",
            NetState.Joining => "connexion en cours...",
            NetState.Connected => "connecté",
            _ => "hors ligne",
        };

        internal static bool IsReady(System.Collections.Generic.List<LobbyRoster.Row> rows, int localId)
        {
            foreach (var row in rows)
                if (row.Id == localId) return row.Ready;
            return false;
        }

        internal static string CharacterName(int character) => character < 0 ? "inconnu" : ((ECharacter)character).ToString();

        private static bool InMainMenu()
        {
            try { return MapController.IsMainMenu(); }
            catch (Exception) { return false; }
        }
    }
}
