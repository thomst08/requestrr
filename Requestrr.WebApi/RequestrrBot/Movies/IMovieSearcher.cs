using System.Collections.Generic;
using System.Threading.Tasks;

namespace Requestrr.WebApi.RequestrrBot.Movies
{
    public interface IMovieSearcher
    {
        Task<IReadOnlyList<Movie>> SearchMovieAsync(MovieRequest request, string movieName);
        Task<MovieDetails> GetMovieDetails(MovieRequest request, string theMovieDbId);
        Task<Dictionary<int, Movie>> SearchAvailableMoviesAsync(HashSet<int> movies, System.Threading.CancellationToken token);

        /// <summary>
        /// Same as above, clients that can tell when a movie could not be looked up add its ID to <paramref name="failedMovieIds"/>
        /// </summary>
        Task<Dictionary<int, Movie>> SearchAvailableMoviesAsync(HashSet<int> movies, ISet<int> failedMovieIds, System.Threading.CancellationToken token) => SearchAvailableMoviesAsync(movies, token);
        Task<Movie> SearchMovieAsync(MovieRequest request, int theMovieDbId);
    }

    public class MovieDetails
    {
        public string InTheatersDate { get; set; }
        public string PhysicalReleaseName { get; set; }
        public string PhysicalReleaseDate { get; set; }
    }
}