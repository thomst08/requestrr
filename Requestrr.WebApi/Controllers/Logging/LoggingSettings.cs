using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;

namespace Requestrr.WebApi.Controllers.Logging
{
    public class LoggingSettings
    {
        [JsonProperty("enabled")]
        public bool Enabled { get; set; } = false;

        [JsonProperty("retentionDays")]
        [Range(0, int.MaxValue, ErrorMessage = "Retention days must be 0 or more.")]
        public int RetentionDays { get; set; } = 90;

        [JsonProperty("discordLoggingEnabled")]
        public bool DiscordLoggingEnabled { get; set; } = false;

        [JsonProperty("discordChannelId")]
        public string DiscordChannelId { get; set; } = string.Empty;
    }
}
