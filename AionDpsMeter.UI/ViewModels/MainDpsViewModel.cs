using AionDpsMeter.Services.Services.Session;
using AionDpsMeter.Services.Services.Settings;
using AionDpsMeter.Services.Services.Update;
using AionDpsMeter.Core.Windowing;
using AionDpsMeter.UI.Services.Windowing;
using AionDpsMeter.UI.Utils;
using Microsoft.AspNetCore.Components.Web;
using System.Collections.Concurrent;

namespace AionDpsMeter.UI.ViewModels
{
    public class MainDpsViewModel : IDisposable
    {
        private readonly CombatSessionManager sessionManager;
        private readonly IAppSettingsService settingsService;
        private readonly UpdateCheckerService updateChecker;
        private readonly IWindowManagerService windowManager;
        private readonly WindowHelper windowHelper;

        private bool _dragging;
        private int _pendingPing = -1;

        public List<PlayerRenderState> Players = new();

        public string CombatDuration = "00:00";
        public string TotalRaidDamageFormatted = "0/s";
        public string PingDisplay = "-- ms";
        public string PingColor = "#888888";
        public int PingLevel = 0;

        public bool HasActiveTarget;
        public string ActiveTargetName = string.Empty;
        public string ActiveTargetHpDisplay = string.Empty;
        public double ActiveTargetHpPercentage;

        public bool UpdateAvailable;
        public string UpdateVersionText = string.Empty;

        public double RowScale = 1.0;

        private readonly ConcurrentDictionary<string, string> _iconCache = new(StringComparer.OrdinalIgnoreCase);

        private PeriodicTimer? _refreshTimer;
        private CancellationTokenSource _cts = new();

        private readonly Func<Task> onStateChanged;

        public MainDpsViewModel(CombatSessionManager sessionManager, IAppSettingsService settingsService, UpdateCheckerService updateChecker, IWindowManagerService windowManager, WindowHelper windowHelper, Func<Task> onStateChanged)
        {
            this.sessionManager = sessionManager;
            this.settingsService = settingsService;
            this.updateChecker = updateChecker;
            this.windowManager = windowManager;
            this.windowHelper = windowHelper;
            this.onStateChanged = onStateChanged;
        }

        public void Initialize()
        {
            sessionManager.PingUpdated += OnPingUpdated;
            settingsService.SettingsChanged += OnSettingsChanged;

            RowScale = settingsService.PlayerRowScale > 0 ? settingsService.PlayerRowScale : 1.0;

            _ = CheckForUpdatesAsync();

            _refreshTimer = new PeriodicTimer(UiRefresh.Interval);
            _ = UpdateLoopAsync();
        }
        private async Task UpdateLoopAsync()
        {
            try
            {
                while (await _refreshTimer!.WaitForNextTickAsync(_cts.Token))
                {
                    if (!_dragging && UpdateData())
                        await onStateChanged();
                }
            }
            catch (OperationCanceledException) { }
        }

        public string OpacityStyle => FormattableString.Invariant($"opacity:{settingsService.WindowOpacity};");

        private bool UpdateData()
        {
            var ping = Interlocked.Exchange(ref _pendingPing, -1);
            bool changed = ping >= 0 && PingDisplay != $"{ping} ms";
            if (changed)
            {
                PingDisplay = $"{ping} ms";
                (PingColor, PingLevel) = ping < 60 ? ("#4EC9B0", 3)
                    : ping < 120 ? ("#DCDCAA", 2) : ("#F44747", 1);
            }

            var duration = sessionManager.GetCombatDuration();
            var time = duration.ToString(@"mm\:ss");
            var target = sessionManager.GetActiveTargetInfo();
            var hp = target is { HpTotal: > 0 } ? (double)target.HpCurrent / target.HpTotal * 100 : 0;
            var hpText = target is { HpTotal: > 0 }
                ? $"{DamageFormatter.Format(target.HpCurrent)} / {DamageFormatter.Format(target.HpTotal)}"
                : string.Empty;
            var name = target?.Name ?? string.Empty;
            changed |= CombatDuration != time || HasActiveTarget != (target != null) ||
                ActiveTargetName != name || ActiveTargetHpPercentage != hp || ActiveTargetHpDisplay != hpText;
            CombatDuration = time;
            HasActiveTarget = target != null;
            ActiveTargetName = name;
            ActiveTargetHpPercentage = hp;
            ActiveTargetHpDisplay = hpText;

            // GetPlayerStats already returns rows in descending damage order.
            var stats = sessionManager.PlayerStats;
            var partyDps = duration.TotalSeconds > 0 ? stats.Sum(s => s.TotalDamage) / duration.TotalSeconds : 0;
            var raid = $"{DamageFormatter.Format(partyDps)}/s";
            changed |= TotalRaidDamageFormatted != raid;
            TotalRaidDamageFormatted = raid;

            var hideNames = settingsService.IsNicknameHidden;
            var showDeaths = settingsService.ShowPlayerDeaths;
            var relative = settingsService.RelativeProgressBar;
            var rows = new List<PlayerRenderState>(stats.Count);
            long topDamage = 0;
            foreach (var stat in stats)
            {
                if (!stat.IsIdentified && stat.DamagePercentage <= 1) continue;
                if (rows.Count == 0) topDamage = stat.TotalDamage;
                rows.Add(new PlayerRenderState
                {
                    PlayerId = stat.PlayerId,
                    IsUser = stat.IsUser,
                    ClassId = stat.ClassId.ToString(),
                    TotalDamage = stat.TotalDamage,
                    TotalDamageFormatted = DamageFormatter.Format(stat.TotalDamage),
                    DpsFormatted = DamageFormatter.Format(stat.DamagePerSecond),
                    DamagePercentage = stat.DamagePercentage,
                    CombatPower = DamageFormatter.Format(stat.CombatPower),
                    IconUrl = ResolveClassIconUrl(stat.ClassId),
                    ClassName = stat.ClassName,
                    ServerName = stat.ServerName,
                    ClassIcon = stat.ClassIcon,
                    CriticalRate = stat.CriticalRate,
                    PlayerNameDisplay = hideNames ? stat.ClassName : stat.PlayerName,
                    DeathsDisplay = showDeaths && stat.PlayerDeaths > 0 ? $"💀 {stat.PlayerDeaths}" : string.Empty,
                    EffectivePercentage = relative && topDamage > 0
                        ? 100.0 * stat.TotalDamage / topDamage : stat.DamagePercentage
                });
            }

            if (Players.SequenceEqual(rows)) return changed;
            Players = rows;
            return true;
        }

        private async Task CheckForUpdatesAsync()
        {
            var release = await updateChecker.CheckForUpdateAsync();
            if (release is not null)
            {
                UpdateVersionText = $"New version available: {release.Name}";
                UpdateAvailable = true;
                await onStateChanged.Invoke();
            }
        }

        private void OnPingUpdated(object? sender, int pingMs) =>
            Interlocked.Exchange(ref _pendingPing, pingMs);

        private void OnSettingsChanged(object? sender, EventArgs e)
        {
            RowScale = settingsService.PlayerRowScale > 0 ? settingsService.PlayerRowScale : 1.0;
            onStateChanged.Invoke();
        }

        private string ResolveClassIconUrl(int classId)
        {
            string key = classId.ToString();
            if (_iconCache.TryGetValue(key, out var cached)) return cached;

            string resolved = $"/images/classes/{classId}.png";
            _iconCache[key] = resolved;
            return resolved;
        }

        public string GetPlayerRowClass(PlayerRenderState player)
        {
            if (!settingsService.UseClassColors)
            {
                return player.IsUser ? "is-me" : "player-color ";
            }
            else
            {
                return $"dps-class-{player.ClassId}";
            }
        }

        public string GetCurrentPlayerNameStyle(PlayerRenderState player)
        {
            if (!player.IsUser)
                return string.Empty;

            var mode = (settingsService.CurrentPlayerNameStyleMode ?? "default").Trim().ToLowerInvariant();
            if (mode == "color")
            {
                return $"color:{settingsService.CurrentPlayerNameColor};";
            }

            if (mode == "gradient")
            {
                return $"display:inline-block;background-image:linear-gradient(90deg,{settingsService.CurrentPlayerNameGradientColor1} 0%,{settingsService.CurrentPlayerNameGradientColor2} 45%,{settingsService.CurrentPlayerNameGradientColor1} 100%);background-size:200% 100%;background-position:0% 50%;background-repeat:repeat;background-clip:text;-webkit-background-clip:text;color:transparent;-webkit-text-fill-color:transparent;text-shadow:none;animation:player-gradient-flow 2.4s linear infinite;";
            }

            return string.Empty;
        }

        public string GetBarTransform(double percentage) =>
            FormattableString.Invariant($"transform:scaleX({ClampPercent(percentage) / 100:0.####});");

        public string GetPlayerProgressStyle(PlayerRenderState player) =>
            GetCurrentPlayerBarStyle(player) + GetBarTransform(player.EffectivePercentage);

        private string GetCurrentPlayerBarStyle(PlayerRenderState player)
        {
            if (!player.IsUser)
                return string.Empty;

            var mode = (settingsService.CurrentPlayerBarStyleMode ?? "default").Trim().ToLowerInvariant();
            if (mode == "color")
            {
                return $"background:{settingsService.CurrentPlayerBarColor};";
            }

            if (mode == "gradient")
            {
                return $"background-image:linear-gradient(90deg, {settingsService.CurrentPlayerBarGradientColor1} 0%, {settingsService.CurrentPlayerBarGradientColor2} 50%, {settingsService.CurrentPlayerBarGradientColor1} 100%);background-size:200% 100%;background-position:200% 0%;animation:player-gradient-flow 2.8s linear infinite;";
            }

            return string.Empty;
        }

        public string GetIsUserClass(PlayerRenderState player)
        {
            if (!settingsService.UseClassColors) return string.Empty;
            return player.IsUser ? "is-me-border" : string.Empty;
        }

        //public string GetProgressClass(PlayerRenderState player) => $"dps-class-{player.ClassId}";
        public string GetCombatScoreDisplay(PlayerRenderState player) => (string.IsNullOrWhiteSpace(player.CombatPower) || player.CombatPower == "0") ? "" : player.CombatPower;
        public double ClampPercent(double value) => Math.Max(0, Math.Min(100, value));

        public string GetRowScaleStyle() => RowScale != 1.0
            ? $"zoom:{RowScale.ToString(System.Globalization.CultureInfo.InvariantCulture)};"
            : string.Empty;

        public void BeginDrag(MouseEventArgs args)
        {
            if (args.Button != 0 || _dragging) return;
            // WPF DragMove runs a nested message loop until the mouse is released.
            _dragging = true;
            try { windowManager.Drag(WindowKey.Main); }
            finally { _dragging = false; }
        }

        public void OpenHistory() => windowHelper.OpenHistory();
        public void OpenStatEffCalc() => windowHelper.OpenStatEff();
        public void OpenWhatsNew() => windowHelper.OpenWhatsNewWindow();

        public void OpenSettings() => windowHelper.OpenSettings();
        public void Minimize() => windowManager.Minimize(WindowKey.Main);
        public void Close() => windowManager.CloseApplication();
        public void DismissUpdate() { UpdateAvailable = false; onStateChanged.Invoke(); }
        internal PlayerPreviewViewModel? GetPlayerPreview(long playerId)
        {
            var player = Players.FirstOrDefault(p => p.PlayerId == playerId);
            if (player == null) return null;
            var stats = sessionManager.PlayerStats.FirstOrDefault(p => p.PlayerId == playerId);
            return stats == null ? null : new PlayerPreviewViewModel(player, stats,
                GetCombatScoreDisplay(player), sessionManager.GetPlayerSkillStats(player.PlayerId));
        }

        public void OpenPlayerDetails(PlayerRenderState player) => windowHelper.OpenPlayerDetails(player);

        public void Dispose()
        {
            _cts.Cancel();
            _cts.Dispose();
            _refreshTimer?.Dispose();
            sessionManager.PingUpdated -= OnPingUpdated;
            settingsService.SettingsChanged -= OnSettingsChanged;
        }

    }
}
