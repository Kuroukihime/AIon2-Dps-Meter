using AionDpsMeter.Core.Windowing;

namespace AionDpsMeter.Services.Services.Settings
{
    public interface IAppSettingsService
    {
        bool IsPacketLoggingEnabled { get; set; }
        bool IsNicknameHidden { get; set; }
        bool BossOnlyCapture { get; set; }
        bool GroupSummonDamage { get; set; }
        bool OneMinuteDummyMode { get; set; }
        bool ShowPlayerDeaths { get; set; }
        int HistoryRetantionPeriod { get; set; }
        double WindowOpacity { get; set; }
        string? BackgroundImagePath { get; set; }
        bool RelativeProgressBar { get; set; }

        string ToggleVisibilityHotkey { get; set; }

        // Main window position & size
        double? WindowLeft { get; set; }
        double? WindowTop { get; set; }
        double? WindowWidth { get; set; }
        double? WindowHeight { get; set; }
        double PlayerRowScale { get; set; }
        int UiStyle { get; set; }

        public bool UseClassColors { get; set; }
        string CurrentPlayerNameStyleMode { get; set; }
        string CurrentPlayerNameColor { get; set; }
        string CurrentPlayerNameGradientColor1 { get; set; }
        string CurrentPlayerNameGradientColor2 { get; set; }

        string CurrentPlayerBarStyleMode { get; set; }
        string CurrentPlayerBarColor { get; set; }
        string CurrentPlayerBarGradientColor1 { get; set; }
        string CurrentPlayerBarGradientColor2 { get; set; }

        double StatCalcCritChance { get; set; }
        double StatCalcCriticalDamageBoost { get; set; }
        double StatCalcBackAttackRate { get; set; }
        double StatCalcFrontAttackRate { get; set; }
        string StatCalcAttackType { get; set; }
        double StatCalcAttackIncreaseCombatPercent { get; set; }
        double StatCalcPartyDamageBoost { get; set; }
        double StatCalcBossDamageTolerance { get; set; }
        double StatCalcPartySmiteBuff { get; set; }
        double StatCalcBossSmiteResist { get; set; }
        OverlaySettings BufOverlaySettings { get; set; }
        OverlaySettings SkillCdOverlaySettings { get; set; }
        OverlaySettings InsigniaProcOverlaySettings { get; set; }
        bool EnableInsigniaProcOverlay { get; set; }
        bool TryGetWindowBounds(WindowKey key, out WindowBounds? bounds);
        void SetWindowBounds(WindowKey key, WindowBounds bounds);

        event EventHandler SettingsChanged;
    }
}
