namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Local-only pause gate for owner input during gameplay (does not freeze networked simulation).
    /// </summary>
    public static class GameplayPauseState
    {
        public static bool IsPaused { get; private set; }

        public static void SetPaused(bool paused)
        {
            IsPaused = paused;
        }
    }
}