using System;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace MultiplayerMegabonk.Players
{
    /// <summary>
    /// Noms des joueurs distants, dessines en IMGUI (TextMesh n'est pas utilisable dans ce build).
    /// Sans fantome visible, ne dessine rien.
    /// </summary>
    public class NameTags : MonoBehaviour
    {
        private const float Width = 300f;
        private const float Height = 24f;

        private static GUIStyle _style;
        private static bool _styleFailed, _failed;

        public NameTags(IntPtr ptr) : base(ptr) { }

        internal static void Install()
        {
            ClassInjector.RegisterTypeInIl2Cpp<NameTags>();
            var go = new GameObject("MultiplayerMegabonk.NameTags") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent(Il2CppInterop.Runtime.Il2CppType.Of<NameTags>());
        }

        void OnGUI()
        {
            if (_failed) return;
            try
            {
                var e = Event.current;
                if (e == null || e.type != EventType.Repaint) return;
                if (Time.timeScale == 0f) return;   // pause, choix d'amelioration : ne pas ecrire par-dessus le menu
                PlayersModule.Ghosts.DrawNames();
            }
            catch (Exception ex)
            {
                _failed = true;
                Plugin.Log.LogWarning($"[GHOST] nom non affiche : {ex}");
            }
        }

        /// <summary>A appeler depuis OnGUI uniquement.</summary>
        internal static void Draw(Camera camera, Vector3 worldPosition, string text)
        {
            // Coordonnees viewport : independantes de la resolution de rendu de la camera.
            var v = camera.WorldToViewportPoint(worldPosition);
            if (v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) return;

            var rect = new Rect(v.x * Screen.width - Width / 2f, (1f - v.y) * Screen.height - Height, Width, Height);
            var style = Style();
            if (style != null) GUI.Label(rect, text, style);
            else
            {
                rect.x = v.x * Screen.width - text.Length * 3.5f;   // centrage approximatif
                GUI.Label(rect, text);
            }
        }

        private static GUIStyle Style()
        {
            if (_style != null || _styleFailed) return _style;
            try
            {
                var style = new GUIStyle(GUI.skin.label);
                style.alignment = TextAnchor.LowerCenter;
                style.fontSize = 18;
                style.richText = false;   // le nom vient du reseau
                _style = style;
            }
            catch (Exception e)
            {
                _styleFailed = true;
                Plugin.Log.LogWarning($"[GHOST] style du nom indisponible : {e.Message}");
            }
            return _style;
        }
    }
}
