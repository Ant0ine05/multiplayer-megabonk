using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime;
using MultiplayerMegabonk.Contracts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerMegabonk.Lobby.Native
{
    /// <summary>
    /// Onglet « Multijoueur » du menu : fenetre des credits clonee et videe (cadre, titre et bouton Retour
    /// d'origine). Construit au premier clic, detruit avec la scene. Ne passe que par les contrats.
    /// </summary>
    internal static class NativeTab
    {
        private const string ObjectName = "W_Multiplayer";
        private const float Left = 30f, Inner = 981f; // le contenu fait 1041 x 730
        private const int MaxRows = 4;
        private static readonly float[] Columns = { 0f, 340f, 470f, 710f, 860f, Inner };

        private static GameObject _tab;
        private static bool _failed;
        private static float _nextRefresh;
        private static string _notice = "";

        private static TMP_InputField _input; // null : saisie par collage seulement
        private static string _udpText = "", _lobbyText = "";
        private static NetMode _shownMode;
        private static ulong _lobbyId;

        private static TMP_Text _status, _targetLabel, _targetText, _lobby, _message, _waiting, _reminder, _error;
        private static TMP_Text[,] _cells;
        private static Btn _udp, _steam, _paste, _host, _join, _invite, _leave, _copy, _choose, _cancel;
        private static MainMenu _menu;
        private static readonly List<Action> Clicks = new List<Action>(); // gardes : appeles depuis le natif

        private sealed class Btn
        {
            public GameObject Go;
            public MyButton Mine;
            public TMP_Text Label;
            private bool? _enabled;

            public void Enable(bool value)
            {
                if (_enabled == value) return;
                _enabled = value;
                Mine.SetInteractable(value);
            }
        }

        /// <summary>false : onglet indisponible, l'appelant se replie sur le salon IMGUI.</summary>
        public static bool Open(MainMenu menu)
        {
            if (_failed || menu == null) return false;
            try
            {
                if (_tab == null) Build(menu);
                _notice = "";
                _nextRefresh = 0f;
                menu.SetWindow(_tab);
                if (LobbyModule.Mode.Value == NetMode.Steam) Coop.Net?.ArmSteam();
                Refresh();
                return true;
            }
            catch (Exception e)
            {
                Fail(e, menu);
                return false;
            }
        }

        /// <summary>Message d'une ligne sous les boutons.</summary>
        public static void Notify(string message)
        {
            _notice = message;
            _nextRefresh = 0f;
        }

        /// <summary>A appeler a chaque image ; ne fait rien tant que l'onglet n'est pas affiche.</summary>
        public static void Tick()
        {
            if (_failed || _tab == null) return;
            try
            {
                if (!_tab.activeInHierarchy || Time.unscaledTime < _nextRefresh) return;
                Refresh();
            }
            catch (Exception e)
            {
                Fail(e, UnityEngine.Object.FindObjectOfType(Il2CppType.Of<MainMenu>())?.TryCast<MainMenu>());
            }
        }

        private static void Fail(Exception e, MainMenu menu)
        {
            _failed = true;
            Plugin.Log.LogError($"[LOBBY] onglet natif desactive, repli sur le salon IMGUI : {e}");
            try
            {
                if (menu != null) menu.GoToMenu();
                if (_tab != null) UnityEngine.Object.Destroy(_tab);
            }
            catch (Exception ex) { Plugin.Log.LogError($"[LOBBY] retour au menu : {ex.Message}"); }
            _tab = null;
        }

        // ---- construction ----

        private static void Build(MainMenu menu)
        {
            var model = menu.credits;
            var buttonModel = MenuButton.Source(menu);
            if (model == null || buttonModel == null) throw new InvalidOperationException("fenetre ou bouton modele introuvable");

            Clicks.Clear();
            _menu = menu;
            var tab = UnityEngine.Object.Instantiate((UnityEngine.Object)model, model.transform.parent).TryCast<GameObject>();
            try
            {
                tab.SetActive(false);
                tab.name = ObjectName;
                UiClone.Remove(tab.transform, "CreditsWindow");

                var content = tab.transform.Find("WindowLayers/Content");
                var title = tab.transform.Find("Header/Header/T_Title");
                if (content == null || title == null) throw new InvalidOperationException("structure de la fenetre modele changee");

                for (int i = 0; i < content.childCount; i++)
                {
                    var child = content.GetChild(i).gameObject;
                    child.SetActive(false);
                    UnityEngine.Object.Destroy(child);
                }
                var layout = UiClone.Get<HorizontalLayoutGroup>(content.gameObject);
                if (layout != null) layout.enabled = false; // nos elements sont places a la main

                // modele de texte, avant que le titre ne change
                var textModel = title.gameObject;
                BuildContent(content, textModel, buttonModel);

                UiClone.Remove(title, "UnityEngine.Localization.Components.LocalizeStringEvent");
                UiClone.Get<TMP_Text>(title.gameObject).text = "Multijoueur";

                var window = UiClone.Get<Window>(tab);
                if (window != null) window.startBtn = _host.Mine;
                _tab = tab;
                Plugin.Log.LogInfo($"[LOBBY] onglet natif construit (saisie : {(_input != null ? "champ du jeu" : "collage")})");
            }
            catch
            {
                UnityEngine.Object.Destroy(tab);
                throw;
            }
        }

        private static void BuildContent(Transform parent, GameObject textModel, GameObject buttonModel)
        {
            _status = Text(parent, textModel, Left, 16f, Inner, 44f, 32f);

            _udp = Button(parent, buttonModel, "Local", Left, 70f, 200f, () => SetMode(NetMode.Udp));
            _steam = Button(parent, buttonModel, "Steam", Left + 215f, 70f, 200f, () => SetMode(NetMode.Steam));

            _targetLabel = Text(parent, textModel, Left, 150f, 240f, 60f, 24f);
            _udpText = LobbyModule.UdpTarget.Value;
            _lobbyText = "";
            _shownMode = LobbyModule.Mode.Value;
            _input = null;
            _targetText = null;
            try { _input = Input(parent, Left + 250f, 150f, 520f, 60f); }
            catch (Exception e) { Plugin.Log.LogWarning($"[LOBBY] champ de saisie inutilisable, collage seulement : {e.Message}"); }
            if (_input != null) _input.text = Target;
            else _targetText = Text(parent, textModel, Left + 250f, 150f, 520f, 60f, 28f);
            _paste = Button(parent, buttonModel, "Coller", Left + 785f, 150f, 196f, Paste);

            const float quarter = (Inner - 45f) / 4f;
            _host = Button(parent, buttonModel, "Héberger", Left, 225f, quarter, Host);
            _join = Button(parent, buttonModel, "Rejoindre", Left + quarter + 15f, 225f, quarter, Join);
            _invite = Button(parent, buttonModel, "Inviter", Left + 2 * (quarter + 15f), 225f, quarter, Invite);
            _leave = Button(parent, buttonModel, "Quitter", Left + 3 * (quarter + 15f), 225f, quarter, Leave);

            // connecte, ces deux boutons prennent la place de la saisie
            _choose = Button(parent, buttonModel, "Choisir", Left, 150f, 560f, Choose);
            _cancel = Button(parent, buttonModel, "Annuler mon prêt", Left + 580f, 150f, Inner - 580f, CancelReady);
            _choose.Go.SetActive(false);
            _cancel.Go.SetActive(false);

            _lobby = Text(parent, textModel, Left, 302f, 770f, 50f, 26f);
            _copy = Button(parent, buttonModel, "Copier", Left + 785f, 302f, 196f, Copy, 50f);
            _message = Text(parent, textModel, Left, 356f, Inner, 34f, 24f);

            _cells = new TMP_Text[MaxRows + 1, Columns.Length - 1];
            for (int row = 0; row <= MaxRows; row++)
                for (int col = 0; col < Columns.Length - 1; col++)
                    _cells[row, col] = Text(parent, textModel, Left + Columns[col], 396f + row * 36f,
                        Columns[col + 1] - Columns[col] - 8f, 34f, row == 0 ? 22f : 26f);
            var headers = new[] { "Joueur", "Rôle", "Personnage", "État", "Ping" };
            for (int col = 0; col < headers.Length; col++)
            {
                _cells[0, col].text = headers[col];
                _cells[0, col].color = new Color(0.65f, 0.65f, 0.65f);
            }

            _waiting = Text(parent, textModel, Left, 582f, Inner, 56f, 24f);
            _reminder = Text(parent, textModel, Left, 640f, Inner, 30f, 24f);
            _error = Text(parent, textModel, Left, 672f, Inner, 52f, 22f);
            _error.color = new Color(1f, 0.55f, 0.45f);
        }

        private static TMP_Text Text(Transform parent, GameObject model, float x, float y, float width, float height, float size)
        {
            var go = UiClone.Clone(model, parent, "T_Multiplayer",
                clone => UiClone.Remove(clone.transform, "UnityEngine.Localization.Components.LocalizeStringEvent"));
            UiClone.Place(go, x, y, width, height);
            var text = UiClone.Get<TMP_Text>(go);
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Left;
            text.raycastTarget = false;
            text.richText = false; // noms et erreurs viennent du reseau
            text.text = "";
            return text;
        }

        private static Btn Button(Transform parent, GameObject model, string caption, float x, float y, float width,
            Action click, float height = 60f)
        {
            Action safe = () =>
            {
                try
                {
                    click();
                    _nextRefresh = 0f;
                }
                catch (Exception e) { Plugin.Log.LogError($"[LOBBY] bouton {caption} : {e}"); }
            };
            Clicks.Add(safe);

            var go = UiClone.Button(model, parent, "B_" + caption, safe, out var label);
            // taille imposee : les ajustements automatiques au texte la remettraient
            UiClone.Remove(go.transform, "ButtonTextWrapper");
            UiClone.Remove(label.transform, "TextSizer");
            UiClone.Place(go, x, y, width, height);
            UiClone.Stretch(label.transform);
            label.fontSize = 30f;
            label.text = caption;
            return new Btn { Go = go, Mine = UiClone.Get<MyButton>(go), Label = label };
        }

        /// <summary>Clone du champ numerique des reglages (modele charge mais pas affiche).</summary>
        private static TMP_InputField Input(Transform parent, float x, float y, float width, float height)
        {
            GameObject source = null;
            foreach (var found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<TMP_InputField>()))
            {
                var field = found.TryCast<TMP_InputField>();
                if (field != null && field.transform.root.name == "SliderSetting") { source = field.gameObject; break; }
            }
            if (source == null) throw new InvalidOperationException("modele SliderSetting introuvable");

            var go = UiClone.Clone(source, parent, "InputField_Multiplayer", clone =>
            {
                var field = UiClone.Get<TMP_InputField>(clone);
                // les appels d'origine visent le curseur du reglage
                field.onValueChanged = new TMP_InputField.OnChangeEvent();
                field.onEndEdit = new TMP_InputField.SubmitEvent();
                field.onSubmit = new TMP_InputField.SubmitEvent();
                field.onSelect = new TMP_InputField.SelectionEvent();
                field.onDeselect = new TMP_InputField.SelectionEvent();
                field.contentType = TMP_InputField.ContentType.Standard;
                field.lineType = TMP_InputField.LineType.SingleLine;
                field.characterValidation = TMP_InputField.CharacterValidation.None;
                field.characterLimit = 64;
                field.interactable = true;
            });
            try
            {
                UiClone.Place(go, x, y, width, height);
                var background = UiClone.Get<Image>(go);
                if (background == null)
                {
                    background = go.AddComponent(Il2CppType.Of<Image>()).TryCast<Image>();
                    background.color = new Color(0f, 0f, 0f, 0.5f);
                }
                var input = UiClone.Get<TMP_InputField>(go);
                input.pointSize = 30f;
                return input;
            }
            catch
            {
                UnityEngine.Object.Destroy(go);
                throw;
            }
        }

        // ---- actions ----

        private static string Target
        {
            get => _shownMode == NetMode.Udp ? _udpText : _lobbyText;
            set
            {
                if (_shownMode == NetMode.Udp) _udpText = value;
                else _lobbyText = value;
            }
        }

        private static void ReadInput()
        {
            if (_input != null) Target = (_input.text ?? "").Trim();
        }

        private static void SetMode(NetMode mode)
        {
            ReadInput();
            LobbyModule.Mode.Value = mode;
            _shownMode = mode;
            if (_input != null) _input.text = Target;
            _notice = "";
            if (mode == NetMode.Steam) Coop.Net?.ArmSteam();
        }

        private static void Paste()
        {
            var value = LobbyRoster.Clean(GUIUtility.systemCopyBuffer, 64);
            if (value.Length == 0) return;
            Target = value;
            if (_input != null) _input.text = value;
        }

        private static void Host()
        {
            _notice = "";
            Coop.Net?.Host(LobbyModule.Mode.Value); // un echec est lu dans LastError
        }

        private static void Join()
        {
            _notice = "";
            ReadInput();
            var mode = LobbyModule.Mode.Value;
            var target = Target;
            if (target.Length == 0) { _notice = mode == NetMode.Udp ? "Saisis l'adresse de l'hôte." : "Saisis le numéro de lobby."; return; }
            if (mode == NetMode.Udp) LobbyModule.UdpTarget.Value = target;
            Coop.Net?.Join(mode, target);
        }

        private static void Invite()
            => _notice = Coop.Net != null && Coop.Net.InviteFriends() ? "Fenêtre d'invitation Steam demandée." : "";

        private static void Leave()
        {
            Coop.Net?.Leave();
            _notice = "";
        }

        private static void Copy()
        {
            if (_lobbyId == 0) return;
            GUIUtility.systemCopyBuffer = _lobbyId.ToString(CultureInfo.InvariantCulture);
            _notice = "Numéro de lobby copié.";
        }

        private static void Choose()
        {
            _notice = "";
            if (Coop.Active && _menu != null) _menu.GoToCharacterSelection();
        }

        private static void CancelReady()
        {
            _notice = "";
            if (Coop.Active) Coop.Session.CancelReady();
        }

        // ---- affichage ----

        private static void Refresh()
        {
            _nextRefresh = Time.unscaledTime + 0.25f;
            var net = Coop.Net;
            var session = Coop.Session;
            if (net == null)
            {
                Set(_status, "Réseau indisponible : voir les lignes [NET] du journal BepInEx.");
                foreach (var b in new[] { _udp, _steam, _paste, _host, _join, _invite, _leave }) b.Enable(false);
                Show(_copy, false);
                return;
            }

            var state = net.State;
            var mode = LobbyModule.Mode.Value;
            if (mode != _shownMode) SetMode(mode); // mode change depuis le salon IMGUI
            bool idle = state == NetState.Idle;
            var rows = LobbyRoster.Build(session, net, out int localId);
            bool isHost = !idle && (localId == 0 || state == NetState.Hosting);
            bool waiting = session != null && session.WaitingForReady;
            bool connected = Coop.Active && (!isHost || rows.Count > 1);
            bool localReady = connected && session.LocalReady;

            Set(_status, "Statut : " + LobbyView.Describe(state) + (idle ? "" : isHost ? "  -  tu es l'hôte" : "  -  tu es client"));

            Set(_udp.Label, mode == NetMode.Udp ? "> Local <" : "Local");
            Set(_steam.Label, mode == NetMode.Steam ? "> Steam <" : "Steam");
            _udp.Enable(idle);
            _steam.Enable(idle);
            _paste.Enable(idle);

            bool changed = Show(_choose, connected) | Show(_cancel, localReady) | Show(_paste, !connected);
            Show(_targetLabel.gameObject, !connected);
            Show(_input != null ? _input.gameObject : _targetText.gameObject, !connected);
            Set(_choose.Label, isHost ? "Choisir ma partie" : "Choisir mon personnage");
            if (changed) UiClone.Get<Window>(_tab)?.FindAllButtonsInWindow(); // manette
            if (_input != null) { if (_input.interactable != idle) _input.interactable = idle; }
            else Set(_targetText, Target);
            Set(_targetLabel, mode == NetMode.Udp ? "Adresse ip:port" : "Numéro de lobby");

            _lobbyId = net.LobbyId;
            _host.Enable(idle);
            _join.Enable(idle);
            _invite.Enable(_lobbyId != 0);
            _leave.Enable(!idle);
            Show(_copy, _lobbyId != 0);
            Set(_lobby, _lobbyId != 0 ? "Lobby Steam : " + _lobbyId.ToString(CultureInfo.InvariantCulture) : "");
            Set(_message, _notice);

            for (int i = 0; i < MaxRows; i++)
            {
                if (i >= rows.Count)
                {
                    for (int col = 0; col < Columns.Length - 1; col++) Set(_cells[i + 1, col], i == 0 && col == 0 ? "Aucun joueur." : "");
                    continue;
                }
                var row = rows[i];
                bool self = row.Id == localId;
                int ping = self ? -1 : net.PingMs(row.Id); // un client ne mesure que l'hote
                Set(_cells[i + 1, 0], self ? row.Name + " (toi)" : row.Name);
                Set(_cells[i + 1, 1], row.Id == 0 ? "hôte" : "client");
                Set(_cells[i + 1, 2], LobbyView.CharacterName(row.Character));
                Set(_cells[i + 1, 3], LobbyView.ReadyText(row, waiting));
                Set(_cells[i + 1, 4], ping < 0 ? "-" : ping + " ms");
            }

            Set(_waiting, connected ? WaitText(session, rows, localId, isHost, waiting, localReady) : "");
            Set(_reminder, isHost ? "Choisis la map et le tier dans le menu du jeu." : "");

            var error = LobbyRoster.Clean(net.LastError, 160);
            Set(_error, error.Length > 0 ? "Erreur : " + error : "");
        }

        private static string WaitText(ICoopSession session, List<LobbyRoster.Row> rows, int localId,
            bool isHost, bool waiting, bool localReady)
        {
            int missing = 0;
            foreach (var row in rows)
                if (!row.Ready && !(waiting && row.Id == 0)) missing++;

            float left = waiting ? session.ReadyTimeLeft : -1f;
            var countdown = left >= 0f ? $" - départ dans {Mathf.CeilToInt(left)} s au plus" : "";
            if (isHost)
                return (missing > 0 ? $"En attente de {missing} joueur(s)" : "Tout le monde est prêt") + countdown;

            bool ready = localReady || LobbyView.IsReady(rows, localId);
            return (ready ? "Tu es prêt, en attente des autres" : "Choisis ton personnage") + countdown;
        }

        private static void Set(TMP_Text text, string value)
        {
            if (text.text != value) text.text = value;
        }

        private static bool Show(Btn button, bool visible) => Show(button.Go, visible);

        /// <summary>Vrai si la visibilite a change.</summary>
        private static bool Show(GameObject go, bool visible)
        {
            if (go.activeSelf == visible) return false;
            go.SetActive(visible);
            return true;
        }
    }
}
