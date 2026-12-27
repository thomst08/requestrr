using Microsoft.Extensions.Logging;
using Requestrr.WebApi.RequestrrBot.Books;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Requestrr.WebApi.RequestrrBot.Notifications.Books
{
    public class BookNotificationEngine
    {
        private object _lock = new object();
        private readonly IBookSearcher _bookSearcher;
        private readonly IBookNotifier _notifier;
        private readonly ILogger _logger;
        private readonly BookNotificationsRepository _notificationsRepository;
        private readonly TitleTracker _titleTracker = new TitleTracker("Books");
        private Task _notificationTask = null;
        private CancellationTokenSource _tokenSource = new CancellationTokenSource();

        public BookNotificationEngine(
            IBookSearcher bookSearcher,
            IBookNotifier notifier,
            ILogger logger,
            BookNotificationsRepository bookNotificationsRepository
        )
        {
            _bookSearcher = bookSearcher;
            _notifier = notifier;
            _logger = logger;
            _notificationsRepository = bookNotificationsRepository;
        }


        public void Start()
        {
            _notificationTask = Task.Run(async () =>
            {
                while (!_tokenSource.IsCancellationRequested)
                {
                    Dictionary<int, HashSet<string>> currentRequests = new Dictionary<int, HashSet<string>>();
                    try
                    {
                        currentRequests = _notificationsRepository.GetAllBookNotifications();
                        var lookup = _titleTracker.StartLookup();
                        Dictionary<int, Book> availableBooks = await _bookSearcher.SearchAvailableBooksAsync(new HashSet<int>(currentRequests.Keys), lookup, _tokenSource.Token);

                        foreach (var changedId in lookup.ChangedIds)
                        {
                            _logger.LogWarning($"The Goodreads ID of a book with notifications was changed from {changedId.Key} to {changedId.Value}, moving its notifications.");
                            _notificationsRepository.ChangeBookId(changedId.Key, changedId.Value);
                        }

                        foreach (var bookId in _titleTracker.CompleteLookup(currentRequests.Keys, lookup, DateTime.UtcNow))
                        {
                            _logger.LogWarning($"Removing notifications for book with Goodreads ID {bookId} for {currentRequests[bookId].Count} user(s), as it could not be looked up for {TitleTracker.MaxFailedDays} days.");

                            foreach (var userId in currentRequests[bookId])
                            {
                                _notificationsRepository.RemoveNotification(userId, bookId);
                            }
                        }

                        foreach (KeyValuePair<int, HashSet<string>> request in currentRequests.Where(x => availableBooks.ContainsKey(x.Key)))
                        {
                            if (_tokenSource.IsCancellationRequested)
                                return;

                            try
                            {
                                HashSet<string> userNotified = await _notifier.NotifyBookAsync(request.Value.ToArray(), availableBooks[request.Key], _tokenSource.Token);

                                foreach (string userId in userNotified)
                                {
                                    _notificationsRepository.RemoveNotification(userId, request.Key);
                                }
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "An error occurred while processing book notifications: " + ex.Message);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "An error occurred while retrieving all book notification: " + ex.Message);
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
            catch
            {
                _tokenSource.Dispose();
                _tokenSource = new CancellationTokenSource();
            }
        }
    }
}
