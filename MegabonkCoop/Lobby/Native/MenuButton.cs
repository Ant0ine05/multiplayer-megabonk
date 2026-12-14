using System;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace MultiplayerMegabonk.Lobby.Native
{
    /// <summary>
    /// Bouton « Multijoueur » du menu principal : clone d'un bouton secondaire (style, survol, son).
    /// Le patch ne s'execute qu'au chargement du menu. En cas d'echec, seul ce bouton disparait :
    /// le salon IMGUI reste accessible par sa touche.
    /// </summary>
    [HarmonyPatch(typeof(MainMenu), nameof(MainMenu.Start))]
    internal static class MenuButton
    {
        private const string ObjectName = "B_Multiplayer";
        private const string Label = "Multijoueur";
        private const float TextMargin = 90f; // marge des boutons du jeu : largeur = texte + 90

        private static Action _click; // garde en champ : appele depuis le natif
        private static MainMenu _menu;

        /// <summary>Le menu principal courant, null hors menu.</summary>
        internal static MainMenu Menu => _menu;

        static void Postfix(MainMenu __instance)
        {
            GameObject clone = null;
            try
            {
                _menu = __instance;
                var source = Source(__instance);
                if (source == null)
                {
                    Plugin.Log.LogWarning("[LOBBY] bouton Multijoueur : aucun bouton modele, salon par la touche seulement");
                    return;
                }
                var column = source.transform.parent;
                if (column.Find(ObjectName) != null) return;

                _click ??= Click;
                clone = UiClone.Button(source, column, ObjectName, _click, out var label);
                var play = __instance.btnPlay;
                if (play != null && play.transform.parent == column)
                    clone.transform.SetSiblingIndex(play.transform.GetSiblingIndex() + 1);

                label.text = Label;
                Fit(clone, label);
                RegisterForGamepad(__instance);
                Plugin.Log.LogInfo($"[LOBBY] bouton Multijoueur ajoute (modele {source.name})");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"[LOBBY] bouton Multijoueur indisponible, salon par la touche seulement : {e}");
                try { if (clone != null) UnityEngine.Object.Destroy(clone); }
                catch (Exception) { }
            }
        }

        /// <summary>Un bouton secondaire de la colonne. « Jouer » est plus gros : pas un bon modele.</summary>
        internal static GameObject Source(MainMenu menu)
        {
            foreach (var candidate in new[] { menu.btnShop, menu.btnQuests, menu.btnUnlocks })
                if (candidate != null && candidate.transform.parent != null) return candidate;
            return null;
        }

        private static void Click()
        {
            try
            {
                if (!NativeTab.Open(_menu)) LobbyPanel.ToggleView(); // repli IMGUI
            }
            catch (Exception e) { Plugin.Log.LogError($"[LOBBY] ouverture du salon : {e}"); }
        }

        /// <summary>« Multijoueur » est plus long que le texte d'origine : on elargit comme le jeu le fait.</summary>
        private static void Fit(GameObject clone, TMP_Text label)
        {
            try
            {
                UiClone.Get<TextSizer>(clone)?.Refresh();
                UiClone.Get<TextSizer>(label.gameObject)?.Refresh();
                UiClone.Get<ButtonTextWrapper>(clone)?.Refresh();

                var rect = clone.transform.TryCast<RectTransform>();
                var text = label.transform.TryCast<RectTransform>();
                float width = label.preferredWidth;
                if (text.sizeDelta.x < width) text.sizeDelta = new Vector2(width, text.sizeDelta.y);
                if (rect.sizeDelta.x < width + TextMargin) rect.sizeDelta = new Vector2(width + TextMargin, rect.sizeDelta.y);
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[LOBBY] largeur du bouton non ajustee : {e.Message}"); }
        }

        /// <summary>La fenetre du menu recense ses boutons pour la manette : on relance le recensement.</summary>
        private static void RegisterForGamepad(MainMenu menu)
        {
            try { if (menu.tabMenu != null) UiClone.Get<Window>(menu.tabMenu)?.FindAllButtonsInWindow(); }
            catch (Exception e) { Plugin.Log.LogWarning($"[LOBBY] bouton hors navigation manette : {e.Message}"); }
        }
    }
}
