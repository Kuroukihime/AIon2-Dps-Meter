namespace AionDpsMeter.UI.ViewModels
{
    public sealed record PlayerRenderState
    {
        public long PlayerId { get; init; }
        public bool IsUser { get; init; }
        public string ClassId { get; init; } = string.Empty;
        public string ClassName { get; init; } = string.Empty;
        public string ServerName { get; init; } = string.Empty;

        public string PlayerNameDisplay { get; init; } = string.Empty;
        public string DeathsDisplay { get; init; } = string.Empty;

        public long TotalDamage { get; init; }
        public string TotalDamageFormatted { get; init; } = string.Empty;
        public string DpsFormatted { get; init; } = string.Empty;
        public double DamagePercentage { get; init; }
        public string CombatPower { get; init; } = string.Empty;
        public string IconUrl { get; init; } = string.Empty;
        public string? ClassIcon { get; init; }
        public double CriticalRate { get; init; }

        public double EffectivePercentage { get; init; }
    }
}
