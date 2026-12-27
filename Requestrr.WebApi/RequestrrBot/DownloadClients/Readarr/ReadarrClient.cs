using Microsoft.Extensions.Logging;
using Requestrr.WebApi.RequestrrBot.Books;
using Requestrr.WebApi.RequestrrBot.Notifications;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Requestrr.WebApi.RequestrrBot.DownloadClients.Readarr
{
    public class ReadarrClient : IBookSearcher, IBookRequester
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<ReadarrClient> _logger;
        private readonly ReadarrSettingsProvider _settingsProvider;

        public ReadarrClient(IHttpClientFactory httpClientFactory, ILogger<ReadarrClient> logger, ReadarrSettingsProvider settingsProvider)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
            _settingsProvider = settingsProvider;
        }

        public static Task TestConnectionAsync(HttpClient httpClient, ILogger<ReadarrClient> logger, ReadarrSettings settings)
        {
            return ReadarrClientV1.TestConnectionAsync(httpClient, logger, settings);
        }

        public static Task<IList<JSONRootPath>> GetRootPaths(HttpClient httpClient, ILogger<ReadarrClient> logger, ReadarrSettings settings)
        {
            return ReadarrClientV1.GetRootPaths(httpClient, logger, settings);
        }

        public static Task<IList<JSONProfile>> GetProfiles(HttpClient httpClient, ILogger<ReadarrClient> logger, ReadarrSettings settings)
        {
            return ReadarrClientV1.GetProfiles(httpClient, logger, settings);
        }

        public static Task<IList<JSONProfile>> GetMetadataProfiles(HttpClient httpClient, ILogger<ReadarrClient> logger, ReadarrSettings settings)
        {
            return ReadarrClientV1.GetMetadataProfiles(httpClient, logger, settings);
        }

        public static Task<IList<JSONTag>> GetTags(HttpClient httpClient, ILogger<ReadarrClient> logger, ReadarrSettings settings)
        {
            return ReadarrClientV1.GetTags(httpClient, logger, settings);
        }

        public Task<IReadOnlyList<Book>> SearchBookAsync(BookRequest request, string bookName)
        {
            return CreateInstance<IBookSearcher>().SearchBookAsync(request, bookName);
        }

        public Task<Book> GetBookDetailsAsync(BookRequest request, string bookId)
        {
            return CreateInstance<IBookSearcher>().GetBookDetailsAsync(request, bookId);
        }

        public Task<Dictionary<int, Book>> SearchAvailableBooksAsync(HashSet<int> bookIds, TitleLookup lookup, CancellationToken token)
        {
            return CreateInstance<IBookSearcher>().SearchAvailableBooksAsync(bookIds, lookup, token);
        }

        public Task<BookRequestResult> RequestBookAsync(BookRequest request, Book book)
        {
            return CreateInstance<IBookRequester>().RequestBookAsync(request, book);
        }

        public ReadarrSettings GetSettings()
        {
            return _settingsProvider.Provide();
        }


        private T CreateInstance<T>() where T : class
        {
            return new ReadarrClientV1(_httpClientFactory, _logger, _settingsProvider) as T;
        }

        public class JSONRootPath
        {
            public string path { get; set; }
            public int id { get; set; }
        }

        public class JSONProfile
        {
            public string name { get; set; }
            public int id { get; set; }
        }

        public class JSONTag
        {
            public string label { get; set; }
            public int id { get; set; }
        }
    }
}
