using AionDpsMeter.Core.Models;
using AionDpsMeter.Services.Models;
using AionDpsMeter.Services.Services.Session;
using AionDpsMeter.Services.Services.Settings;
using AionDpsMeter.UI.Utils;
using AionDpsMeter.UI.ViewModels.History;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Windows.Threading;

namespace AionDpsMeter.UI.ViewModels
{
    public sealed partial class PlayerDetailsViewModel : ViewModelBase, IDisposable
    {
        private readonly CombatSessionManager? _sessionManager;
        private readonly IAppSettingsService _settingsService;
        private readonly long _playerId;
        private readonly string? _playerIcon;
        private readonly string? _classIcon;
        private readonly DispatcherTimer? _updateTimer;
        public event Action? Updated;
        public IReadOnlyList<PlayerDamage> Hits { get; private set; } = [];
        public IReadOnlyList<BuffEvent> BuffEvents { get; private set; } = [];

        public int ClassId { get; private set; }
        public bool IsSnapshot { get; }

        [ObservableProperty] private ObservableCollection<SkillStatsViewModel> _skills = new();
        [ObservableProperty] private ObservableCollection<CombatLogEntryViewModel> _combatLog = new();
        [ObservableProperty] private ObservableCollection<CombatLogEntryViewModel> _filteredCombatLog = new();
        private ObservableCollection<CombatLogSkillFilterItem> _combatLogSkills = new();
        private CombatLogSkillFilterItem? _selectedCombatLogSkill;
        [ObservableProperty] private bool _filterCriticalHits;
        [ObservableProperty] private bool _filterBackAttacks;
        [ObservableProperty] private bool _filterFrontAttacks;
        [ObservableProperty] private bool _filterPerfectHits;
        [ObservableProperty] private bool _filterDoubleDamageHits;
        [ObservableProperty] private ObservableCollection<BuffStatsViewModel> _buffs = new();
        [ObservableProperty] private string _playerNameDisplay;
        [ObservableProperty] private string _classNameDisplay = string.Empty;
        [ObservableProperty] private string? _playerIconDisplay;
        [ObservableProperty] private string? _classIconDisplay;
        [ObservableProperty] private string? _combatPower;

        // Summary stats
        [ObservableProperty] private string _totalDamageDisplay = "0";
        [ObservableProperty] private string _dpsDisplay = "0";
        [ObservableProperty] private int _totalHits;
        [ObservableProperty] private string _criticalRateDisplay = "0%";
        [ObservableProperty] private string _backAttackRateDisplay = "0%";
        [ObservableProperty] private string _frontAttackRateDisplay = "0%";
        [ObservableProperty] private string _perfectRateDisplay = "0%";
        [ObservableProperty] private string _doubleDamageRateDisplay = "0%";
        [ObservableProperty] private string _parryRateDisplay = "0%";
        [ObservableProperty] private string _damageContributionDisplay = "0%";
        [ObservableProperty] private string _combatDurationDisplay = "00:00";
        [ObservableProperty] private int _skillCount;
        [ObservableProperty] private int _buffCount;

        // Active target
        [ObservableProperty] private string _activeTargetName = string.Empty;
        [ObservableProperty] private long _activeTargetHpTotal;
        [ObservableProperty] private string _activeTargetHpTotalDisplay = string.Empty;
        [ObservableProperty] private bool _hasActiveTarget;

        // Graph data
        [ObservableProperty] private IReadOnlyList<DpsDataPoint> _graphPoints = [];
        [ObservableProperty] private IReadOnlyList<BuffTimelineEntry> _graphBuffTimeline = [];
        [ObservableProperty] private double _graphTotalDurationSec;

        private const string AllSkillsFilter = "All Skills";

        public ObservableCollection<CombatLogSkillFilterItem> CombatLogSkills
        {
            get => _combatLogSkills;
            private set => SetProperty(ref _combatLogSkills, value);
        }

        public CombatLogSkillFilterItem? SelectedCombatLogSkill
        {
            get => _selectedCombatLogSkill;
            set
            {
                if (SetProperty(ref _selectedCombatLogSkill, value))
                    ApplyCombatLogFilters();
            }
        }

        partial void OnFilterCriticalHitsChanged(bool value) => ApplyCombatLogFilters();
        partial void OnFilterBackAttacksChanged(bool value) => ApplyCombatLogFilters();
        partial void OnFilterFrontAttacksChanged(bool value) => ApplyCombatLogFilters();
        partial void OnFilterPerfectHitsChanged(bool value) => ApplyCombatLogFilters();
        partial void OnFilterDoubleDamageHitsChanged(bool value) => ApplyCombatLogFilters();

        public bool IsNicknameHidden => _settingsService.IsNicknameHidden;

        public bool HasPlayerIcon => !string.IsNullOrEmpty(_playerIcon);
        public bool HasClassIcon  => !string.IsNullOrEmpty(_classIcon);

        /// <summary>
        /// Creates a snapshot (read-only, no timer) VM from a <see cref="HistoryPlayerViewModel"/>.
        /// Used when opening player details from the history window.
        /// </summary>
        public static PlayerDetailsViewModel FromSnapshot(
            HistoryPlayerViewModel player,
            IAppSettingsService settingsService,
            string targetName)
        {
            var vm = new PlayerDetailsViewModel(
                sessionManager: null,
                playerId: player.PlayerId,
                playerName: player.PlayerName,
                className: player.ClassName,
                playerIcon: player.PlayerIcon,
                classIcon: player.ClassIcon,
                settingsService: settingsService,
                combatPower: player.CombatPower,
                isSnapshot: true);

            vm.ClassId = player.ClassId;
            vm.TotalDamageDisplay        = player.TotalDamageDisplay;
            vm.DpsDisplay                = player.DpsDisplay;
            vm.TotalHits                 = player.HitCount;
            vm.CriticalRateDisplay       = player.CritRateDisplay;
            vm.BackAttackRateDisplay     = player.BackAttackRateDisplay;
            vm.FrontAttackRateDisplay    = player.FrontAttackRateDisplay;
            vm.PerfectRateDisplay        = player.PerfectRateDisplay;
            vm.DoubleDamageRateDisplay   = player.DoubleDamageRateDisplay;
            vm.ParryRateDisplay          = player.ParryRateDisplay;
            vm.DamageContributionDisplay = player.DamagePercentDisplay;
            vm.CombatDurationDisplay     = player.DurationDisplay;

            vm.HasActiveTarget  = !string.IsNullOrEmpty(targetName);
            vm.ActiveTargetName = targetName;

            foreach (var skill in player.Skills)
                vm.Skills.Add(skill);
            vm.SkillCount = vm.Skills.Count;

            foreach (var buff in player.Buffs)
                vm.Buffs.Add(buff);
            vm.BuffCount = vm.Buffs.Count;

            vm.SetEvents(player.RawHits, player.RawBuffEvents);
            return vm;
        }

        public PlayerDetailsViewModel(
            CombatSessionManager? sessionManager,
            long playerId,
            string playerName,
            string className,
            string? playerIcon,
            string? classIcon,
            IAppSettingsService settingsService,
            string combatPower = "",
            bool isSnapshot = false)
        {
            IsSnapshot         = isSnapshot;
            _sessionManager    = sessionManager;
            _settingsService   = settingsService;
            _playerId          = playerId;
            _playerIcon        = playerIcon;
            _classIcon         = classIcon;
            _playerNameDisplay = playerName;
            _classNameDisplay  = className;
            _playerIconDisplay = playerIcon;
            _classIconDisplay  = classIcon;
            _combatPower       = combatPower;

            _settingsService.SettingsChanged += OnSettingsChanged;

            var allSkillsItem = new CombatLogSkillFilterItem(null, AllSkillsFilter, null);
            CombatLogSkills.Add(allSkillsItem);
            SelectedCombatLogSkill = allSkillsItem;

            if (!isSnapshot)
            {
                _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                _updateTimer.Tick += OnUpdateTimerTick;
                _updateTimer.Start();
                RefreshData();
            }
        }

        private void OnSettingsChanged(object? sender, EventArgs e)
        {
            OnPropertyChanged(nameof(IsNicknameHidden));
            Updated?.Invoke();
        }

        [RelayCommand]
        private void ToggleSkillExpansion(SkillStatsViewModel? skill)
        {
            if (skill is null || !skill.HasSummonChildren)
                return;

            bool shouldExpand = !skill.IsExpanded;

            foreach (var other in Skills.Where(s => s.HasSummonChildren && !ReferenceEquals(s, skill) && s.IsExpanded))
                other.IsExpanded = false;

            skill.IsExpanded = shouldExpand;
        }

        private void OnUpdateTimerTick(object? sender, EventArgs e) => RefreshData();

        private void RefreshData()
        {
            if (_sessionManager is null) return;
            var (hits, buffs) = _sessionManager.GetPlayerEvents(_playerId);
            SetEvents(hits, buffs);

            RefreshSkills();
            RefreshBuffs();
            RefreshPlayerSummary();
            Updated?.Invoke();
        }

        private void SetEvents(IReadOnlyList<PlayerDamage> hits, IReadOnlyList<BuffEvent> buffs)
        {
            if (!Hits.SequenceEqual(hits))
            {
                // Logs arrive newest first. Reuse existing rows unless the target or session changed.
                int added = hits.Count - Hits.Count;
                if (Hits.Count == 0 || added < 0 || !hits.Skip(added).SequenceEqual(Hits))
                    CombatLog = new(hits.Select(hit => new CombatLogEntryViewModel(hit)));
                else
                    for (int i = added - 1; i >= 0; i--)
                        CombatLog.Insert(0, new CombatLogEntryViewModel(hits[i]));

                Hits = hits;
                RefreshCombatLogSkillOptions();
            }
            else if (BuffEvents.SequenceEqual(buffs))
                return;

            _logRows = null;
            BuffEvents = buffs;
            (GraphPoints, GraphBuffTimeline, GraphTotalDurationSec) = GraphDataCalculator.Compute(hits, buffs);
        }

        private void RefreshPlayerSummary()
        {
            if (_sessionManager is null) return;

            var playerStats = _sessionManager.PlayerStats.FirstOrDefault(p => p.PlayerId == _playerId);
            if (playerStats is not null)
            {
                ClassId = playerStats.ClassId;
                TotalDamageDisplay        = DamageFormatter.FormatFull(playerStats.TotalDamage);
                DpsDisplay                = DamageFormatter.Format(playerStats.DamagePerSecond);
                TotalHits                 = playerStats.HitCount;
                CriticalRateDisplay       = DamageFormatter.FormatRate(playerStats.CriticalRate);
                BackAttackRateDisplay     = DamageFormatter.FormatRate(playerStats.BackAttackRate);
                FrontAttackRateDisplay    = DamageFormatter.FormatRate(playerStats.FrontAttackRate);
                PerfectRateDisplay        = DamageFormatter.FormatRate(playerStats.PerfectRate);
                DoubleDamageRateDisplay   = DamageFormatter.FormatRate(playerStats.DoubleDamageRate);
                ParryRateDisplay          = DamageFormatter.FormatRate(playerStats.ParryRate);
                DamageContributionDisplay = DamageFormatter.FormatRate(playerStats.DamagePercentage);
                CombatDurationDisplay     = DamageFormatter.FormatDuration(playerStats.CombatDuration);
                if (playerStats.CombatPower > 0)
                    CombatPower = DamageFormatter.Format(playerStats.CombatPower);
                if (!string.IsNullOrEmpty(playerStats.PlayerName))
                    PlayerNameDisplay = playerStats.PlayerName;
            }

            var targetInfo = _sessionManager.GetActiveTargetInfo();
            if (targetInfo is not null)
            {
                HasActiveTarget            = true;
                ActiveTargetName           = targetInfo.Name;
                ActiveTargetHpTotal        = targetInfo.HpTotal;
                ActiveTargetHpTotalDisplay = targetInfo.HpTotal > 0
                    ? $"HP: {DamageFormatter.FormatFull(targetInfo.HpTotal)}"
                    : string.Empty;
            }
            else
            {
                HasActiveTarget            = false;
                ActiveTargetName           = string.Empty;
                ActiveTargetHpTotal        = 0;
                ActiveTargetHpTotalDisplay = string.Empty;
            }
        }

        private void RefreshSkills()
        {
            if (_sessionManager is null) return;

            var skillStats = _sessionManager.GetPlayerSkillStats(_playerId)
                .OrderByDescending(s => s.TotalDamage)
                .ToList();

            foreach (var stats in skillStats)
            {
                var existing = Skills.FirstOrDefault(vm => vm.SkillId == stats.SkillId);
                if (existing is not null)
                    existing.Update(stats);
                else
                    Skills.Add(new SkillStatsViewModel(stats));
            }

            for (int i = Skills.Count - 1; i >= 0; i--)
            {
                if (!skillStats.Any(s => s.SkillId == Skills[i].SkillId))
                    Skills.RemoveAt(i);
            }

            for (int i = 0; i < skillStats.Count; i++)
            {
                int current = Skills.IndexOf(Skills.First(vm => vm.SkillId == skillStats[i].SkillId));
                if (current != i)
                    Skills.Move(current, i);
            }

            SkillCount = Skills.Count;
        }

        private void RefreshBuffs()
        {
            if (_sessionManager is null) return;

            var buffStats = _sessionManager.GetPlayerBuffStats(_playerId);

            if (Buffs.Count == buffStats.Count && BuffsMatch(buffStats))
                return;

            Buffs.Clear();
            foreach (var buff in buffStats)
                Buffs.Add(new BuffStatsViewModel(buff));
            BuffCount = Buffs.Count;
        }

        private bool BuffsMatch(IReadOnlyCollection<BuffStats> newStats)
        {
            int i = 0;
            foreach (var stat in newStats)
            {
                if (i >= Buffs.Count) return false;
                var existing = Buffs[i];
                if (existing.BuffId != stat.BuffId || existing.ApplicationCount != stat.ApplicationCount ||
                    existing.EffectiveDurationSec != stat.EffectiveDurationSeconds)
                    return false;
                i++;
            }
            return true;
        }

        private void RefreshCombatLogSkillOptions()
        {
            int? previouslySelectedSkillId = SelectedCombatLogSkill?.SkillId;

            var skills = CombatLog
                .Where(entry => !string.IsNullOrWhiteSpace(entry.SkillName))
                .GroupBy(entry => entry.SkillId)
                .Select(group => group.First())
                .OrderBy(entry => entry.SkillName, StringComparer.Ordinal)
                .Select(entry => new CombatLogSkillFilterItem(entry.SkillId, entry.SkillName, entry.SkillIcon))
                .ToList();

            CombatLogSkills.Clear();
            var allSkillsItem = new CombatLogSkillFilterItem(null, AllSkillsFilter, null);
            CombatLogSkills.Add(allSkillsItem);

            foreach (var skill in skills)
                CombatLogSkills.Add(skill);

            if (previouslySelectedSkillId is null)
            {
                SelectedCombatLogSkill = allSkillsItem;
                return;
            }

            SelectedCombatLogSkill = CombatLogSkills.FirstOrDefault(skill => skill.SkillId == previouslySelectedSkillId) ?? allSkillsItem;
        }

        private void ApplyCombatLogFilters()
        {
            _logRows = null;
            FilteredCombatLog.Clear();

            foreach (var entry in CombatLog)
            {
                if (MatchesCombatLogFilters(entry))
                    FilteredCombatLog.Add(entry);
            }
        }

        // Keep headers and hits the same height so the log can virtualize individual rows.
        public sealed record LogRow(CombatLogEntryViewModel Entry, BuffEvent[] Buffs, int? Cast = null,
            TimeSpan? Interval = null, int HitCount = 0, long Total = 0);

        private List<LogRow>? _logRows;
        public List<LogRow> LogRows => _logRows ??= BuildLogRows();

        private List<LogRow> BuildLogRows()
        {
            var visible = FilteredCombatLog.ToDictionary(entry => entry.Hit);
            // Group before filtering so a hidden cast still determines the next interval.
            var groups = SkillTimeline.Build(Hits, BuffEvents);

            List<LogRow> rows = [];
            foreach (var group in groups)
            {
                var first = rows.Count;
                long total = 0;
                foreach (var item in group.Hits)
                    if (visible.TryGetValue(item.Damage, out var entry))
                    {
                        rows.Add(new(entry, item.Buffs));
                        total += entry.Damage;
                    }

                if (group.Cast is int cast && rows.Count > first)
                    rows.Insert(first, new(rows[first].Entry, [], cast, group.Interval,
                        rows.Count - first, total));
            }
            return rows;
        }

        private bool MatchesCombatLogFilters(CombatLogEntryViewModel entry)
        {
            if (SelectedCombatLogSkill?.SkillId is int selectedSkillId && entry.SkillId != selectedSkillId)
                return false;

            if (FilterCriticalHits && !entry.IsCritical)
                return false;

            if (FilterBackAttacks && !entry.IsBackAttack)
                return false;
            if (FilterFrontAttacks && !entry.IsFrontAttack)
                return false;

            if (FilterPerfectHits && !entry.IsPerfect)
                return false;

            if (FilterDoubleDamageHits && !entry.IsDoubleDamage)
                return false;

            return true;
        }

        public void Dispose()
        {
            _settingsService.SettingsChanged -= OnSettingsChanged;
            _updateTimer?.Stop();
        }
    }

    public sealed class CombatLogSkillFilterItem
    {
        public CombatLogSkillFilterItem(int? skillId, string skillName, string? skillIcon)
        {
            SkillId = skillId;
            SkillName = skillName;
            SkillIcon = skillIcon;
        }

        public int? SkillId { get; }
        public string SkillName { get; }
        public string? SkillIcon { get; }

        public override string ToString() => SkillName;
    }
}
