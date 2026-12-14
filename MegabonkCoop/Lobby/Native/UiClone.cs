using System;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerMegabonk.Lobby.Native
{
    /// <summary>Clonage d'elements du menu du jeu, et nettoyage de ce qui les lie a leur role d'origine.</summary>
    internal static class UiClone
    {
        /// <summary>
        /// Clone sous un parent inactif, prepare, puis place : <paramref name="prepare"/> s'execute
        /// avant Awake/OnEnable du clone.
        /// </summary>
        public static GameObject Clone(GameObject source, Transform parent, string name, Action<GameObject> prepare)
        {
            var holder = new GameObject("MultiplayerMegabonk.Holder");
            holder.SetActive(false);
            try
            {
                var clone = UnityEngine.Object.Instantiate((UnityEngine.Object)source, holder.transform).TryCast<GameObject>();
                clone.name = name;
                clone.SetActive(true);
                prepare?.Invoke(clone);
                clone.transform.SetParent(parent, false);
                return clone;
            }
            finally { UnityEngine.Object.Destroy(holder); } // un clone non place est detruit avec lui
        }

        /// <summary>Clone d'un bouton du menu : sans son clic d'origine, sa traduction ni sa pastille.</summary>
        public static GameObject Button(GameObject source, Transform parent, string name, Action click, out TMP_Text label)
        {
            TMP_Text text = null;
            var clone = Clone(source, parent, name, go =>
            {
                // Remplacer l'evenement : le clic pose dans l'editeur survit a RemoveAllListeners.
                var button = Get<Button>(go);
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(click);

                Remove(go.transform, "ResizeOnLocalization"); // la localisation remettrait le texte d'origine
                var node = go.transform.Find("T_Text");
                text = node != null
                    ? Get<TMP_Text>(node.gameObject)
                    : go.GetComponentInChildren(Il2CppType.Of<TMP_Text>(), true).TryCast<TMP_Text>();
                Remove(text.transform, "UnityEngine.Localization.Components.LocalizeStringEvent");

                for (int i = 0; i < go.transform.childCount; i++)
                {
                    var child = go.transform.GetChild(i);
                    if (child.name.StartsWith("Alert", StringComparison.Ordinal)) child.gameObject.SetActive(false);
                }
            });
            label = text;
            return clone;
        }

        public static T Get<T>(GameObject go) where T : Component
            => go.GetComponent(Il2CppType.Of<T>())?.TryCast<T>();

        /// <summary>Desactive puis detruit : un composant desactive avant son reveil ne s'execute jamais.</summary>
        public static void Remove(Transform t, string typeName)
        {
            foreach (var c in t.GetComponents(Il2CppType.Of<Component>()))
            {
                if (c == null || c.GetIl2CppType().FullName != typeName) continue;
                var behaviour = c.TryCast<Behaviour>();
                if (behaviour != null) behaviour.enabled = false;
                UnityEngine.Object.Destroy(c);
            }
        }

        /// <summary>Position depuis le coin haut gauche du parent, y vers le bas.</summary>
        public static void Place(GameObject go, float x, float y, float width, float height)
        {
            var rect = go.transform.TryCast<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            rect.localScale = Vector3.one;
        }

        /// <summary>Etire un element sur tout son parent.</summary>
        public static void Stretch(Transform t)
        {
            var rect = t.TryCast<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
        }
    }
}
