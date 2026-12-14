using UnityEngine;

namespace MultiplayerMegabonk.Lobby
{
    /// <summary>
    /// Champ de saisie d'une ligne. GUI.TextField n'est pas utilisable ici : il passe par des methodes de
    /// TextEditor supprimees du build IL2CPP. Cliquer pour ecrire ; on ajoute et efface en fin de ligne.
    /// </summary>
    internal sealed class LobbyInput
    {
        private readonly int _max;
        private readonly string _allowed; // en plus des chiffres
        private readonly bool _letters;

        public string Text = "";
        public bool Focused;

        public LobbyInput(int max, bool letters, string allowed)
        {
            _max = max;
            _letters = letters;
            _allowed = allowed;
        }

        public void Draw(Rect rect)
        {
            if (GUI.Button(rect, Focused ? Text + "_" : Text)) Focused = true;
        }

        /// <summary>A appeler pour chaque touche enfoncee tant que le champ a le focus.</summary>
        public void HandleKey(Event e)
        {
            var key = e.keyCode;
            if (key == KeyCode.Escape || key == KeyCode.Return || key == KeyCode.KeypadEnter || key == KeyCode.Tab) Focused = false;
            else if (key == KeyCode.Backspace)
            {
                if (Text.Length > 0) Text = Text.Substring(0, Text.Length - 1);
            }
            else if (e.control && key == KeyCode.V) Set(GUIUtility.systemCopyBuffer);
            else Append(e.character);
            e.Use(); // la frappe ne doit pas agir sur une autre interface IMGUI
        }

        /// <summary>Remplace le contenu (collage, valeur memorisee) en ne gardant que les caracteres admis.</summary>
        public void Set(string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            Text = "";
            foreach (var c in value) Append(c);
        }

        private void Append(char c)
        {
            bool ok = (c >= '0' && c <= '9')
                      || (_letters && ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')))
                      || _allowed.IndexOf(c) >= 0;
            if (ok && Text.Length < _max) Text += c;
        }
    }
}
