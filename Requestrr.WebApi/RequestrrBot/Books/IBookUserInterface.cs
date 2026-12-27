using System.Collections.Generic;
using System.Threading.Tasks;

namespace Requestrr.WebApi.RequestrrBot.Books
{
    public interface IBookUserInterface
    {
        Task ShowBookSelection(BookRequest request, IReadOnlyList<Book> books);
        Task DisplaySlowSearchAsync(string bookName);
        Task WarnSearchFailedAsync(string bookName);
        Task WarnBookDetailsFailedAsync();
        Task WarnNoBookFoundAsync(string bookName);
        Task WarnBookAlreadyRequestedAsync(Book book);
        Task WarnBookAlreadyAvailableAsync(Book book);
        Task WarnBookUnavailableAndAlreadyHasNotificationAsync(Book book);
        Task AskForNotificationRequestAsync(Book book);
        Task DisplayNotificationSuccessAsync(Book book);
        Task DisplayBookDetailsAsync(BookRequest request, Book book);
        Task DisplayRequestDeniedAsync(Book book);
        Task DisplayRequestSuccessAsync(Book book);
    }
}
