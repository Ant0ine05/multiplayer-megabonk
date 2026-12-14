namespace MultiplayerMegabonk.Contracts
{
    /// <summary>
    /// Point d'acces global. REGLE : si Session est null ou inactive, tous les patchs
    /// doivent etre des no-op (le jeu reste 100 % solo).
    /// </summary>
    public static class Coop
    {
        public static ICoopSession Session;       // renseigne par S4
        public static IPlayerRegistry Players;    // renseigne par S2
        public static INetControl Net;            // renseigne par S1

        public static bool Active => Session != null && Session.Active;
        public static bool IsHost => Active && Session.IsHost;
        public static bool IsClient => Active && !Session.IsHost;
    }
}
