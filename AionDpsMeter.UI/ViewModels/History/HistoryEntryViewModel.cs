using AionDpsMeter.Services.Services.Session;
using AionDpsMeter.UI.Utils;

namespace AionDpsMeter.UI.ViewModels.History;

public sealed class HistoryEntryViewModel(HistorySessionListItem session)
{
    public HistorySessionListItem Session => session;
    public Guid SessionId => session.SessionId;
    public string TargetName => string.IsNullOrEmpty(session.TargetName) ? $"Mob #{session.TargetId}" : session.TargetName;
    public string DateDisplay => session.SessionEnd.ToString("dd MMM yyyy · HH:mm:ss");
    public string Duration => DamageFormatter.FormatDuration(session.Duration);
    public bool IsCompleted => session.State == SessionState.Completed;
    public string TotalDamageDisplay => DamageFormatter.Format(session.TotalDamage);
    public string PartyDps => session.Duration > TimeSpan.Zero
        ? DamageFormatter.Format(session.TotalDamage / session.Duration.TotalSeconds)
        : "—";
    public string PersonalDps => session.CurrentPlayerDps is double dps ? DamageFormatter.Format(dps) : "—";
}
