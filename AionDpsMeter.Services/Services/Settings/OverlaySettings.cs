using System.Text.Json.Serialization;

namespace AionDpsMeter.Services.Services.Settings
{
    public enum OverlayOrderMode
    {
        /// <summary>Least time left first.</summary>
        Ascending,
        /// <summary>Most time left first.</summary>
        Descending
    }

    public sealed class OverlaySettings
    {
        [JsonPropertyName("iconSize")]
        public double IconSize { get; set; } = 40;

        [JsonPropertyName("order")]
        public OverlayOrderMode Order { get; set; } = OverlayOrderMode.Ascending;

        [JsonPropertyName("enabled")] 
        public bool Enabled { get; set; } = false;

        [JsonPropertyName("trackedIdList")]
        public List<int> TrackedIdList { get; set; } = new List<int>();

        [JsonPropertyName("color")]
        public string Color { get; set; } = "#A814B5";

        [JsonPropertyName("expiringThresholdSeconds")]
        public double ExpiringThresholdSeconds { get; set; } = 0;

        [JsonPropertyName("activeThresholdSeconds")]
        public double ActiveThresholdSeconds { get; set; } = 0;

        [JsonPropertyName("pulseEnabled")]
        public bool PulseEnabled { get; set; } = true;

        [JsonPropertyName("timeBarEnabled")]
        public bool TimeBarEnabled { get; set; } = true;


    }
}
