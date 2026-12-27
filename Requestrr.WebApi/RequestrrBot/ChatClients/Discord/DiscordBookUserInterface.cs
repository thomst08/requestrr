using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DSharpPlus;
using DSharpPlus.Entities;
using Requestrr.WebApi.RequestrrBot.Books;
using Requestrr.WebApi.RequestrrBot.Locale;

namespace Requestrr.WebApi.RequestrrBot.ChatClients.Discord
{
    public class DiscordBookUserInterface : IBookUserInterface
    {
        private readonly DiscordInteraction _interactionContext;
        private readonly DiscordSettingsProvider _settingsProvider;

        public DiscordBookUserInterface(DiscordInteraction interactionContext, DiscordSettingsProvider settingsProvider)
        {
            _interactionContext = interactionContext;
            _settingsProvider = settingsProvider;
        }

        public async Task ShowBookSelection(BookRequest request, IReadOnlyList<Book> books)
        {
            var options = books.Take(15).Select(x => new DiscordSelectComponentOption(GetFormattedBookTitle(x), $"{request.CategoryId}/{x.SelectionId}", LimitStringSize(x.Author))).ToList();
            var select = new DiscordSelectComponent($"BRS/{_interactionContext.User.Id}/{request.CategoryId}", LimitStringSize(Language.Current.DiscordCommandBookRequestHelpDropdown), options);

            await _interactionContext.EditOriginalResponseAsync(new DiscordWebhookBuilder().AddComponents(select).WithContent(Language.Current.DiscordCommandBookRequestHelp));
        }

        public async Task DisplaySlowSearchAsync(string bookName)
        {
            await _interactionContext.EditOriginalResponseAsync(new DiscordWebhookBuilder().WithContent(Language.Current.DiscordCommandBookSearchingSlow.ReplaceTokens(LanguageTokens.BookTitle, bookName)));
        }

        public async Task WarnSearchFailedAsync(string bookName)
        {
            await _interactionContext.EditOriginalResponseAsync(new DiscordWebhookBuilder().WithContent(Language.Current.DiscordCommandBookSearchingFailed.ReplaceTokens(LanguageTokens.BookTitle, bookName)));
        }

        public async Task WarnBookDetailsFailedAsync()
        {
            await _interactionContext.EditOriginalResponseAsync(new DiscordWebhookBuilder().WithContent(Language.Current.DiscordCommandBookDetailsFailed));
        }

        public async Task WarnNoBookFoundAsync(string bookName)
        {
            await _interactionContext.EditOriginalResponseAsync(new DiscordWebhookBuilder().WithContent(Language.Current.DiscordCommandBookNotFound.ReplaceTokens(LanguageTokens.BookTitle, bookName)));
        }

        public async Task WarnBookAlreadyRequestedAsync(Book book)
        {
            var requestButton = new DiscordButtonComponent(ButtonStyle.Primary, $"BMM/{_interactionContext.User.Id}/{book.DownloadClientId}", Language.Current.DiscordCommandRequestedButton, true);
            var builder = (await AddPreviousDropdownsAsync(book, new DiscordWebhookBuilder().AddEmbed(GenerateBookDetails(book)))).AddComponents(requestButton).WithContent(Language.Current.DiscordCommandBookRequestAlreadyExist);
            await _interactionContext.EditOriginalResponseAsync(builder);
        }

        public async Task WarnBookAlreadyAvailableAsync(Book book)
        {
            var requestButton = new DiscordButtonComponent(ButtonStyle.Primary, $"BMM/{_interactionContext.User.Id}/{book.DownloadClientId}", Language.Current.DiscordCommandAvailableButton, true);
            var builder = (await AddPreviousDropdownsAsync(book, new DiscordWebhookBuilder().AddEmbed(GenerateBookDetails(book)))).AddComponents(requestButton).WithContent(Language.Current.DiscordCommandBookAlreadyAvailable);
            await _interactionContext.EditOriginalResponseAsync(builder);
        }

        public async Task WarnBookUnavailableAndAlreadyHasNotificationAsync(Book book)
        {
            var requestButton = new DiscordButtonComponent(ButtonStyle.Primary, $"BMM/{_interactionContext.User.Id}/{book.DownloadClientId}", Language.Current.DiscordCommandRequestedButton, true);
            var builder = (await AddPreviousDropdownsAsync(book, new DiscordWebhookBuilder().AddEmbed(GenerateBookDetails(book)))).AddComponents(requestButton).WithContent(Language.Current.DiscordCommandBookRequestAlreadyExistNotified);
            await _interactionContext.EditOriginalResponseAsync(builder);
        }

        public async Task AskForNotificationRequestAsync(Book book)
        {
            var notifyButton = new DiscordButtonComponent(ButtonStyle.Primary, $"BNR/{_interactionContext.User.Id}/{book.DownloadClientId}", Language.Current.DiscordCommandNotifyMe, false, new DiscordComponentEmoji(DiscordEmoji.FromUnicode("🔔")));
            var builder = (await AddPreviousDropdownsAsync(book, new DiscordWebhookBuilder().AddEmbed(GenerateBookDetails(book)))).AddComponents(notifyButton).WithContent(Language.Current.DiscordCommandBookNotificationRequest);
            await _interactionContext.EditOriginalResponseAsync(builder);
        }

        public async Task DisplayNotificationSuccessAsync(Book book)
        {
            var successButton = new DiscordButtonComponent(ButtonStyle.Success, $"0/1/0", Language.Current.DiscordCommandNotifyMeSuccess);
            var builder = (await AddPreviousDropdownsAsync(book, new DiscordWebhookBuilder().AddEmbed(GenerateBookDetails(book)))).AddComponents(successButton).WithContent(Language.Current.DiscordCommandBookNotificationSuccess.ReplaceTokens(book));
            await _interactionContext.EditOriginalResponseAsync(builder);
        }

        public async Task DisplayRequestSuccessAsync(Book book)
        {
            var successButton = new DiscordButtonComponent(ButtonStyle.Success, $"0/1/0", Language.Current.DiscordCommandRequestButtonSuccess);

            var details = GenerateBookDetails(book);
            var builder = (await AddPreviousDropdownsAsync(book, new DiscordWebhookBuilder().AddEmbed(details))).AddComponents(successButton).WithContent(Language.Current.DiscordCommandBookRequestSuccess.ReplaceTokens(book));
            await _interactionContext.EditOriginalResponseAsync(builder);
            await SendAdminRequestMessageAsync(book, details, Language.Current.DiscordCommandRequestApproved);
        }

        public async Task DisplayRequestDeniedAsync(Book book)
        {
            var deniedButton = new DiscordButtonComponent(ButtonStyle.Danger, $"0/1/0", Language.Current.DiscordCommandRequestButtonDenied);

            var details = GenerateBookDetails(book);
            var builder = (await AddPreviousDropdownsAsync(book, new DiscordWebhookBuilder().AddEmbed(details))).AddComponents(deniedButton).WithContent(Language.Current.DiscordCommandBookRequestDenied);
            await _interactionContext.EditOriginalResponseAsync(builder);
            await SendAdminRequestMessageAsync(book, details, Language.Current.DiscordCommandRequestDenied);
        }

        public async Task DisplayBookDetailsAsync(BookRequest request, Book book)
        {
            var message = Language.Current.DiscordCommandBookRequestConfirm;

            if (DateTime.TryParse(book.ReleaseDate, out var releaseDate) && releaseDate > DateTime.UtcNow)
            {
                message = Language.Current.DiscordCommandBookNotReleased;
            }

            var requestButton = new DiscordButtonComponent(ButtonStyle.Primary, $"BRC/{_interactionContext.User.Id}/{request.CategoryId}/{book.SelectionId}", Language.Current.DiscordCommandRequestButton);
            var builder = (await AddPreviousDropdownsAsync(book, new DiscordWebhookBuilder().AddEmbed(GenerateBookDetails(book)))).AddComponents(requestButton).WithContent(message);
            await _interactionContext.EditOriginalResponseAsync(builder);
        }

        private async Task<DiscordWebhookBuilder> AddPreviousDropdownsAsync(Book book, DiscordWebhookBuilder builder)
        {
            var previousBookSelector = (DiscordSelectComponent)(await _interactionContext.GetOriginalResponseAsync()).FilterComponents<DiscordSelectComponent>().FirstOrDefault();

            if (previousBookSelector != null)
            {
                builder.AddComponents(new DiscordSelectComponent(previousBookSelector.CustomId, GetFormattedBookTitle(book), previousBookSelector.Options));
            }

            return builder;
        }

        private async Task SendAdminRequestMessageAsync(Book book, DiscordEmbed baseEmbed, string statusMessage)
        {
            var settings = _settingsProvider.Provide();
            if (!settings.RequestApprovalEnabled || !settings.RequestApprovalAdminChannelAllRequests || settings.RequestApprovalAdminChannelIds == null || !settings.RequestApprovalAdminChannelIds.Any())
            {
                return;
            }

            var embed = new DiscordEmbedBuilder(baseEmbed).Build();
            var adminMessage = Language.Current.DiscordCommandRequestAdminSummary
                .ReplaceTokens(LanguageTokens.AuthorUsername, _interactionContext.User.Username)
                .ReplaceTokens(LanguageTokens.RequestStatus, statusMessage);

            var builder = new DiscordMessageBuilder()
                .WithContent(adminMessage)
                .AddEmbed(embed);

            foreach (var channelId in settings.RequestApprovalAdminChannelIds)
            {
                if (!ulong.TryParse(channelId, out var parsedChannelId))
                {
                    continue;
                }

                var channel = _interactionContext.Guild?.GetChannel(parsedChannelId);
                if (channel != null)
                {
                    await channel.SendMessageAsync(builder);
                }
            }
        }

        public static DiscordEmbed GenerateBookDetails(Book book)
        {
            var embedBuilder = new DiscordEmbedBuilder()
                // Book titles can exceed the 256 characters that Discord allows
                .WithTitle(LimitStringSize($"{book.Title} {(!string.IsNullOrWhiteSpace(book.ReleaseDate) && book.ReleaseDate.Length >= 4 ? $"({book.ReleaseDate.Substring(0, 4)})" : string.Empty)}", 256))
                .WithTimestamp(DateTime.Now)
                .WithUrl($"https://www.goodreads.com/book/show/{book.ForeignEditionId}")
                .WithFooter("Powered by Requestrr");

            if (!string.IsNullOrWhiteSpace(book.Overview))
            {
                embedBuilder.WithDescription(book.Overview.Substring(0, Math.Min(book.Overview.Length, 255)) + "(...)");
            }

            if (!string.IsNullOrEmpty(book.PosterPath) && book.PosterPath.StartsWith("http", StringComparison.InvariantCultureIgnoreCase)) embedBuilder.WithImageUrl(book.PosterPath);
            if (!string.IsNullOrWhiteSpace(book.Author)) embedBuilder.AddField($"__{Language.Current.DiscordEmbedBookAuthor}__", book.Author, true);

            return embedBuilder.Build();
        }

        private string GetFormattedBookTitle(Book book)
        {
            var releaseDate = !string.IsNullOrWhiteSpace(book.ReleaseDate) && book.ReleaseDate.Length >= 4 ? book.ReleaseDate.Substring(0, 4) : null;

            if (releaseDate != null)
            {
                return $"{LimitStringSize(book.Title, 93)} ({releaseDate})";
            }

            return LimitStringSize(book.Title);
        }

        private static string LimitStringSize(string value, int limit = 100)
        {
            return value.Count() > limit ? value[..(limit - 3)] + "..." : value;
        }
    }
}
