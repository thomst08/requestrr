using System.Collections.Generic;
using System.Threading.Tasks;

namespace Requestrr.WebApi.RequestrrBot.TvShows
{
    public interface ITvShowSearcher
    {
        Task<IReadOnlyList<SearchedTvShow>> SearchTvShowAsync(TvShowRequest request, string tvShowName);
        Task<TvShow> GetTvShowDetailsAsync(TvShowRequest request, int tvDbId);
        Task<IReadOnlyList<TvShow>> GetTvShowDetailsAsync(HashSet<int> tvShows, System.Threading.CancellationToken token);

        /// <summary>
        /// Same as above, clients that can tell when a tv show could not be looked up add its ID to <paramref name="failedTvShowIds"/>
        /// </summary>
        Task<IReadOnlyList<TvShow>> GetTvShowDetailsAsync(HashSet<int> tvShows, ISet<int> failedTvShowIds, System.Threading.CancellationToken token) => GetTvShowDetailsAsync(tvShows, token);
        Task<SearchedTvShow> SearchTvShowAsync(TvShowRequest request, int tvDbId);
    }
}