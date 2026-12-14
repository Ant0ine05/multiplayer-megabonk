using System.Collections.Generic;
using System.Reflection;
using MultiplayerMegabonk.Contracts;

namespace MultiplayerMegabonk.Safety
{
    /// <summary>
    /// Decide si les sauvegardes / scores / succes doivent etre bloques.
    /// Le blocage est VERROUILLE jusqu'au redemarrage du jeu : les gains coop restent en memoire,
    /// une sauvegarde solo faite apres la coop les ecrirait sur disque.
    /// Tant qu'aucune coop (ni triche de test) n'a eu lieu, tous les patchs sont des no-op.
    /// </summary>
    public static class SaveGuard
    {
        static readonly Dictionary<string, int> blocked = new Dictionary<string, int>();
        static bool latched;

        /// <summary>Nombre d'appels bloques depuis le lancement.</summary>
        public static int BlockedCalls { get; private set; }

        /// <summary>Patchs attendus mais non appliques (0 = protection complete).</summary>
        public static int MissingPatches { get; internal set; }

        public static bool Blocking
        {
            get
            {
                if (!latched && Coop.Active) Latch("partie coop active");
                return latched;
            }
        }

        public static void Latch(string reason)
        {
            if (latched) return;
            latched = true;
            Plugin.Log.LogWarning($"[SAFETY] saves/scores/succes bloques jusqu'au redemarrage du jeu ({reason})");
        }

        /// <summary>true = l'appel doit etre annule.</summary>
        internal static bool Block(MethodBase method)
        {
            if (!Blocking) return false;
            var key = $"{method.DeclaringType.Name}.{method.Name}";
            BlockedCalls++;
            blocked.TryGetValue(key, out var n);
            blocked[key] = n + 1;
            if (n == 0) Plugin.Log.LogInfo($"[SAFETY] bloque : {key}");
            return true;
        }

        public static int BlockedCount(string key) => blocked.TryGetValue(key, out var n) ? n : 0;
    }
}
