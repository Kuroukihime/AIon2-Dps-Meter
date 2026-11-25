using AionDpsMeter.Core.Windowing;
using AionDpsMeter.Services.Services.Settings;
using AionDpsMeter.Services.Services.Timed;
using AionDpsMeter.UI.Services.Windowing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;


namespace AionDpsMeter.UI.Pages
{
    partial class SkillCdOverlay(IWindowManagerService windowManager, WindowHelper windowHelper, IAppSettingsService appSettingsService, [FromKeyedServices("SkillCdUpdate")] ITimedEventTracker skillCdTracker)
    {

        private bool IsEditable => windowHelper.IsSkillCdEdit;
        private int Count => skillCdTracker.Items.Count;
        private CancellationTokenSource? timerCts;
        private OverlaySettings settings = new();
        private IReadOnlyList<TimedItemState> displayedItems = Array.Empty<TimedItemState>();


        protected override void OnInitialized()
        {
            settings = appSettingsService.SkillCdOverlaySettings;

            appSettingsService.SettingsChanged += OnSettingsChanged;
            windowHelper.WindowStateUpdated += OnLiveStateChanged;


            timerCts = new CancellationTokenSource();
            _ = RunRefreshTimerAsync(timerCts.Token);
        }



        private async Task RunRefreshTimerAsync(CancellationToken cancellationToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));

            try
            {
                while (await timer.WaitForNextTickAsync(cancellationToken))
                {
                    var currentItems = skillCdTracker.Items.ToList();

                    displayedItems = settings.Order == OverlayOrderMode.Ascending
                        ? currentItems.OrderBy(i => i.TimeLeft).ToList()
                        : currentItems.OrderByDescending(i => i.TimeLeft).ToList();

                    await InvokeAsync(StateHasChanged);
                }
            }
            catch (OperationCanceledException)
            {

            }
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender) await InvokeAsync(StateHasChanged);
        }

        private void OnLiveStateChanged(object? sender, EventArgs e) =>
            InvokeAsync(StateHasChanged);


        private void OnSettingsChanged(object? sender, EventArgs e)
        {
            settings = appSettingsService.SkillCdOverlaySettings;
            InvokeAsync(StateHasChanged);
        }

        private void BeginDrag(MouseEventArgs _)
        {
            if (!IsEditable) return;
            windowManager.Drag(WindowKey.SkillCdOverlay);
        }

        private int GetOpacity(TimeSpan durationLeft)
        {
            if (durationLeft > TimeSpan.FromMilliseconds(100)) return 1;
            return 0;
        }

        private string ContainerStyle
        {
            get
            {
                if (!IsEditable) return string.Empty;

                var culture = System.Globalization.CultureInfo.InvariantCulture;
                var minHeight = settings.IconSize + 5;
                var minWidth = (settings.IconSize + 5) * 10;
                return $"min-height: {minHeight.ToString(culture)}px; min-width: {minWidth.ToString(culture)}px;";
            }
        }

        private string TrackStyle => "gap: 4px;";

        private string IconStyle =>
            $"width: {settings.IconSize.ToString(System.Globalization.CultureInfo.InvariantCulture)}px; " +
            $"height: {settings.IconSize.ToString(System.Globalization.CultureInfo.InvariantCulture)}px;";

        private string CdTextStyle =>
            $"font-size: { (settings.IconSize / 2).ToString("0", System.Globalization.CultureInfo.InvariantCulture)}px";

        private static string FormatTimeLeft(TimeSpan timeLeft)
        {
            var seconds = Math.Ceiling(Math.Max(0, timeLeft.TotalSeconds));
            return seconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        }


        public void Dispose()
        {
            appSettingsService.SettingsChanged -= OnSettingsChanged;
            windowHelper.WindowStateUpdated = OnLiveStateChanged;

            timerCts?.Cancel();
            timerCts?.Dispose();
            timerCts = null;
        }
    }
}
