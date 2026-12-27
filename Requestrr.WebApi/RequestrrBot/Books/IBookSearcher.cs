using Requestrr.WebApi.RequestrrBot.Notifications;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Requestrr.WebApi.RequestrrBot.Books
{
    public interface IBookSearcher
    {
        Task<IReadOnlyList<Book>> SearchBookAsync(BookRequest request, string bookName);
        Task<Book> GetBookDetailsAsync(BookRequest request, string bookId);
        Task<Dictionary<int, Book>> SearchAvailableBooksAsync(HashSet<int> bookIds, TitleLookup lookup, CancellationToken token);
    }
}
