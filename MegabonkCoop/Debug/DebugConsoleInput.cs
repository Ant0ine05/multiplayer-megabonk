using UnityEngine;

namespace MultiplayerMegabonk.Debug
{
    /// <summary>Ligne de commande minimale (Inser), dessinee en IMGUI.</summary>
    internal static class DebugConsoleInput
    {
        public static bool Open { get; private set; }
        static string buffer = "";
        static string last = "Tape /help puis Entree";

        public static void Close() { Open = false; buffer = ""; }
        public static void Toggle() { if (Open) Close(); else { Open = true; buffer = "/"; } }

        public static void HandleKey(Event e)
        {
            if (e.keyCode == KeyCode.Escape) Close();
            else if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                if (buffer.Length > 1) last = DebugCommands.Run(buffer);
                buffer = "/";
            }
            else if (e.keyCode == KeyCode.Backspace)
            {
                if (buffer.Length > 0) buffer = buffer.Substring(0, buffer.Length - 1);
            }
            else if (e.character >= ' ') buffer += e.character;
            e.Use();
        }

        public static void Draw(float y)
        {
            if (!Open) return;
            GUI.Box(new Rect(10, y, 620, 50), "");
            GUI.Label(new Rect(18, y + 4, 610, 22), "> " + buffer + "_");
            GUI.Label(new Rect(18, y + 26, 610, 22), last);
        }
    }
}
