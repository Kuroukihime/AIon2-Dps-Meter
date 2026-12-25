using AionDpsMeter.Services.Models;
using AionDpsMeter.UI.Utils;

namespace AionDpsMeter.UI.ViewModels;

public sealed class PlayerPreviewViewModel(
    PlayerRenderState player, PlayerStats stats, string score, IReadOnlyCollection<SkillStats> skills)
{
    public string Name { get; } = player.PlayerNameDisplay;
    public string Class { get; } = player.ClassName == player.PlayerNameDisplay ? "" : player.ClassName;
    public string Power { get; } = score.Length == 0 ? "" : $"{score} CP";
    public string? Icon { get; } = stats.ClassId is >= 11 and <= 19 ? $"/images/classes/{stats.ClassId}.png" : null;
    public string Dps { get; } = player.DpsFormatted;
    public string Damage { get; } = player.TotalDamageFormatted;
    public string Share { get; } = DamageFormatter.FormatRate(player.DamagePercentage);
    public string Duration { get; } = DamageFormatter.FormatDuration(stats.CombatDuration);
    public int HitCount { get; } = stats.HitCount;
    public string Crit { get; } = DamageFormatter.FormatRateRounded(stats.CriticalRate);
    public string Back { get; } = DamageFormatter.FormatRateRounded(stats.BackAttackRate);
    public string Front { get; } = DamageFormatter.FormatRateRounded(stats.FrontAttackRate);
    public string Perfect { get; } = DamageFormatter.FormatRateRounded(stats.PerfectRate);
    public string DoubleRate { get; } = DamageFormatter.FormatRateRounded(stats.DoubleDamageRate);
    public string Parry { get; } = DamageFormatter.FormatRateRounded(stats.ParryRate);

    private const int Limit = 10;
    public string SkillLabel { get; } = skills.Count > Limit ? $"Top {Limit} of {skills.Count} skills" : $"Skills · {skills.Count}";
    public SkillStatsViewModel[] Skills { get; } = skills.OrderByDescending(s => s.TotalDamage)
        .Take(Limit).Select(s => new SkillStatsViewModel(s)).ToArray();
}
