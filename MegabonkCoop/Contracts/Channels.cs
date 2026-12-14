namespace MultiplayerMegabonk.Contracts
{
    /// <summary>Un canal par domaine : chaque objectif n'ecoute que le sien.</summary>
    public static class Channels
    {
        public const byte Session = 0;   // S4  lobby, seed, debut/fin de run
        public const byte Players = 1;   // S2  etat des joueurs (non fiable, ~20 Hz)
        public const byte Enemies = 2;   // S3  snapshots ennemis (non fiable)
        public const byte World   = 3;   // S5  coffres, shrines, pickups, xp
        public const byte Events  = 4;   // S5/S6 evenements fiables (mort, level-up, degats)
    }
}
