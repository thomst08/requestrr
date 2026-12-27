using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Requestrr.WebApi.RequestrrBot.Notifications
{
    /// <summary>
    /// Result of checking the titles with notifications, filled in by the download client.
    /// A title that could not be checked because of an error is left out.
    /// </summary>
    public class TitleLookup
    {
        private readonly IReadOnlyDictionary<int, TrackedTitle> _knownTitles;

        public Dictionary<int, TrackedTitle> FoundTitles { get; } = new Dictionary<int, TrackedTitle>();
        public HashSet<int> FailedIds { get; } = new HashSet<int>();

        /// <summary>
        /// New ID of each title that was changed, by its old ID
        /// </summary>
        public Dictionary<int, int> ChangedIds { get; } = new Dictionary<int, int>();

        public TitleLookup(IReadOnlyDictionary<int, TrackedTitle> knownTitles)
        {
            _knownTitles = knownTitles;
        }

        /// <summary>
        /// Adds the result for one title, a missing title is searched again by its client ID in case its TMDB, TVDB or Goodreads ID was changed
        /// </summary>
        /// <param name="id">TMDB, TVDB or Goodreads ID that was checked</param>
        /// <param name="title">Title in the download client, null if it does not have it</param>
        /// <param name="findByClientIdAsync">Finds a title by client ID, returns null if there is none</param>
        public async Task AddResultAsync(int id, TrackedTitle title, Func<string, Task<TrackedTitle>> findByClientIdAsync)
        {
            if (title?.Id == id)
            {
                FoundTitles[id] = title;
                return;
            }

            if (_knownTitles.TryGetValue(id, out var knownTitle) && !string.IsNullOrWhiteSpace(knownTitle.ClientId))
            {
                var currentTitle = await findByClientIdAsync(knownTitle.ClientId);

                if (currentTitle != null && currentTitle.Id > 0 && currentTitle.Id != id && knownTitle.IsSameTitle(currentTitle))
                {
                    ChangedIds[id] = currentTitle.Id;
                    return;
                }
            }

            FailedIds.Add(id);
        }
    }
}
