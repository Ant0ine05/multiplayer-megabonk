using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace MultiplayerMegabonk.Session
{
    /// <summary>Boucle de la session et touches de commande (Win32 : le csproj ne reference pas le module Input).</summary>
    public class SessionBehaviour : MonoBehaviour
    {
        private const int F1 = 0x70, F2 = 0x71, F3 = 0x72, F4 = 0x73; // F6-F11 : S1
        private readonly bool[] down = new bool[4];

        public SessionBehaviour(IntPtr ptr) : base(ptr) { }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        private void Update()
        {
            var session = SessionModule.Current;
            if (session == null) return;
            try
            {
                if (Pressed(0, F1)) session.Host();
                if (Pressed(1, F2)) session.Join();
                if (Pressed(2, F3)) session.StartSimulatedRun();
                if (Pressed(3, F4)) session.Leave();
                session.Tick();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"[SESSION] {e}");
            }
        }

        private bool Pressed(int slot, int key)
        {
            bool now = Application.isFocused && (GetAsyncKeyState(key) & 0x8000) != 0;
            bool edge = now && !down[slot];
            down[slot] = now;
            return edge;
        }
    }
}
