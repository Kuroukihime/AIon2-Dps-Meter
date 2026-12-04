using AionDpsMeter.Core.Windowing;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AionDpsMeter.Services.Services.Settings
{
    public sealed class AppSettingsService : IAppSettingsService
    {
        private const string SettingsFilePath = "appsettings.user.json";
        private readonly Lock _lock = new();
        private AppSettingsData _data;

        public event EventHandler? SettingsChanged;

        public AppSettingsService()
        {
            _data = Load();
            _data.HistoryRetantionPeriod = Math.Clamp(_data.HistoryRetantionPeriod, 1, 9999);
            _data.WindowBoundsByKey ??= [];
            _data.InsigniaProcOverlaySettings ??= new OverlaySettings();
            _data.InsigniaProcOverlaySettings.TrackedIdList = _data.InsigniaProcOverlaySettings.TrackedIdList.Take(1).ToList();
            _data.InsigniaProcOverlaySettings.Color = NormalizeHexColor(_data.InsigniaProcOverlaySettings.Color, "#A814B5");
            _data.InsigniaProcOverlaySettings.ExpiringThresholdSeconds = Math.Max(0, _data.InsigniaProcOverlaySettings.ExpiringThresholdSeconds);
            _data.InsigniaProcOverlaySettings.ActiveThresholdSeconds = Math.Max(0, _data.InsigniaProcOverlaySettings.ActiveThresholdSeconds);
        }

        public OverlaySettings BufOverlaySettings
        {
            get { lock (_lock) return _data.BufOverlaySettings; }
            set
            {
                lock (_lock)
                {
                    _data.BufOverlaySettings = value;
                    Save();
                } SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public OverlaySettings SkillCdOverlaySettings
        {
            get { lock (_lock) return _data.SkillCdOverlaySettings; }
            set
            {
                lock (_lock)
                {
                    _data.SkillCdOverlaySettings = value;
                    Save();
                }
                SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public OverlaySettings InsigniaProcOverlaySettings
        {
            get { lock (_lock) return _data.InsigniaProcOverlaySettings; }
            set
            {
                lock (_lock)
                {
                    value.TrackedIdList = value.TrackedIdList.Take(1).ToList();
                    value.Color = NormalizeHexColor(value.Color, "#a855f7");
                    value.ExpiringThresholdSeconds = Math.Max(0, value.ExpiringThresholdSeconds);
                    value.ActiveThresholdSeconds = Math.Max(0, value.ActiveThresholdSeconds);
                    _data.InsigniaProcOverlaySettings = value;
                    Save();
                }
                SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool EnableInsigniaProcOverlay
        {
            get { lock (_lock) return _data.EnableInsigniaProcOverlay; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.EnableInsigniaProcOverlay != value;
                    _data.EnableInsigniaProcOverlay = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }


        public bool UseClassColors
        {
            get { lock (_lock) return _data.UseClassColors; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.UseClassColors != value;
                    _data.UseClassColors = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string CurrentPlayerNameStyleMode
        {
            get { lock (_lock) return _data.CurrentPlayerNameStyleMode; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    var normalized = NormalizeNameStyleMode(value);
                    changed = _data.CurrentPlayerNameStyleMode != normalized;
                    _data.CurrentPlayerNameStyleMode = normalized;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string CurrentPlayerNameColor
        {
            get { lock (_lock) return _data.CurrentPlayerNameColor; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    var normalized = NormalizeHexColor(value, "#F2F1F5");
                    changed = _data.CurrentPlayerNameColor != normalized;
                    _data.CurrentPlayerNameColor = normalized;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string CurrentPlayerNameGradientColor1
        {
            get { lock (_lock) return _data.CurrentPlayerNameGradientColor1; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    var normalized = NormalizeHexColor(value, "#C084FC");
                    changed = _data.CurrentPlayerNameGradientColor1 != normalized;
                    _data.CurrentPlayerNameGradientColor1 = normalized;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string CurrentPlayerNameGradientColor2
        {
            get { lock (_lock) return _data.CurrentPlayerNameGradientColor2; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    var normalized = NormalizeHexColor(value, "#60A5FA");
                    changed = _data.CurrentPlayerNameGradientColor2 != normalized;
                    _data.CurrentPlayerNameGradientColor2 = normalized;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string CurrentPlayerBarStyleMode
        {
            get { lock (_lock) return _data.CurrentPlayerBarStyleMode; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    var normalized = NormalizeBarStyleMode(value);
                    changed = _data.CurrentPlayerBarStyleMode != normalized;
                    _data.CurrentPlayerBarStyleMode = normalized;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string CurrentPlayerBarColor
        {
            get { lock (_lock) return _data.CurrentPlayerBarColor; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    var normalized = NormalizeHexColor(value, "#9C27B0");
                    changed = _data.CurrentPlayerBarColor != normalized;
                    _data.CurrentPlayerBarColor = normalized;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string CurrentPlayerBarGradientColor1
        {
            get { lock (_lock) return _data.CurrentPlayerBarGradientColor1; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    var normalized = NormalizeHexColor(value, "#7C3AED");
                    changed = _data.CurrentPlayerBarGradientColor1 != normalized;
                    _data.CurrentPlayerBarGradientColor1 = normalized;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string CurrentPlayerBarGradientColor2
        {
            get { lock (_lock) return _data.CurrentPlayerBarGradientColor2; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    var normalized = NormalizeHexColor(value, "#EC4899");
                    changed = _data.CurrentPlayerBarGradientColor2 != normalized;
                    _data.CurrentPlayerBarGradientColor2 = normalized;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool TryGetWindowBounds(WindowKey key, out WindowBounds? bounds)
        {
            lock (_lock)
            {
                return _data.WindowBoundsByKey.TryGetValue(key.ToString(), out bounds);
            }
        }

        public void SetWindowBounds(WindowKey key, WindowBounds bounds)
        {
            lock (_lock)
            {
                _data.WindowBoundsByKey[key.ToString()] = bounds;
                Save();
            }
        }



        public double PlayerRowScale
        {
            get { lock (_lock) return _data.PlayerRowScale; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.PlayerRowScale != value;
                    _data.PlayerRowScale = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double StatCalcCritChance
        {
            get { lock (_lock) return _data.StatCalcCritChance; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    double clamped = Math.Clamp(value, 0, 1000);
                    changed = _data.StatCalcCritChance != clamped;
                    _data.StatCalcCritChance = clamped;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double StatCalcCriticalDamageBoost
        {
            get { lock (_lock) return _data.StatCalcCriticalDamageBoost; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    double clamped = Math.Max(0, value);
                    changed = _data.StatCalcCriticalDamageBoost != clamped;
                    _data.StatCalcCriticalDamageBoost = clamped;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double StatCalcBackAttackRate
        {
            get { lock (_lock) return _data.StatCalcBackAttackRate; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    double clamped = Math.Clamp(value, 0, 1000);
                    changed = _data.StatCalcBackAttackRate != clamped;
                    _data.StatCalcBackAttackRate = clamped;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double StatCalcFrontAttackRate
        {
            get { lock (_lock) return _data.StatCalcFrontAttackRate; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    double clamped = Math.Clamp(value, 0, 1000);
                    changed = _data.StatCalcFrontAttackRate != clamped;
                    _data.StatCalcFrontAttackRate = clamped;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string StatCalcAttackType
        {
            get { lock (_lock) return _data.StatCalcAttackType; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    var normalized = value is "Front" or "Back" ? value : "None";
                    changed = _data.StatCalcAttackType != normalized;
                    _data.StatCalcAttackType = normalized;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double StatCalcAttackIncreaseCombatPercent
        {
            get { lock (_lock) return _data.StatCalcAttackIncreaseCombatPercent; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    double clamped = Math.Max(0, value);
                    changed = _data.StatCalcAttackIncreaseCombatPercent != clamped;
                    _data.StatCalcAttackIncreaseCombatPercent = clamped;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double StatCalcPartyDamageBoost
        {
            get { lock (_lock) return _data.StatCalcPartyDamageBoost; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    double clamped = Math.Max(0, value);
                    changed = _data.StatCalcPartyDamageBoost != clamped;
                    _data.StatCalcPartyDamageBoost = clamped;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double StatCalcBossDamageTolerance
        {
            get { lock (_lock) return _data.StatCalcBossDamageTolerance; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    double clamped = Math.Max(0, value);
                    changed = _data.StatCalcBossDamageTolerance != clamped;
                    _data.StatCalcBossDamageTolerance = clamped;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double StatCalcPartySmiteBuff
        {
            get { lock (_lock) return _data.StatCalcPartySmiteBuff; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    double clamped = Math.Max(0, value);
                    changed = _data.StatCalcPartySmiteBuff != clamped;
                    _data.StatCalcPartySmiteBuff = clamped;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double StatCalcBossSmiteResist
        {
            get { lock (_lock) return _data.StatCalcBossSmiteResist; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    double clamped = Math.Max(0, value);
                    changed = _data.StatCalcBossSmiteResist != clamped;
                    _data.StatCalcBossSmiteResist = clamped;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool ShowPlayerDeaths
        {
            get { lock (_lock) return _data.ShowPlayerDeaths; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.ShowPlayerDeaths != value;
                    _data.ShowPlayerDeaths = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool IsPacketLoggingEnabled
        {
            get { lock (_lock) return _data.IsPacketLoggingEnabled; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.IsPacketLoggingEnabled != value;
                    _data.IsPacketLoggingEnabled = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool IsNicknameHidden
        {
            get { lock (_lock) return _data.IsNicknameHidden; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.IsNicknameHidden != value;
                    _data.IsNicknameHidden = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public int UiStyle
        {
            get { lock (_lock) return _data.UiStyle; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.UiStyle != value;
                    _data.UiStyle = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }


        public bool BossOnlyCapture
        {
            get { lock (_lock) return _data.BossOnlyCapture; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.BossOnlyCapture != value;
                    _data.BossOnlyCapture = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public int HistoryRetantionPeriod
        {
            get { lock (_lock) return _data.HistoryRetantionPeriod; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    int clamped = Math.Clamp(value, 1, 9999);
                    changed = _data.HistoryRetantionPeriod != clamped;
                    _data.HistoryRetantionPeriod = clamped;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double WindowOpacity
        {
            get { lock (_lock) return _data.WindowOpacity; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    double clamped = Math.Clamp(value, 0.1, 1.0);
                    changed = _data.WindowOpacity != clamped;
                    _data.WindowOpacity = clamped;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string ToggleVisibilityHotkey
        {
            get { lock (_lock) return _data.ToggleVisibilityHotkey; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.ToggleVisibilityHotkey != value;
                    _data.ToggleVisibilityHotkey = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double? WindowLeft
        {
            get { lock (_lock) return _data.WindowLeft; }
            set { lock (_lock) { _data.WindowLeft = value; Save(); } }
        }

        public double? WindowTop
        {
            get { lock (_lock) return _data.WindowTop; }
            set { lock (_lock) { _data.WindowTop = value; Save(); } }
        }

        public double? WindowWidth
        {
            get { lock (_lock) return _data.WindowWidth; }
            set { lock (_lock) { _data.WindowWidth = value; Save(); } }
        }

        public double? WindowHeight
        {
            get { lock (_lock) return _data.WindowHeight; }
            set { lock (_lock) { _data.WindowHeight = value; Save(); } }
        }

        public string? BackgroundImagePath
        {
            get { lock (_lock) return _data.BackgroundImagePath; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.BackgroundImagePath != value;
                    _data.BackgroundImagePath = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool RelativeProgressBar
        {
            get { lock (_lock) return _data.RelativeProgressBar; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.RelativeProgressBar != value;
                    _data.RelativeProgressBar = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool GroupSummonDamage
        {
            get { lock (_lock) return _data.GroupSummonDamage; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.GroupSummonDamage != value;
                    _data.GroupSummonDamage = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool OneMinuteDummyMode
        {
            get { lock (_lock) return _data.OneMinuteDummyMode; }
            set
            {
                bool changed;
                lock (_lock)
                {
                    changed = _data.OneMinuteDummyMode != value;
                    _data.OneMinuteDummyMode = value;
                    if (changed) Save();
                }
                if (changed) SettingsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private AppSettingsData Load()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    var json = File.ReadAllText(SettingsFilePath);
                    return JsonSerializer.Deserialize<AppSettingsData>(json) ?? new AppSettingsData();
                }
            }
            catch { }
            return new AppSettingsData();
        }

        private void Save()
        {
            try
            {
                var json = JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsFilePath, json);
            }
            catch { }
        }

        private static string NormalizeNameStyleMode(string? value)
        {
            return value?.Trim().ToLowerInvariant() switch
            {
                "default" => "default",
                "color" => "color",
                "gradient" => "gradient",
                _ => "default"
            };
        }

        private static string NormalizeBarStyleMode(string? value)
        {
            return value?.Trim().ToLowerInvariant() switch
            {
                "default" => "default",
                "color" => "color",
                "gradient" => "gradient",
                _ => "default"
            };
        }

        private static string NormalizeHexColor(string? value, string fallback)
        {
            var input = value?.Trim() ?? string.Empty;
            if (input.StartsWith('#')) input = input[1..];
            if (input.Length != 6) return fallback;

            for (var i = 0; i < input.Length; i++)
            {
                if (!Uri.IsHexDigit(input[i]))
                    return fallback;
            }

            return $"#{input.ToUpperInvariant()}";
        }

        private sealed class AppSettingsData
        {
            [JsonPropertyName("isPacketLoggingEnabled")]
            public bool IsPacketLoggingEnabled { get; set; }

            [JsonPropertyName("isNicknameHidden")]
            public bool IsNicknameHidden { get; set; }

            [JsonPropertyName("bossOnlyCapture")]
            public bool BossOnlyCapture { get; set; }

            [JsonPropertyName("historyRetantionPeriod")]
            public int HistoryRetantionPeriod { get; set; } = 30;

            [JsonPropertyName("windowOpacity")]
            public double WindowOpacity { get; set; } = 0.92;
            [JsonPropertyName("useClassColors")]
            public bool UseClassColors { get; set; } = true;

            [JsonPropertyName("currentPlayerNameStyleMode")]
            public string CurrentPlayerNameStyleMode { get; set; } = "default";

            [JsonPropertyName("currentPlayerNameColor")]
            public string CurrentPlayerNameColor { get; set; } = "#F2F1F5";

            [JsonPropertyName("currentPlayerNameGradientColor1")]
            public string CurrentPlayerNameGradientColor1 { get; set; } = "#C084FC";

            [JsonPropertyName("currentPlayerNameGradientColor2")]
            public string CurrentPlayerNameGradientColor2 { get; set; } = "#60A5FA";

            [JsonPropertyName("currentPlayerBarStyleMode")]
            public string CurrentPlayerBarStyleMode { get; set; } = "default";

            [JsonPropertyName("currentPlayerBarColor")]
            public string CurrentPlayerBarColor { get; set; } = "#9C27B0";

            [JsonPropertyName("currentPlayerBarGradientColor1")]
            public string CurrentPlayerBarGradientColor1 { get; set; } = "#7C3AED";

            [JsonPropertyName("currentPlayerBarGradientColor2")]
            public string CurrentPlayerBarGradientColor2 { get; set; } = "#EC4899";

            [JsonPropertyName("toggleVisibilityHotkey")]
            public string ToggleVisibilityHotkey { get; set; } = "Ctrl+Shift+D";

            [JsonPropertyName("windowLeft")]
            public double? WindowLeft { get; set; }

            [JsonPropertyName("windowTop")]
            public double? WindowTop { get; set; }

            [JsonPropertyName("windowWidth")]
            public double? WindowWidth { get; set; }

            [JsonPropertyName("windowHeight")]
            public double? WindowHeight { get; set; }

            [JsonPropertyName("backgroundImagePath")]
            public string? BackgroundImagePath { get; set; }

            [JsonPropertyName("relativeProgressBar")]
            public bool RelativeProgressBar { get; set; }

            [JsonPropertyName("groupSummonDamage")]
            public bool GroupSummonDamage { get; set; } = true;

            [JsonPropertyName("oneMinuteDummyMode")]
            public bool OneMinuteDummyMode { get; set; }

            [JsonPropertyName("showPlayerDeaths")]
            public bool ShowPlayerDeaths { get; set; } = true;

            [JsonPropertyName("playerRowScale")]
            public double PlayerRowScale { get; set; } = 1.0;

            [JsonPropertyName("uiStyle")]
            public int UiStyle { get; set; } = 1;

            [JsonPropertyName("statCalcCritChance")]
            public double StatCalcCritChance { get; set; } = 50;

            [JsonPropertyName("statCalcCriticalDamageBoost")]
            public double StatCalcCriticalDamageBoost { get; set; }

            [JsonPropertyName("statCalcBackAttackRate")]
            public double StatCalcBackAttackRate { get; set; } = 80;

            [JsonPropertyName("statCalcFrontAttackRate")]
            public double StatCalcFrontAttackRate { get; set; } = 80;

            [JsonPropertyName("statCalcAttackType")]
            public string StatCalcAttackType { get; set; } = "Back";

            [JsonPropertyName("statCalcAttackIncreaseCombatPercent")]
            public double StatCalcAttackIncreaseCombatPercent { get; set; }

            [JsonPropertyName("statCalcPartyDamageBoost")]
            public double StatCalcPartyDamageBoost { get; set; }

            [JsonPropertyName("statCalcBossDamageTolerance")]
            public double StatCalcBossDamageTolerance { get; set; } = 0;

            [JsonPropertyName("statCalcPartySmiteBuff")]
            public double StatCalcPartySmiteBuff { get; set; }

            [JsonPropertyName("statCalcBossSmiteResist")]
            public double StatCalcBossSmiteResist { get; set; } = 0;

            [JsonPropertyName("windowBoundsByKey")]
            public Dictionary<string, WindowBounds> WindowBoundsByKey { get; set; } = [];

            [JsonPropertyName("bufOverlaySettings")]
            public OverlaySettings BufOverlaySettings { get; set; } = new OverlaySettings();

            [JsonPropertyName("skillCdOverlaySettings")]
            public OverlaySettings SkillCdOverlaySettings { get; set; } = new OverlaySettings();

            [JsonPropertyName("insigniaProcOverlaySettings")]
            public OverlaySettings InsigniaProcOverlaySettings { get; set; } = new OverlaySettings
            {
                Color = "#A814B5"
            };

            [JsonPropertyName("enableInsigniaProcOverlay")]
            public bool EnableInsigniaProcOverlay { get; set; }

        }
    }
}
