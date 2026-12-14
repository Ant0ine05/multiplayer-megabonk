using System;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using MultiplayerMegabonk.Debug;
using UnityEngine;

namespace MultiplayerMegabonk.Lobby
{
    /// <summary>
    /// Point d'entree IMGUI. Ferme, il ne fait que guetter sa touche.
    /// Toute la logique est dans LobbyView : Il2CppInterop inspecte les methodes des MonoBehaviour injectes.
    /// </summary>
    public class LobbyPanel : MonoBehaviour
    {
        private const int WindowId = 0x4D4D4C42; // peu de risque de collision avec une fenetre du jeu

        private static LobbyView _view;
        private static GUI.WindowFunction _draw; // garde en champ : appele depuis le natif
        private static bool _failed;

        public LobbyPanel(IntPtr ptr) : base(ptr) { }

        internal static void Install()
        {
            ClassInjector.RegisterTypeInIl2Cpp<LobbyPanel>();
            var go = new GameObject("MultiplayerMegabonk.Lobby") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent(Il2CppType.Of<LobbyPanel>());
        }

        /// <summary>Ouvre ou ferme le salon IMGUI depuis le bouton du menu.</summary>
        internal static void ToggleView()
        {
            if (_failed) return;
            _view ??= new LobbyView();
            _view.Toggle();
        }

        void Update()
        {
            Native.CoopFlow.Tick();
            Native.NativeTab.Tick();
        }

        void OnGUI()
        {
            if (_failed) return;
            try
            {
                var e = Event.current;
                if (e == null) return;
                _view ??= new LobbyView();
                if (e.type == EventType.KeyDown && e.keyCode == LobbyModule.ToggleKey.Value)
                {
                    _view.Toggle();
                    e.Use();
                }
                if (e.type == EventType.KeyDown && e.keyCode == LobbyModule.DumpKey.Value && DebugState.Enabled)
                {
                    Native.UiDump.Run();
                    e.Use();
                }
                if (!_view.Open) return;

                _view.HandleInput(e);

                _draw ??= (Action<int>)DrawWindow;
                _view.Window = GUI.Window(WindowId, _view.Window, _draw, "Multiplayer Mégabonk");
            }
            catch (Exception ex) { Fail(ex); }
        }

        private static void DrawWindow(int id)
        {
            try { _view.Draw(); }
            catch (Exception ex) { Fail(ex); }
        }

        private static void Fail(Exception e)
        {
            _failed = true;
            Plugin.Log.LogError($"[LOBBY] salon desactive : {e}");
        }
    }
}
