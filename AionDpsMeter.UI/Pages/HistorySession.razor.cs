using AionDpsMeter.Services.Models;
using AionDpsMeter.Services.Services.Session;
using AionDpsMeter.Services.Services.Settings;
using AionDpsMeter.UI.Utils;
using AionDpsMeter.UI.ViewModels;
using AionDpsMeter.UI.ViewModels.History;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace AionDpsMeter.UI.Pages;

public partial class HistorySession(CombatSessionManager sessions, IAppSettingsService settings,
    ILogger<HistorySession> logger) : IDisposable
{
    [Parameter, EditorRequired] public HistoryEntryViewModel Entry { get; set; } = null!;
    [Parameter, EditorRequired] public EventCallback<PlayerDetailsWindow> ShowDetails { get; set; }
    [Parameter] public bool IsPreview { get; set; }

    private List<PlayerStats> players = [];
    private PlayerStats? hovered;
    private PlayerStats? Focused => hovered ?? players.Find(p => p.IsUser) ?? players.FirstOrDefault();
    private string copyLabel = "Copy DPS";
    private string? message;
    private bool opening;
    private bool disposed;

    public void Dispose() => disposed = true;

    protected override void OnParametersSet()
    {
        players = Entry.Session.PlayerStats.Where(p => p.IsUser || p.IsIdentified || p.DamagePercentage > 1)
            .OrderByDescending(p => p.TotalDamage).ToList();
        if (hovered != null) hovered = players.Find(p => p.PlayerId == hovered.PlayerId);
    }

    private string Name(PlayerStats player) => settings.IsNicknameHidden
        ? NicknameObfuscator.Mask(player.PlayerName) : player.PlayerName;

    private async Task Copy()
    {
        try
        {
            System.Windows.Clipboard.SetText(CopyDpsFormatter.Format(Entry.Session.PlayerStats));
            copyLabel = "Copied";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            copyLabel = "Retry copy";
        }
        await Task.Delay(1500);
        copyLabel = "Copy DPS";
    }

    private async Task OpenPlayer(PlayerStats player)
    {
        if (opening) return;
        opening = true;
        message = "Loading player details…";
        try
        {
            var id = Entry.SessionId;
            var snapshot = await Task.Run(() => sessions.GetHistorySession(id));
            if (disposed) return;
            var details = snapshot == null ? null : new HistorySessionViewModel(snapshot, settings)
                .Players.FirstOrDefault(p => p.PlayerId == player.PlayerId);
            if (details == null)
            {
                message = "Player details are no longer available. Refresh history.";
                return;
            }

            await ShowDetails.InvokeAsync(new PlayerDetailsWindow
            {
                DataContext = PlayerDetailsViewModel.FromSnapshot(details, settings, Entry.TargetName)
            });
            message = null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to open player details for {SessionId}", Entry.SessionId);
            message = "Couldn’t open player details. Try again.";
        }
        finally
        {
            opening = false;
        }
    }
}
