using System;
using Assets.Scripts.Managers;
using HarmonyLib;
using Il2CppInterop.Runtime;
using MultiplayerMegabonk.Contracts;
using TMPro;
using UnityEngine;

namespace MultiplayerMegabonk.Lobby.Native
{
    /// <summary>
    /// Flux coop dans les ecrans du jeu : « Confirmer » devient « Pret », puis retour au salon ; le client
    /// ne choisit que son personnage. Hors coop, rien n'est touche.
    /// Le « pret » passe par le bouton du jeu (MapSelectionUi.StartMap), que S4 intercepte : le contrat
    /// n'a pas d'autre moyen de le declarer.
    /// </summary>
    internal static class CoopFlow
    {
        private const string Ready = "Prêt";
        private const float ClientTimeout = 2f;

        private static readonly ConfirmLabel Character = new ConfirmLabel(), Map = new ConfirmLabel();
        private static Action _confirmed;      // garde en champ : appele depuis le natif
        private static int _hookedUi;          // MapSelectionUi deja ecoute
        private static int _returnFrame = -1;  // retour au salon demande
        private static int _clientFrame = -1;  // client : « pret » a declencher
        private static float _clientDeadline;
        private static bool _failed;

        public static void Tick()
        {
            if (_failed) return;
            try
            {
                var menu = MenuButton.Menu;
                if (menu == null || !MapController.IsMainMenu())
                {
                    _returnFrame = _clientFrame = -1;
                    return;
                }

                if (!Coop.Active)
                {
                    Character.Restore();
                    Map.Restore();
                    _returnFrame = _clientFrame = -1;
                    return;
                }

                var characters = menu.tabCharacters == null ? null
                    : menu.tabCharacters.GetComponentInChildren(Il2CppType.Of<CharacterMenu>(), true)?.TryCast<CharacterMenu>();
                // client : « Confirmer » du personnage = « Prêt ». Hôte : il mène d'abord à la map, on ne le renomme pas.
                if (characters != null)
                {
                    if (Coop.IsClient) Character.Apply(characters.b_confirm);
                    else Character.Restore();
                }

                var ui = menu.mapSelectionUi;
                if (ui != null)
                {
                    Map.Apply(ui.btnConfirm);
                    Hook(ui);
                }

                if (_clientFrame >= 0 && Time.frameCount >= _clientFrame) ClientReady(menu);
                else if (_returnFrame >= 0 && Time.frameCount >= _returnFrame) HostReturn(menu);
            }
            catch (Exception e)
            {
                _failed = true;
                Plugin.Log.LogError($"[LOBBY] flux coop du menu desactive : {e}");
                try { Character.Restore(); Map.Restore(); }
                catch (Exception) { }
            }
        }

        /// <summary>Le client vient de confirmer son personnage : le jeu a ouvert l'ecran de map.</summary>
        internal static void ClientChoseCharacter()
        {
            if (_failed || !Coop.IsClient) return;
            _clientFrame = Time.frameCount + 2; // laisse l'ecran de map s'initialiser
            _clientDeadline = Time.unscaledTime + ClientTimeout;
        }

        /// <summary>Ecoute le bouton, pas StartMap : S4 rejoue StartMap au depart, sans passer par le bouton.</summary>
        private static void Hook(MapSelectionUi ui)
        {
            if (_hookedUi == ui.GetInstanceID() || ui.btnConfirm == null) return;
            _confirmed ??= () =>
            {
                if (Coop.Active) _returnFrame = Time.frameCount + 1;
            };
            UiClone.Get<UnityEngine.UI.Button>(ui.btnConfirm.gameObject).onClick.AddListener(_confirmed);
            _hookedUi = ui.GetInstanceID();
        }

        private static void HostReturn(MainMenu menu)
        {
            _returnFrame = -1;
            // lancement non retenu (depart immediat) : ne pas toucher au menu pendant le chargement
            if (Coop.Session.WaitingForReady) ReturnToSalon(menu, "");
        }

        private static void ClientReady(MainMenu menu)
        {
            // S4 retient deja le « Confirmer » du personnage : le client est prêt, l'écran de map ne s'ouvre plus
            if (Coop.Session.LocalReady) { _clientFrame = _returnFrame = -1; ReturnToSalon(menu, ""); return; }

            var ui = menu.mapSelectionUi;
            bool available = ui != null && ui.runConfig != null && ui.runConfig.mapData != null;
            if (!available && Time.unscaledTime < _clientDeadline) return;

            _clientFrame = _returnFrame = -1;
            if (!available)
            {
                ReturnToSalon(menu, "Impossible de valider ton choix : écran de map indisponible.");
                return;
            }
            ui.StartMap(); // retenu par S4 : c'est le « pret » du client
            var session = Coop.Session;
            ReturnToSalon(menu, session.LocalReady || session.WaitingForReady
                ? ""
                : "L'hôte n'a pas encore lancé : refais ton choix quand le décompte apparaît.");
        }

        private static void ReturnToSalon(MainMenu menu, string notice)
        {
            menu.GoToMenu();
            if (NativeTab.Open(menu)) NativeTab.Notify(notice);
        }

        /// <summary>Texte d'un bouton du jeu remplace le temps de la coop, traduction suspendue.</summary>
        private sealed class ConfirmLabel
        {
            private TMP_Text _text;
            private Behaviour _localizer;
            private string _original;

            public void Apply(MyButton button)
            {
                if (button == null) return;
                if (_text == null)
                {
                    _text = button.GetComponentInChildren(Il2CppType.Of<TMP_Text>(), true)?.TryCast<TMP_Text>();
                    if (_text == null) return;
                    _localizer = null;
                    foreach (var c in _text.GetComponents(Il2CppType.Of<Component>()))
                        if (c != null && c.GetIl2CppType().FullName == "UnityEngine.Localization.Components.LocalizeStringEvent")
                            _localizer = c.TryCast<Behaviour>();
                    _original = _text.text;
                }
                if (_text.text == Ready) return;
                _original = _text.text;
                if (_localizer != null) _localizer.enabled = false;
                _text.text = Ready;
            }

            public void Restore()
            {
                if (_text == null) return;
                if (_text.text == Ready) _text.text = _original;
                if (_localizer != null) _localizer.enabled = true; // reapplique la langue courante
                _text = null;
            }
        }
    }

    /// <summary>Seul effet hors coop : aucun (ClientChoseCharacter ne fait rien).</summary>
    [HarmonyPatch(typeof(MainMenu), nameof(MainMenu.GoToMapSelection))]
    internal static class ClientSkipsMapPatch
    {
        static void Postfix()
        {
            try { CoopFlow.ClientChoseCharacter(); }
            catch (Exception e) { Plugin.Log.LogError($"[LOBBY] selection de personnage : {e.Message}"); }
        }
    }
}
