using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerMegabonk.Lobby.Native
{
    /// <summary>
    /// Exploration (debug) : ecrit la hierarchie du menu principal dans BepInEx/ui_dump.txt.
    /// Lecture seule. Chaque lecture est protegee : un membre supprime du build ne fait perdre que sa ligne.
    /// </summary>
    internal static class UiDump
    {
        private const int SameNameLimit = 6; // les listes (personnages, succes...) sont abregees
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static void Run()
        {
            try
            {
                var menu = UnityEngine.Object.FindObjectOfType(Il2CppType.Of<MainMenu>())?.TryCast<MainMenu>();
                if (menu == null)
                {
                    Plugin.Log.LogWarning("[LOBBY] dump UI : MainMenu introuvable (a lancer depuis le menu principal)");
                    return;
                }

                var sb = new StringBuilder();
                sb.AppendLine($"# Dump UI du menu principal - {DateTime.Now:yyyy-MM-dd HH:mm} - ecran {Screen.width}x{Screen.height}");
                var roots = new List<Transform>();
                AddRoot(roots, menu.transform);

                sb.AppendLine().AppendLine("## Champs de MainMenu");
                Field(sb, roots, "btnPlay", () => menu.btnPlay.gameObject);
                Field(sb, roots, "btnShop", () => menu.btnShop);
                Field(sb, roots, "btnQuests", () => menu.btnQuests);
                Field(sb, roots, "btnUnlocks", () => menu.btnUnlocks);
                Field(sb, roots, "tabMenu", () => menu.tabMenu);
                Field(sb, roots, "tabCharacters", () => menu.tabCharacters);
                Field(sb, roots, "tabMaps", () => menu.tabMaps);
                Field(sb, roots, "tabShop", () => menu.tabShop);
                Field(sb, roots, "tabUnlocks", () => menu.tabUnlocks);
                Field(sb, roots, "tabLogs", () => menu.tabLogs);
                Field(sb, roots, "settings", () => menu.settings);
                Field(sb, roots, "credits", () => menu.credits);
                Field(sb, roots, "quests", () => menu.quests);
                Field(sb, roots, "leaderboards", () => menu.leaderboards);
                Field(sb, roots, "leaderboardsFull", () => menu.leaderboardsFull);
                Field(sb, roots, "quickQuests", () => menu.quickQuests);
                Field(sb, roots, "blockRaycastOverlay", () => menu.blockRaycastOverlay);
                Field(sb, roots, "currentTab", () => menu.currentTab);

                InputFields(sb);

                foreach (var root in roots)
                {
                    sb.AppendLine().AppendLine("## Hierarchie : " + root.name);
                    Walk(sb, root, 0);
                }

                var path = Path.Combine(Paths.BepInExRootPath, "ui_dump.txt");
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
                Plugin.Log.LogInfo($"[LOBBY] dump UI ecrit : {path} ({sb.Length / 1024} Ko)");
            }
            catch (Exception e) { Plugin.Log.LogError($"[LOBBY] dump UI en echec : {e}"); }
        }

        private static void AddRoot(List<Transform> roots, Transform t)
        {
            var root = t.root;
            foreach (var r in roots)
                if (r.GetInstanceID() == root.GetInstanceID()) return;
            roots.Add(root);
        }

        private static void Field(StringBuilder sb, List<Transform> roots, string name, Func<GameObject> get)
        {
            try
            {
                var go = get();
                if (go == null) { sb.AppendLine($"{name} = null"); return; }
                sb.AppendLine($"{name} = {PathOf(go.transform)}");
                AddRoot(roots, go.transform);
            }
            catch (Exception e) { sb.AppendLine($"{name} : illisible ({e.Message})"); }
        }

        /// <summary>Champs de saisie existants, prefabs non instancies compris : candidats au clonage.</summary>
        private static void InputFields(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("## Champs de saisie charges en memoire");
            Find(sb, "TMP_InputField", Il2CppType.Of<TMP_InputField>);
            Find(sb, "InputField", Il2CppType.Of<InputField>);
        }

        private static void Find(StringBuilder sb, string label, Func<Il2CppSystem.Type> type)
        {
            try
            {
                var found = Resources.FindObjectsOfTypeAll(type());
                sb.AppendLine($"{label} : {found.Length}");
                foreach (var obj in found)
                {
                    var c = obj.TryCast<Component>();
                    if (c != null) sb.AppendLine($"  {PathOf(c.transform)}");
                }
            }
            catch (Exception e) { sb.AppendLine($"{label} : recherche impossible ({e.Message})"); }
        }

        private static string PathOf(Transform t)
        {
            var path = t.name;
            for (var p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        private static void Walk(StringBuilder sb, Transform t, int depth)
        {
            var pad = new string(' ', depth * 2);
            try
            {
                var go = t.gameObject;
                sb.Append(pad).Append("- ").Append(go.name);
                if (!go.activeSelf) sb.Append(" [inactif]");
                sb.Append("  (").Append(PathOf(t)).AppendLine(")");
                Rect(sb, pad + "    ", t);
                Components(sb, pad + "    ", go);

                var seen = new Dictionary<string, int>();
                int skipped = 0;
                for (int i = 0; i < t.childCount; i++)
                {
                    var child = t.GetChild(i);
                    var key = child.name.Split('(')[0].Trim();
                    seen.TryGetValue(key, out int n);
                    seen[key] = n + 1;
                    if (n >= SameNameLimit) skipped++;
                    else Walk(sb, child, depth + 1);
                }
                if (skipped > 0) sb.Append(pad).AppendLine($"  ... {skipped} autres enfants de meme nom, non detailles");
            }
            catch (Exception e) { sb.Append(pad).AppendLine($"! noeud illisible : {e.Message}"); }
        }

        private static void Rect(StringBuilder sb, string pad, Transform t)
        {
            try
            {
                var r = t.TryCast<RectTransform>();
                if (r == null) return;
                sb.Append(pad).AppendLine(
                    $"rect: ancres {V(r.anchorMin)}-{V(r.anchorMax)} pivot {V(r.pivot)} pos {V(r.anchoredPosition)} " +
                    $"sizeDelta {V(r.sizeDelta)} taille {V(r.rect.size)} echelle {V(r.localScale)} index {t.GetSiblingIndex()}");
            }
            catch (Exception e) { sb.Append(pad).AppendLine($"rect illisible : {e.Message}"); }
        }

        private static void Components(StringBuilder sb, string pad, GameObject go)
        {
            try
            {
                foreach (var c in go.GetComponents(Il2CppType.Of<Component>()))
                {
                    if (c == null) { sb.Append(pad).AppendLine("+ (script manquant)"); continue; }
                    try
                    {
                        var type = c.GetIl2CppType().FullName;
                        if (type == "UnityEngine.RectTransform" || type == "UnityEngine.CanvasRenderer") continue;
                        sb.Append(pad).Append("+ ").Append(type);
                        var behaviour = c.TryCast<Behaviour>();
                        if (behaviour != null && !behaviour.enabled) sb.Append(" [desactive]");
                        Details(sb, c);
                        sb.AppendLine();
                    }
                    catch (Exception e) { sb.AppendLine($" ! {e.Message}"); }
                }
            }
            catch (Exception e) { sb.Append(pad).AppendLine($"composants illisibles : {e.Message}"); }
        }

        private static void Details(StringBuilder sb, Component c)
        {
            var text = c.TryCast<TMP_Text>();
            if (text != null)
            {
                Part(sb, () => $"texte \"{text.text.Replace("\n", "\\n")}\"");
                Part(sb, () => $"police {Name(text.font)} mat {Name(text.fontSharedMaterial)}");
                Part(sb, () => $"taille {F(text.fontSize)} auto {text.enableAutoSizing} align {text.alignment}");
                Part(sb, () => "couleur " + Hex(text.color));
                return;
            }

            var image = c.TryCast<Image>();
            if (image != null)
            {
                Part(sb, () => $"sprite {Name(image.sprite)} type {image.type}");
                Part(sb, () => $"couleur {Hex(image.color)} raycast {image.raycastTarget}");
                return;
            }

            var button = c.TryCast<Button>();
            if (button != null)
            {
                Part(sb, () => $"interactable {button.interactable} transition {button.transition} navigation {button.navigation.mode}");
                // les appels poses dans l'editeur survivent au clonage et a RemoveAllListeners
                Part(sb, () =>
                {
                    var calls = new List<string>();
                    var click = button.onClick;
                    for (int i = 0; i < click.GetPersistentEventCount(); i++)
                        calls.Add($"{Name(click.GetPersistentTarget(i))}.{click.GetPersistentMethodName(i)}");
                    return "onClick persistants [" + string.Join(", ", calls) + "]";
                });
                return;
            }

            var myButton = c.TryCast<MyButton>();
            if (myButton != null)
            {
                Part(sb, () => $"hoverScale {F(myButton.hoverScale)} scaleOnHover {Name(myButton.scaleOnHover)}");
                var normal = c.TryCast<MyButtonNormal>();
                if (normal != null)
                    Part(sb, () => $"fond {Name(normal.background)} defaut {Hex(normal.defaultColor)} survol {Hex(normal.hoverColor)}");
                return;
            }

            var layout = c.TryCast<HorizontalOrVerticalLayoutGroup>();
            if (layout != null)
            {
                Part(sb, () => $"espacement {F(layout.spacing)} align {layout.childAlignment}");
                Part(sb, () => $"marges g{layout.padding.left} d{layout.padding.right} h{layout.padding.top} b{layout.padding.bottom}");
                Part(sb, () => $"controle {layout.childControlWidth}/{layout.childControlHeight} etire {layout.childForceExpandWidth}/{layout.childForceExpandHeight}");
                return;
            }

            var grid = c.TryCast<GridLayoutGroup>();
            if (grid != null) Part(sb, () => $"cellule {V(grid.cellSize)} espacement {V(grid.spacing)}");
        }

        private static void Part(StringBuilder sb, Func<string> read)
        {
            try { sb.Append(" | ").Append(read()); }
            catch (Exception e) { sb.Append("?(").Append(e.GetType().Name).Append(')'); }
        }

        private static string Name(UnityEngine.Object o) => o == null ? "-" : o.name;
        private static string F(float f) => f.ToString("0.##", Inv);
        private static string V(Vector2 v) => $"({F(v.x)};{F(v.y)})";

        private static string Hex(Color c)
            => $"#{Byte(c.r):X2}{Byte(c.g):X2}{Byte(c.b):X2}{Byte(c.a):X2}";

        private static int Byte(float f) => (int)Math.Round(Math.Clamp(f, 0f, 1f) * 255f);
    }
}
