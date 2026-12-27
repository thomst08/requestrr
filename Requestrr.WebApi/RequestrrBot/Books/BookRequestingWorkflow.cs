using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Requestrr.WebApi.RequestrrBot.Logging;

namespace Requestrr.WebApi.RequestrrBot.Books
{
    public class BookRequestingWorkflow
    {
        private readonly BookUserRequester _user;
        private readonly int _categoryId;
        private readonly string _categoryName;
        private readonly IBookSearcher _searcher;
        private readonly IBookRequester _requester;
        private readonly IBookUserInterface _userInterface;
        private readonly IBookNotificationWorkflow _notificationWorkflow;
        private readonly IRequestLogger _requestLogger;

        /// <summary>
        /// How long to search before telling the user that it is slow
        /// </summary>
        private readonly TimeSpan _slowSearchNotice = TimeSpan.FromSeconds(10);

        /// <summary>
        /// Readarr gives up on its metadata server after 100 seconds and then returns nothing, so the workflow retries an empty search that took at least this long
        /// </summary>
        private readonly TimeSpan _metadataTimeout = TimeSpan.FromSeconds(90);

        /// <summary>
        /// The workflow starts no new attempt after this, as Discord accepts answers for only 15 minutes
        /// </summary>
        private readonly TimeSpan _searchDeadline = TimeSpan.FromMinutes(10);

        public BookRequestingWorkflow(
            BookUserRequester user,
            int categoryId,
            string categoryName,
            IBookSearcher searcher,
            IBookRequester requester,
            IBookUserInterface userInterface,
            IBookNotificationWorkflow notificationWorkflow,
            IRequestLogger requestLogger)
        {
            _user = user;
            _categoryId = categoryId;
            _categoryName = categoryName;
            _searcher = searcher;
            _requester = requester;
            _userInterface = userInterface;
            _notificationWorkflow = notificationWorkflow;
            _requestLogger = requestLogger;
        }

        public async Task SearchBookAsync(string bookName)
        {
            IReadOnlyList<Book> searchedBooks;
            bookName = bookName.Replace(".", " ");

            try
            {
                var search = SearchUntilAnsweredAsync(bookName);

                if (await Task.WhenAny(search, Task.Delay(_slowSearchNotice)) != search)
                    await _userInterface.DisplaySlowSearchAsync(bookName);

                searchedBooks = await search;
            }
            catch
            {
                await _userInterface.WarnSearchFailedAsync(bookName);
                throw;
            }

            var selectableBooks = searchedBooks.Where(x => x.SelectionId != null).ToList();

            if (selectableBooks.Count > 1)
            {
                await _userInterface.ShowBookSelection(new BookRequest(_user, _categoryId), selectableBooks);
            }
            else if (selectableBooks.Count == 1)
            {
                try
                {
                    await HandleBookSelectionAsync(selectableBooks.Single().SelectionId);
                }
                catch
                {
                    await _userInterface.WarnBookDetailsFailedAsync();
                    throw;
                }
            }
            else
            {
                await _userInterface.WarnNoBookFoundAsync(bookName);
            }
        }

        private async Task<IReadOnlyList<Book>> SearchUntilAnsweredAsync(string bookName)
        {
            var total = Stopwatch.StartNew();

            while (true)
            {
                var attempt = Stopwatch.StartNew();

                try
                {
                    var books = await _searcher.SearchBookAsync(new BookRequest(_user, _categoryId), bookName);

                    if (books.Any() || attempt.Elapsed < _metadataTimeout)
                        return books;
                }
                catch when (attempt.Elapsed >= _metadataTimeout && total.Elapsed < _searchDeadline)
                {
                    // The search probably timed out; the metadata server may have the answer by the next attempt
                }

                if (total.Elapsed >= _searchDeadline)
                    throw new TimeoutException($"Readarr did not answer the search for {bookName} in time");
            }
        }

        public async Task HandleBookSelectionAsync(string bookId)
        {
            var book = await _searcher.GetBookDetailsAsync(new BookRequest(_user, _categoryId), bookId);

            if (book == null)
            {
                await _userInterface.WarnBookDetailsFailedAsync();
                return;
            }

            if (CanBeRequested(book))
            {
                await _userInterface.DisplayBookDetailsAsync(new BookRequest(_user, _categoryId), book);
            }
            else
            {
                if (book.Available)
                {
                    await _userInterface.WarnBookAlreadyAvailableAsync(book);
                }
                else
                {
                    await _notificationWorkflow.NotifyForExistingRequestAsync(_user.UserId, book);
                }
            }
        }

        public async Task RequestBookAsync(string bookId)
        {
            var book = await _searcher.GetBookDetailsAsync(new BookRequest(_user, _categoryId), bookId);

            if (book == null)
            {
                await _userInterface.WarnBookDetailsFailedAsync();
                return;
            }

            var result = await _requester.RequestBookAsync(new BookRequest(_user, _categoryId), book);

            if (result.WasDenied)
            {
                await _userInterface.DisplayRequestDeniedAsync(book);
                await _requestLogger.LogBookRequestAsync(_user.UserId, _user.Username, book.Title, book.ForeignBookId, _categoryName, false, "Request denied");
            }
            else
            {
                await _userInterface.DisplayRequestSuccessAsync(book);
                await _notificationWorkflow.NotifyForNewRequestAsync(_user.UserId, book);
                await _requestLogger.LogBookRequestAsync(_user.UserId, _user.Username, book.Title, book.ForeignBookId, _categoryName, true);
            }
        }

        private static bool CanBeRequested(Book book)
        {
            return !book.Available && !book.Requested;
        }
    }
}
