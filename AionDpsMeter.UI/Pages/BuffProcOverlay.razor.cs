using AionDpsMeter.Core.Windowing;
using AionDpsMeter.Services.Services.Session;
using AionDpsMeter.Services.Services.Settings;
using AionDpsMeter.UI.Services.Windowing;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using System.Text.RegularExpressions;

namespace AionDpsMeter.UI.Pages
{
    partial class BuffProcOverlay(IWindowManagerService windowManager, WindowHelper windowHelper, IAppSettingsService settingsService, IPlayerBuffStackTracker buffStackTracker) : IDisposable
    {
        private const string DefaultColor = "#A814B5";
        private static readonly Regex HexColorRegex = new("^#([0-9a-fA-F]{3}|[0-9a-fA-F]{4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$", RegexOptions.Compiled);

        private bool isBuffActive;
        private bool isBuffExpiring;

        [Parameter]
        public string Color { get; set; } = DefaultColor;

        [Parameter]
        public string? TexturePath { get; set; }

        private static readonly Regex SafeUrlRegex = new(@"^[\w\-./:%]+$", RegexOptions.Compiled);

        private string RootStyle
        {
            get
            {
                var style = $"--proc-color:{SafeColor};";
                if (!string.IsNullOrWhiteSpace(TexturePath) && SafeUrlRegex.IsMatch(TexturePath.Trim()))
                    style += $"--proc-texture:url('{TexturePath.Trim()}');";
                return style;
            }
        }

        private string SafeColor => !string.IsNullOrWhiteSpace(Color) && HexColorRegex.IsMatch(Color.Trim())
            ? Color.Trim().ToUpperInvariant()
            : DefaultColor;

        private bool IsEditable => windowHelper.IsBuffProcEdit;

        private bool ShouldShowOverlay => IsEditable || isBuffActive;

        private bool PulseEnabled => settingsService.InsigniaProcOverlaySettings.PulseEnabled;

        private int? TrackedBuffId => buffStackTracker.TrackedBuffId;

        protected override void OnInitialized()
        {
            Color = settingsService.InsigniaProcOverlaySettings.Color;
            SyncStateFromTracker();

            buffStackTracker.BuffActivated += OnBuffActivated;
            buffStackTracker.BuffDeactivated += OnBuffDeactivated;
            buffStackTracker.BuffExpiring += OnBuffExpiring;
            buffStackTracker.StateChanged += OnBuffTrackerStateChanged;
            settingsService.SettingsChanged += OnSettingsChanged;
            windowHelper.WindowStateUpdated += OnWindowStateUpdated;
        }

        private void OnBuffActivated(object? sender, int buffId)
        {
            if (TrackedBuffId is not int trackedBuffId || buffId != trackedBuffId) return;
            isBuffActive = true;
            InvokeAsync(StateHasChanged);
        }

        private void OnBuffDeactivated(object? sender, int buffId)
        {
            if (TrackedBuffId is not int trackedBuffId || buffId != trackedBuffId) return;
            isBuffActive = false;
            isBuffExpiring = false;
            InvokeAsync(StateHasChanged);
        }

        private void OnBuffExpiring(object? sender, int buffId)
        {
            if (TrackedBuffId is not int trackedBuffId || buffId != trackedBuffId) return;
            isBuffExpiring = true;
            InvokeAsync(StateHasChanged);
        }

        private void OnBuffTrackerStateChanged(object? sender, EventArgs e)
        {
            SyncStateFromTracker();
            InvokeAsync(StateHasChanged);
        }

        private void OnSettingsChanged(object? sender, EventArgs e)
        {
            Color = settingsService.InsigniaProcOverlaySettings.Color;
            SyncStateFromTracker();
            InvokeAsync(StateHasChanged);
        }

        private void SyncStateFromTracker()
        {
            var trackedBuffId = TrackedBuffId;
            if (trackedBuffId is null)
            {
                isBuffActive = false;
                isBuffExpiring = false;
                return;
            }

            var state = buffStackTracker.BuffsAtOrAboveThreshold.FirstOrDefault(b => b.BuffId == trackedBuffId.Value);
            isBuffActive = state is not null;

            if (!isBuffActive || buffStackTracker.ExpiringThreshold <= TimeSpan.Zero)
            {
                isBuffExpiring = false;
                return;
            }

            isBuffExpiring = state.Casts.Any(c => c.TimeLeft <= buffStackTracker.ExpiringThreshold && c.TimeLeft > buffStackTracker.ActiveThreshold);
        }

        private void OnWindowStateUpdated(object? sender, EventArgs e)
        {
            InvokeAsync(StateHasChanged);
        }

        private void BeginDrag(MouseEventArgs _)
        {
            if (!IsEditable) return;
            windowManager.Drag(WindowKey.BuffProcOverlay);
        }

        public void Dispose()
        {
            buffStackTracker.BuffActivated -= OnBuffActivated;
            buffStackTracker.BuffDeactivated -= OnBuffDeactivated;
            buffStackTracker.BuffExpiring -= OnBuffExpiring;
            buffStackTracker.StateChanged -= OnBuffTrackerStateChanged;
            settingsService.SettingsChanged -= OnSettingsChanged;
            windowHelper.WindowStateUpdated -= OnWindowStateUpdated;
        }
    }
}
