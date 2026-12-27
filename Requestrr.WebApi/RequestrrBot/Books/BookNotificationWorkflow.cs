using Requestrr.WebApi.RequestrrBot.Notifications.Books;
using System.Threading.Tasks;

namespace Requestrr.WebApi.RequestrrBot.Books
{
    public class BookNotificationWorkflow : IBookNotificationWorkflow
    {
        private readonly BookNotificationsRepository _notificationsRepository;
        private readonly IBookUserInterface _userInterface;
        private readonly IBookSearcher _bookSearcher;
        private readonly bool _automaticNotificationForNewRequests;


        public BookNotificationWorkflow(
            BookNotificationsRepository bookNotificationsRepository,
            IBookUserInterface userInterface,
            IBookSearcher bookSearcher,
            bool automaticNotificationForNewRequests
        )
        {
            _notificationsRepository = bookNotificationsRepository;
            _userInterface = userInterface;
            _bookSearcher = bookSearcher;
            _automaticNotificationForNewRequests = automaticNotificationForNewRequests;
        }


        public Task NotifyForNewRequestAsync(string userId, Book book)
        {
            if (_automaticNotificationForNewRequests)
            {
                _notificationsRepository.AddNotification(userId, int.Parse(book.ForeignBookId));
            }

            return Task.CompletedTask;
        }


        public async Task NotifyForExistingRequestAsync(string userId, Book book)
        {
            if (IsAlreadyNotified(userId, book))
            {
                await _userInterface.WarnBookUnavailableAndAlreadyHasNotificationAsync(book);
            }
            else
            {
                await _userInterface.AskForNotificationRequestAsync(book);
            }
        }


        public async Task<Book> AddNotificationAsync(string userId, string bookId)
        {
            var book = await _bookSearcher.GetBookDetailsAsync(new BookRequest(null, int.MinValue), bookId);

            if (book == null)
            {
                await _userInterface.WarnBookDetailsFailedAsync();
                return null;
            }

            _notificationsRepository.AddNotification(userId, int.Parse(book.ForeignBookId));
            await _userInterface.DisplayNotificationSuccessAsync(book);
            return book;
        }


        private bool IsAlreadyNotified(string userId, Book book)
        {
            return _notificationsRepository.HasNotification(userId, int.Parse(book.ForeignBookId));
        }
    }
}
