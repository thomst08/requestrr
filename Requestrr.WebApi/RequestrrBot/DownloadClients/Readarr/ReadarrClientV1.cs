using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Requestrr.WebApi.Extensions;
using Requestrr.WebApi.RequestrrBot.Books;
using Requestrr.WebApi.RequestrrBot.Notifications;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using static Requestrr.WebApi.RequestrrBot.DownloadClients.Readarr.ReadarrClient;

namespace Requestrr.WebApi.RequestrrBot.DownloadClients.Readarr
{
    public class ReadarrClientV1 : IBookSearcher, IBookRequester
    {
        private IHttpClientFactory _httpClientFactory;
        private readonly ILogger<ReadarrClient> _logger;
        private ReadarrSettingsProvider _readarrSettingProvider;
        private ReadarrSettings _readarrSettings => _readarrSettingProvider.Provide();

        private string BaseURL => GetBaseURL(_readarrSettings);


        public ReadarrClientV1(IHttpClientFactory httpClientFactory, ILogger<ReadarrClient> logger, ReadarrSettingsProvider readarrSettingsProvider)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
            _readarrSettingProvider = readarrSettingsProvider;
        }

        public static async Task TestConnectionAsync(HttpClient httpClient, ILogger<ReadarrClient> logger, ReadarrSettings settings)
        {
            if (!string.IsNullOrWhiteSpace(settings.BaseUrl) && !settings.BaseUrl.StartsWith("/"))
            {
                throw new Exception("Invalid base URL, must start with /");
            }

            var testSuccessful = false;

            try
            {
                var response = await HttpGetAsync(httpClient, settings, $"{GetBaseURL(settings)}/config/host");

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    throw new Exception("Invalid api key");
                }
                else if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    throw new Exception("Incorrect api version");
                }

                try
                {
                    var responseString = await response.Content.ReadAsStringAsync();
                    dynamic jsonResponse = JObject.Parse(responseString);

                    if (!jsonResponse.urlBase.ToString().Equals(settings.BaseUrl, StringComparison.InvariantCultureIgnoreCase))
                    {
                        throw new Exception("Base url does not match what is set in Readarr");
                    }
                }
                catch
                {
                    throw new Exception("Base url does not match what is set in Readarr");
                }

                testSuccessful = true;
            }
            catch (HttpRequestException ex)
            {
                logger.LogWarning(ex, "Error while testing Readarr connection: " + ex.Message);
                throw new Exception("Invalid host and/or port");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Error while testing Readarr connection: " + ex.Message);

                if (ex.GetType() == typeof(Exception))
                {
                    throw;
                }
                else
                {
                    throw new Exception("Invalid host and/or port");
                }
            }

            if (!testSuccessful)
            {
                throw new Exception("Invalid host and/or port");
            }
        }



        public static async Task<IList<JSONRootPath>> GetRootPaths(HttpClient httpClient, ILogger<ReadarrClient> logger, ReadarrSettings settings)
        {
            try
            {
                HttpResponseMessage response = await HttpGetAsync(httpClient, settings, $"{GetBaseURL(settings)}/rootfolder");
                string jsonResponse = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<IList<JSONRootPath>>(jsonResponse);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "An error while getting Readarr root paths: " + ex.Message);
            }

            throw new Exception("An error occurred while getting Readarr root paths");
        }


        public static async Task<IList<JSONProfile>> GetProfiles(HttpClient httpClient, ILogger<ReadarrClient> logger, ReadarrSettings settings)
        {
            try
            {
                HttpResponseMessage response = await HttpGetAsync(httpClient, settings, $"{GetBaseURL(settings)}/qualityprofile");
                string jsonResponse = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<IList<JSONProfile>>(jsonResponse);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "An error while getting Readarr profiles: " + ex.Message);
            }

            throw new Exception("An error occurred while getting Readarr profiles");
        }

        public static async Task<IList<JSONProfile>> GetMetadataProfiles(HttpClient httpClient, ILogger<ReadarrClient> logger, ReadarrSettings settings)
        {
            try
            {
                HttpResponseMessage response = await HttpGetAsync(httpClient, settings, $"{GetBaseURL(settings)}/metadataprofile");
                string jsonResponse = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<IList<JSONProfile>>(jsonResponse);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "An error while getting Readarr metadata profiles: " + ex.Message);
            }

            throw new Exception("An error occurred while getting Readarr metadata profiles");
        }

        public static async Task<IList<JSONTag>> GetTags(HttpClient httpClient, ILogger<ReadarrClient> logger, ReadarrSettings settings)
        {
            try
            {
                HttpResponseMessage response = await HttpGetAsync(httpClient, settings, $"{GetBaseURL(settings)}/tag");
                string jsonResponse = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<IList<JSONTag>>(jsonResponse);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "An error while getting Readarr tags: " + ex.Message);
            }

            throw new Exception("An error occurred while getting Readarr tags");
        }


        public async Task<IReadOnlyList<Book>> SearchBookAsync(BookRequest request, string bookName)
        {
            try
            {
                return (await SearchBooksAsync(bookName.ToLower().Trim())).Select(Convert).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while searching for book with Readarr: " + ex.Message);
            }

            throw new Exception("An error occurred while searching for book with Readarr");
        }

        /// <summary>
        /// Gets a book by its Readarr id, or by its edition id when the given id starts with <see cref="Book.EditionPrefix"/>
        /// </summary>
        public async Task<Book> GetBookDetailsAsync(BookRequest request, string bookId)
        {
            try
            {
                var book = await FindBookAsync(bookId);
                return book != null ? Convert(book) : null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"An error occurred while getting book details for {bookId} with Readarr: " + ex.Message);
            }

            throw new Exception("An error occurred while getting book details with Readarr");
        }

        public async Task<Dictionary<int, Book>> SearchAvailableBooksAsync(HashSet<int> bookIds, TitleLookup lookup, CancellationToken token)
        {
            try
            {
                var convertedBooks = new List<Book>();

                foreach (var bookId in bookIds)
                {
                    try
                    {
                        var existingBook = await FindExistingBookByForeignIdAsync(bookId);
                        await lookup.AddResultAsync(bookId, ConvertToTrackedTitle(existingBook), async x => ConvertToTrackedTitle(await FindBookAsync(x)));

                        if (existingBook != null && Convert(existingBook).Available)
                        {
                            // The book found by its foreign id has no author
                            convertedBooks.Add(Convert(await FindExistingBookAsync(existingBook.id.Value)));
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, $"An error occurred while checking if the book with Goodreads id \"{bookId}\" is available with Readarr: " + ex.Message);
                    }
                }

                return convertedBooks.Where(x => x.Available).ToDictionary(x => int.Parse(x.ForeignBookId), x => x);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while searching available books with Readarr: " + ex.Message);
            }

            throw new Exception("An error occurred while searching available books with Readarr");
        }

        public async Task<BookRequestResult> RequestBookAsync(BookRequest request, Book book)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(book.DownloadClientId))
                {
                    await CreateBookInReadarr(request, book);
                }
                else
                {
                    await UpdateExistingBook(request, book);
                }

                return new BookRequestResult();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"An error while requesting book \"{book.Title}\" from Readarr: " + ex.Message);
            }

            throw new Exception("An error occurred while requesting a book from Readarr");
        }

        private async Task CreateBookInReadarr(BookRequest request, Book book)
        {
            ReadarrCategory category = null;

            try
            {
                category = _readarrSettings.Categories.Single(x => x.Id == request.CategoryId);
            }
            catch
            {
                _logger.LogError($"An error occurred while requesting book \"{book.Title}\" from Readarr, could not find category with id {request.CategoryId}");
                throw new Exception($"An error occurred while requesting book \"{book.Title}\" from Readarr, could not find category with id {request.CategoryId}");
            }

            _logger.LogIfCategoryIncomplete("Readarr", category.Name, category.ProfileId, category.RootFolder);

            var jsonBook = await SearchBookByForeignEditionIdAsync(book.ForeignEditionId) ?? throw new Exception($"Book \"{book.Title}\" could not be found");

            if (jsonBook.author.id.HasValue)
            {
                await TagExistingAuthorAsync(request, jsonBook.author.id.Value);
            }

            var response = await HttpPostAsync($"{BaseURL}/book", JsonConvert.SerializeObject(new
            {
                title = jsonBook.title,
                foreignBookId = jsonBook.foreignBookId,
                anyEditionOk = true, // Readarr returns false when searching for one edition
                monitored = _readarrSettings.MonitorNewRequests,
                editions = new[] { new { foreignEditionId = jsonBook.foreignEditionId, monitored = true } },
                // Readarr ignores these settings when it already has the author
                author = new
                {
                    foreignAuthorId = jsonBook.author.foreignAuthorId,
                    authorName = jsonBook.author.authorName,
                    qualityProfileId = category.ProfileId,
                    metadataProfileId = category.MetadataProfileId,
                    monitored = _readarrSettings.MonitorNewRequests,
                    monitorNewItems = "none", // The user wants only the requested book, not everything by the author
                    tags = JToken.FromObject(await GetTagsForRequestAsync(request, category.Tags)),
                    rootFolderPath = category.RootFolder,
                    addOptions = new
                    {
                        // Readarr ignores this value for the books when booksToMonitor is set, but "none" also unmonitors the author.
                        // Readarr then ignores new releases after the first search.
                        monitor = _readarrSettings.MonitorNewRequests ? "existing" : "none",
                        booksToMonitor = _readarrSettings.MonitorNewRequests ? new[] { jsonBook.foreignBookId } : Array.Empty<string>()
                    }
                },
                addOptions = new
                {
                    searchForNewBook = _readarrSettings.SearchNewRequests
                }
            }));

            await response.ThrowIfNotSuccessfulAsync("ReadarrBookCreation failed", x => x.message);
        }

        private async Task UpdateExistingBook(BookRequest request, Book book)
        {
            var readarrBookId = int.Parse(book.DownloadClientId);
            var response = await HttpGetAsync($"{BaseURL}/book/{readarrBookId}");

            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    await CreateBookInReadarr(request, book);
                    return;
                }

                await response.ThrowIfNotSuccessfulAsync("ReadarrGetBook failed", x => x.message);
            }

            var jsonResponse = await response.Content.ReadAsStringAsync();
            var readarrBook = JsonConvert.DeserializeObject<JSONBook>(jsonResponse);

            await TagExistingAuthorAsync(request, readarrBook.authorId);

            // Readarr omits the editions from the book, but needs them to update it as a whole
            response = await HttpPutAsync($"{BaseURL}/book/monitor", JsonConvert.SerializeObject(new
            {
                bookIds = new[] { readarrBookId },
                monitored = _readarrSettings.MonitorNewRequests
            }));

            await response.ThrowIfNotSuccessfulAsync("ReadarrUpdateBook failed", x => x.message);

            if (_readarrSettings.SearchNewRequests)
            {
                try
                {
                    response = await HttpPostAsync($"{BaseURL}/command", JsonConvert.SerializeObject(new
                    {
                        name = "BookSearch",
                        bookIds = new[] { readarrBookId }
                    }));

                    await response.ThrowIfNotSuccessfulAsync("ReadarrBookSearchCommand failed", x => x.message);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"An error while sending search command for book \"{book.Title}\" to Readarr: " + ex.Message);
                    throw;
                }
            }
        }

        /// <summary>
        /// Returns the category tags, plus the requester's tag when auto tagging is enabled
        /// </summary>
        private async Task<int[]> GetTagsForRequestAsync(BookRequest request, int[] categoryTags)
        {
            if (!_readarrSettings.AutoTagRequesters)
            {
                return categoryTags;
            }

            try
            {
                return await RequesterTagHelper.GetTagsWithRequester(
                    categoryTags,
                    request.User.Username,
                    BaseURL,
                    async () => await GetTagsAsync(),
                    async label => await CreateTagAsync(label),
                    t => t.label,
                    t => t.id,
                    _logger);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"Failed to create/resolve requester tag for user \"{request.User.Username}\", proceeding without user tag");
                return categoryTags;
            }
        }

        private async Task<IList<JSONTag>> GetTagsAsync()
        {
            var response = await HttpGetAsync($"{BaseURL}/tag");
            var jsonResponse = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<IList<JSONTag>>(jsonResponse);
        }

        private async Task<JSONTag> CreateTagAsync(string label)
        {
            var response = await HttpPostAsync($"{BaseURL}/tag", JsonConvert.SerializeObject(new { label, id = 0 }));
            await response.ThrowIfNotSuccessfulAsync("ReadarrTagCreation failed", x => x.message);
            var jsonResponse = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<JSONTag>(jsonResponse);
        }

        /// <summary>
        /// Adds the requester's tag to the author, as Readarr has no tags on books
        /// </summary>
        private async Task TagExistingAuthorAsync(BookRequest request, int authorId)
        {
            var tags = await GetTagsForRequestAsync(request, Array.Empty<int>());

            if (tags.Length == 0)
            {
                return;
            }

            try
            {
                var response = await HttpPutAsync($"{BaseURL}/author/editor", JsonConvert.SerializeObject(new { authorIds = new[] { authorId }, tags, applyTags = "add" }));
                await response.ThrowIfNotSuccessfulAsync("ReadarrTagAuthor failed", x => x.message);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"Failed to tag author {authorId} with the requester, proceeding without user tag");
            }
        }

        private async Task<JSONBook> FindBookAsync(string bookId)
        {
            if (bookId != null && bookId.StartsWith(Book.EditionPrefix))
            {
                return await SearchBookByForeignEditionIdAsync(bookId.Substring(Book.EditionPrefix.Length));
            }

            return int.TryParse(bookId, out int id) && id > 0 ? await FindExistingBookAsync(id) : null;
        }

        private async Task<JSONBook> FindExistingBookAsync(int bookId)
        {
            var response = await HttpGetAsync($"{BaseURL}/book/{bookId}");

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            await response.ThrowIfNotSuccessfulAsync("ReadarrGetBook failed", x => x.message);

            var jsonResponse = await response.Content.ReadAsStringAsync();
            var jsonBook = JsonConvert.DeserializeObject<JSONBook>(jsonResponse);

            // Readarr omits the overview from the book
            response = await HttpGetAsync($"{BaseURL}/book/{bookId}/overview");

            if (response.IsSuccessStatusCode)
            {
                jsonResponse = await response.Content.ReadAsStringAsync();
                jsonBook.overview = JsonConvert.DeserializeObject<JSONBook>(jsonResponse).overview;
            }

            return jsonBook;
        }

        /// <summary>
        /// Finds a library book by its Goodreads work id, which Readarr also uses as the title slug
        /// </summary>
        private async Task<JSONBook> FindExistingBookByForeignIdAsync(int foreignBookId)
        {
            var response = await HttpGetAsync($"{BaseURL}/book?titleSlug={foreignBookId}");
            await response.ThrowIfNotSuccessfulAsync("ReadarrGetBookByForeignId failed", x => x.message);

            var jsonResponse = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<List<JSONBook>>(jsonResponse).FirstOrDefault(x => x.foreignBookId == foreignBookId.ToString());
        }

        private async Task<JSONBook> SearchBookByForeignEditionIdAsync(string foreignEditionId)
        {
            return (await SearchBooksAsync($"edition:{foreignEditionId}")).FirstOrDefault(x => x.foreignEditionId == foreignEditionId);
        }

        /// <summary>
        /// Searches with /search because, unlike /book/lookup, it returns each book's author and editions
        /// </summary>
        private async Task<IEnumerable<JSONBook>> SearchBooksAsync(string term)
        {
            var response = await HttpGetAsync($"{BaseURL}/search?term={Uri.EscapeDataString(term)}");
            await response.ThrowIfNotSuccessfulAsync("ReadarrBookSearch failed", x => x.message);

            var jsonResponse = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<List<JSONSearchResult>>(jsonResponse).Where(x => x.book != null).Select(x => x.book);
        }

        private static TrackedTitle ConvertToTrackedTitle(JSONBook jsonBook)
        {
            return jsonBook != null ? new TrackedTitle { Id = int.Parse(jsonBook.foreignBookId), ClientId = jsonBook.id.ToString(), Title = jsonBook.title } : null;
        }


        private Task<HttpResponseMessage> HttpGetAsync(string url)
        {
            return HttpGetAsync(CreateClient(), _readarrSettings, url);
        }

        private HttpClient CreateClient()
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromMinutes(2); // Longer than the 100 seconds Readarr waits for its metadata server
            return client;
        }

        private static async Task<HttpResponseMessage> HttpGetAsync(HttpClient client, ReadarrSettings settings, string url)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("Accept", "application/json");
            request.Headers.Add("X-Api-Key", settings.ApiKey);

            using (var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5)))
            {
                return await client.SendAsync(request, cts.Token);
            }
        }

        private async Task<HttpResponseMessage> HttpPostAsync(string url, string content)
        {
            var postRequest = new StringContent(content);
            postRequest.Headers.Clear();
            postRequest.Headers.Add("Content-Type", "application/json");
            postRequest.Headers.Add("X-Api-Key", _readarrSettings.ApiKey);

            var client = CreateClient();
            return await client.PostAsync(url, postRequest);
        }

        private async Task<HttpResponseMessage> HttpPutAsync(string url, string content)
        {
            var putRequest = new StringContent(content);
            putRequest.Headers.Clear();
            putRequest.Headers.Add("Content-Type", "application/json");
            putRequest.Headers.Add("X-Api-Key", _readarrSettings.ApiKey);

            var client = CreateClient();
            return await client.PutAsync(url, putRequest);
        }

        private static string GetBaseURL(ReadarrSettings settings)
        {
            var protocol = settings.UseSSL ? "https" : "http";
            return $"{protocol}://{settings.Hostname}:{settings.Port}{settings.BaseUrl}/api/v{settings.Version}";
        }

        private Book Convert(JSONBook jsonBook)
        {
            return new Book
            {
                DownloadClientId = jsonBook.id?.ToString(),
                Title = jsonBook.title,
                Author = jsonBook.author?.authorName,
                ForeignBookId = jsonBook.foreignBookId,
                ForeignEditionId = jsonBook.foreignEditionId,
                Available = jsonBook.statistics?.bookFileCount > 0,
                Requested = jsonBook.monitored,
                Overview = jsonBook.overview,
                PosterPath = GetPosterImageUrl(jsonBook.images),
                ReleaseDate = jsonBook.releaseDate
            };
        }

        private string GetPosterImageUrl(List<JSONImage> jsonImages)
        {
            var posterImage = jsonImages.Where(x => x.coverType.Equals("cover", StringComparison.InvariantCultureIgnoreCase)).FirstOrDefault();

            if (posterImage != null)
            {
                if (!string.IsNullOrWhiteSpace(posterImage.remoteUrl))
                {
                    return posterImage.remoteUrl;
                }

                return posterImage.url;
            }

            return string.Empty;
        }

        private class JSONSearchResult
        {
            public JSONBook book { get; set; }
        }

        private class JSONBook
        {
            public int? id { get; set; }
            public int authorId { get; set; }
            public string title { get; set; }
            public string overview { get; set; }
            public string releaseDate { get; set; }
            public string foreignBookId { get; set; }
            public string foreignEditionId { get; set; }
            public bool monitored { get; set; }
            public JSONAuthor author { get; set; }
            public List<JSONImage> images { get; set; }
            public JSONStatistics statistics { get; set; }
        }

        private class JSONAuthor
        {
            public int? id { get; set; }
            public string authorName { get; set; }
            public string foreignAuthorId { get; set; }
        }

        private class JSONImage
        {
            public string coverType { get; set; }
            public string url { get; set; }
            public string remoteUrl { get; set; }
        }

        private class JSONStatistics
        {
            public int bookFileCount { get; set; }
        }
    }
}
