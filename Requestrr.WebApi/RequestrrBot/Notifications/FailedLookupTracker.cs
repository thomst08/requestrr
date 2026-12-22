using System;
using System.Collections.Generic;
using System.Linq;

namespace Requestrr.WebApi.RequestrrBot.Notifications
{
    public class FailedLookup
    {
        public int Id { get; set; }
        public int FailedDays { get; set; }
        public DateTime LastFailedOn { get; set; }
    }

    /// <summary>
    /// Counts on how many days a title with notifications could not be looked up, so only titles that stay broken are removed
    /// </summary>
    public class FailedLookupTracker
    {
        public const int MaxFailedDays = 30;

        private readonly string _mediaType;

        public FailedLookupTracker(string mediaType)
        {
            _mediaType = mediaType;
        }

        /// <summary>
        /// Updates the counts after a completed check, a title that was found starts again from zero.
        /// </summary>
        /// <param name="checkedIds">All titles that were checked</param>
        /// <param name="failedIds">Titles that could not be looked up</param>
        /// <param name="now">Time of the check, a title is counted once per day</param>
        /// <returns>Titles that have failed for too long</returns>
        public int[] GetExpired(IEnumerable<int> checkedIds, ISet<int> failedIds, DateTime now)
        {
            var previousLookups = NotificationsFile.ReadFailedLookups(_mediaType);

            if (!previousLookups.Any() && !failedIds.Any())
                return Array.Empty<int>();

            var lookups = checkedIds
                .Where(x => failedIds.Contains(x))
                .Select(x => previousLookups.FirstOrDefault(p => p.Id == x) ?? new FailedLookup { Id = x })
                .ToArray();

            var newFailures = lookups.Where(x => x.LastFailedOn.Date != now.Date).ToArray();

            if (!newFailures.Any() && lookups.Length == previousLookups.Length)
                return Array.Empty<int>();

            foreach (var lookup in newFailures)
            {
                lookup.FailedDays++;
                lookup.LastFailedOn = now.Date;
            }

            var expiredIds = lookups.Where(x => x.FailedDays >= MaxFailedDays).Select(x => x.Id).ToArray();
            NotificationsFile.WriteFailedLookups(_mediaType, lookups.Where(x => !expiredIds.Contains(x.Id)).ToArray());

            return expiredIds;
        }
    }
}
