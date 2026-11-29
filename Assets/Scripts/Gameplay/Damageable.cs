namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Host-authoritative damage application for networked entities.
    /// </summary>
    public interface IDamageable
    {
        void ApplyDamage(int amount, ulong attackerClientId);
        int CurrentHealth { get; }
    }
}