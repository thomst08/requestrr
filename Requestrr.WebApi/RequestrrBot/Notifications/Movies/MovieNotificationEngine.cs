using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Requestrr.WebApi.RequestrrBot.Movies;

namespace Requestrr.WebApi.RequestrrBot.Notifications.Movies
{
    public class MovieNotificationEngine
    {
        private object _lock = new object();
        private readonly IMovieSearcher _movieSearcher;
        private readonly IMovieNotifier _notifier;
        private readonly ILogger _logger;
        private readonly MovieNotificationsRepository _notificationRequestRepository;
        private readonly FailedLookupTracker _failedLookupTracker = new FailedLookupTracker("Movies");
        private Task _notificationTask = null;
        private CancellationTokenSource _tokenSource = new CancellationTokenSource();

        public MovieNotificationEngine(
            IMovieSearcher movieSearcher,
            IMovieNotifier notifier,
            ILogger logger,
            MovieNotificationsRepository notificationRequestRepository
        )
        {
            _movieSearcher = movieSearcher;
            _notifier = notifier;
            _logger = logger;
            _notificationRequestRepository = notificationRequestRepository;
        }

        public void Start()
        {
            _notificationTask = Task.Run(async () =>
            {
                while (!_tokenSource.IsCancellationRequested)
                {
                    var currentRequests = new Dictionary<int, HashSet<string>>();
                    try
                    {
                        currentRequests = _notificationRequestRepository.GetAllMovieNotifications();
                        var failedMovieIds = new HashSet<int>();
                        var availableMovies = await _movieSearcher.SearchAvailableMoviesAsync(new HashSet<int>(currentRequests.Keys), failedMovieIds, _tokenSource.Token);

                        foreach (var movieId in _failedLookupTracker.GetExpired(currentRequests.Keys, failedMovieIds, DateTime.UtcNow))
                        {
                            _logger.LogWarning($"Removing notifications for movie with TMDB ID {movieId} for {currentRequests[movieId].Count} user(s), as it could not be looked up for {FailedLookupTracker.MaxFailedDays} days.");

                            foreach (var userId in currentRequests[movieId])
                            {
                                _notificationRequestRepository.RemoveNotification(userId, movieId);
                            }
                        }

                        foreach (var request in currentRequests.Where(x => availableMovies.ContainsKey(x.Key)))
                        {
                            if (_tokenSource.IsCancellationRequested)
                                return;

                            try
                            {
                                var userNotified = await _notifier.NotifyAsync(request.Value.ToArray(), availableMovies[request.Key], _tokenSource.Token);

                                foreach (var userId in userNotified)
                                {
                                    _notificationRequestRepository.RemoveNotification(userId, request.Key);
                                }
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "An error occurred while processing movie notifications: " + ex.Message);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "An error occurred while retrieving all movie notification: " + ex.Message);
                    }

                    await Task.Delay(TimeSpan.FromMinutes(1), _tokenSource.Token);
                }
             }, _tokenSource.Token);
        }

        public async Task StopAsync()
        {
            try
            {
                _tokenSource.Cancel();
                await _notificationTask;
            }
            catch (System.Exception)
            {
                _tokenSource.Dispose();
                _tokenSource = new CancellationTokenSource();
            }
        }
    }
}