using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Requestrr.WebApi.RequestrrBot.Notifications
{
    /// <summary>
    /// Remembers the titles with notifications between checks, so changed IDs can be followed and only titles that stay broken are removed
    /// </summary>
    public class TitleTracker
    {
        public const int MaxFailedDays = 30;

        private readonly string _mediaType;

        public TitleTracker(string mediaType)
        {
            _mediaType = mediaType;
        }

        public TitleLookup StartLookup()
        {
            return new TitleLookup(NotificationsFile.ReadTrackedTitles(_mediaType).ToDictionary(x => x.Id, x => x));
        }

        /// <summary>
        /// Saves the result of a completed check. A failed title is counted once per day, and starts again from zero when it is found.
        /// </summary>
        /// <param name="checkedIds">All titles that were checked</param>
        /// <param name="lookup">Result of the check</param>
        /// <param name="now">Time of the check</param>
        /// <returns>Titles that have failed for too long</returns>
        public int[] CompleteLookup(IEnumerable<int> checkedIds, TitleLookup lookup, DateTime now)
        {
            var previousTitles = NotificationsFile.ReadTrackedTitles(_mediaType);
            var previousJson = JsonConvert.SerializeObject(previousTitles);
            var titles = new List<TrackedTitle>();

            foreach (var id in checkedIds.Where(x => !lookup.ChangedIds.ContainsKey(x)))
            {
                var title = lookup.FoundTitles.TryGetValue(id, out var foundTitle)
                    ? foundTitle
                    : previousTitles.FirstOrDefault(x => x.Id == id) ?? new TrackedTitle { Id = id };

                if (lookup.FailedIds.Contains(id) && title.LastFailedOn?.Date != now.Date)
                {
                    title.FailedDays++;
                    title.LastFailedOn = now.Date;
                }

                if (title.FailedDays > 0 || !string.IsNullOrWhiteSpace(title.ClientId))
                    titles.Add(title);
            }

            var expiredIds = titles.Where(x => x.FailedDays >= MaxFailedDays).Select(x => x.Id).ToArray();
            titles.RemoveAll(x => expiredIds.Contains(x.Id));

            if (JsonConvert.SerializeObject(titles) != previousJson)
                NotificationsFile.WriteTrackedTitles(_mediaType, titles.ToArray());

            return expiredIds;
        }
    }
}
