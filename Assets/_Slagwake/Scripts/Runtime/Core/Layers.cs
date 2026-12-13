namespace Slagwake
{
    /// <summary>Physics layers. The editor builder names them in the Tag Manager; keep both in step.</summary>
    public static class Layers
    {
        public const int Player = 8;
        public const int Enemy = 9;
        public const int Projectile = 10;
        /// <summary>First-person arms and weapons: drawn by the overlay camera only, never hit by anything.</summary>
        public const int Viewmodel = 11;

        public const int PlayerShots = ~((1 << Player) | (1 << Projectile) | (1 << Viewmodel));
        public const int EnemyShots = ~((1 << Enemy) | (1 << Projectile) | (1 << Viewmodel));
    }
}
