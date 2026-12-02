
using AionDpsMeter.Core.Windowing;
using AionDpsMeter.Services.Services.Session;
using AionDpsMeter.Services.Services.Settings;
using AionDpsMeter.UI.Services.Windowing;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using System.Text.RegularExpressions;
using System.Threading;

namespace AionDpsMeter.UI.Pages
{
    partial class BuffProcOverlay(
        IWindowManagerService windowManager,
        WindowHelper windowHelper,
        IAppSettingsService settingsService,
        IPlayerBuffStackTracker buffStackTracker) : IDisposable
    {
        private const string DefaultColor = "#A814B5";

        private static readonly Regex HexColorRegex = new(
            "^#([0-9a-fA-F]{3}|[0-9a-fA-F]{4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$",
            RegexOptions.Compiled);

        private static readonly Regex SafeUrlRegex = new(
            @"^[\w\-./:%]+$",
            RegexOptions.Compiled);

        private bool isBuffActive;
        private bool isBuffExpiring;
        private double procProgressPercent;
        private CancellationTokenSource? refreshCts;

        [Parameter]
        public string Color { get; set; } = DefaultColor;

        [Parameter]
        public string? TexturePath { get; set; }

        private string RootStyle
        {
            get
            {
                var style = $"--proc-color:{SafeColor};";

                if (!string.IsNullOrWhiteSpace(TexturePath) &&
                    SafeUrlRegex.IsMatch(TexturePath.Trim()))
                {
                    style += $"--proc-texture:url('{TexturePath.Trim()}');";
                }

                return style;
            }
        }

        private string SafeColor =>
            !string.IsNullOrWhiteSpace(Color) &&
            HexColorRegex.IsMatch(Color.Trim())
                ? Color.Trim().ToUpperInvariant()
                : DefaultColor;

        private bool IsEditable => windowHelper.IsBuffProcEdit;

        private bool ShouldShowOverlay => IsEditable || isBuffActive;

        private bool PulseEnabled =>
            settingsService.InsigniaProcOverlaySettings.PulseEnabled;

        private bool TimeBarEnabled =>
            settingsService.InsigniaProcOverlaySettings.TimeBarEnabled;

        private string ProcTimeStyle =>
            $"--proc-time-progress:{procProgressPercent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}%;";

        private int? TrackedBuffId => buffStackTracker.TrackedBuffId;

        protected override void OnInitialized()
        {
            Color = settingsService.InsigniaProcOverlaySettings.Color;

            buffStackTracker.BuffActivated += OnBuffChanged;
            buffStackTracker.BuffDeactivated += OnBuffChanged;
            buffStackTracker.BuffExpiring += OnBuffChanged;
            buffStackTracker.StateChanged += OnBuffTrackerStateChanged;

            settingsService.SettingsChanged += OnSettingsChanged;
            windowHelper.WindowStateUpdated += OnWindowStateUpdated;

            refreshCts = new CancellationTokenSource();
            _ = RunRefreshTimerAsync(refreshCts.Token);

            SyncStateFromTracker();
        }

        private async Task RunRefreshTimerAsync(CancellationToken cancellationToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));

            try
            {
                while (await timer.WaitForNextTickAsync(cancellationToken))
                {
                    await InvokeAsync(() =>
                    {
                        if (!isBuffActive)
                        {
                            return;
                        }

                        SyncStateFromTracker();
                        StateHasChanged();
                    });
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

      
        private void OnBuffChanged(object? sender, int buffId)
        {
            if (TrackedBuffId is not int trackedBuffId ||
                buffId != trackedBuffId)
            {
                return;
            }

            RefreshFromTracker();
        }

        private void OnBuffTrackerStateChanged(object? sender, EventArgs e)
        {
            RefreshFromTracker();
        }

        private void RefreshFromTracker()
        {
            _ = InvokeAsync(() =>
            {
                SyncStateFromTracker();
                StateHasChanged();
            });
        }

        private void OnSettingsChanged(object? sender, EventArgs e)
        {
            _ = InvokeAsync(() =>
            {
                Color = settingsService.InsigniaProcOverlaySettings.Color;

                SyncStateFromTracker();
                StateHasChanged();
            });
        }

        private void SyncStateFromTracker()
        {
            var trackedBuffId = TrackedBuffId;

            if (trackedBuffId is null)
            {
                isBuffActive = false;
                isBuffExpiring = false;
                procProgressPercent = 0;
                return;
            }

            var state = buffStackTracker.BuffsAtOrAboveThreshold
                .FirstOrDefault(b => b.BuffId == trackedBuffId.Value);

            isBuffActive = state is not null;

            if (!isBuffActive)
            {
                procProgressPercent = 0;
            }
            else
            {
                var maxRatio = state!.Casts
                    .Where(c => c.CastDuration > TimeSpan.Zero)
                    .Select(c => c.TimeLeft.TotalMilliseconds / c.CastDuration.TotalMilliseconds)
                    .DefaultIfEmpty(0)
                    .Max();

                procProgressPercent = Math.Clamp(maxRatio * 100d, 0d, 100d);
            }

            if (!isBuffActive ||
                buffStackTracker.ExpiringThreshold <= TimeSpan.Zero)
            {
                isBuffExpiring = false;
                return;
            }

            isBuffExpiring = state!.Casts.Any(c =>
                c.TimeLeft <= buffStackTracker.ExpiringThreshold &&
                c.TimeLeft > buffStackTracker.ActiveThreshold);
        }

        private void OnWindowStateUpdated(object? sender, EventArgs e)
        {
            _ = InvokeAsync(StateHasChanged);
        }

        private void BeginDrag(MouseEventArgs _)
        {
            if (!IsEditable)
                return;

            windowManager.Drag(WindowKey.BuffProcOverlay);
        }

        public void Dispose()
        {
            buffStackTracker.BuffActivated -= OnBuffChanged;
            buffStackTracker.BuffDeactivated -= OnBuffChanged;
            buffStackTracker.BuffExpiring -= OnBuffChanged;
            buffStackTracker.StateChanged -= OnBuffTrackerStateChanged;

            settingsService.SettingsChanged -= OnSettingsChanged;
            windowHelper.WindowStateUpdated -= OnWindowStateUpdated;

            refreshCts?.Cancel();
            refreshCts?.Dispose();
            refreshCts = null;
        }
    }
}
