using System;

namespace Requestrr.WebApi.RequestrrBot.Notifications
{
    /// <summary>
    /// What is remembered about a movie or tv show that has notifications
    /// </summary>
    public class TrackedTitle
    {
        /// <summary>
        /// TMDB or TVDB ID the notifications are saved under
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// ID used by the download client itself, it stays the same when the TMDB or TVDB ID changes
        /// </summary>
        public string ClientId { get; set; }
        public string ImdbId { get; set; }
        public string Title { get; set; }
        public int FailedDays { get; set; }
        public DateTime? LastFailedOn { get; set; }

        /// <summary>
        /// Client IDs start again when a download client is reinstalled, so they can point to a different title
        /// </summary>
        public bool IsSameTitle(TrackedTitle other)
        {
            return (!string.IsNullOrWhiteSpace(ImdbId) && string.Equals(ImdbId, other.ImdbId, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrWhiteSpace(Title) && string.Equals(Title, other.Title, StringComparison.OrdinalIgnoreCase));
        }
    }
}
