using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DSharpPlus;
using DSharpPlus.Entities;
using Microsoft.Extensions.Logging;
using Requestrr.WebApi.RequestrrBot.ChatClients.Discord;
using Requestrr.WebApi.RequestrrBot.Extensions;
using Requestrr.WebApi.RequestrrBot.Locale;
using Requestrr.WebApi.RequestrrBot.Books;

namespace Requestrr.WebApi.RequestrrBot.Notifications.Books
{
    public class ChannelBookNotifier : IBookNotifier
    {
        private readonly DiscordClient _discordClient;
        private readonly ulong[] _channelIds;
        private readonly ILogger _logger;

        public ChannelBookNotifier(
            DiscordClient discordClient,
            ulong[] channelIds,
            ILogger logger)
        {
            _discordClient = discordClient;
            _channelIds = channelIds;
            _logger = logger;
        }

        public async Task<HashSet<string>> NotifyBookAsync(IReadOnlyCollection<string> userIds, Book book, CancellationToken token)
        {
            if (_discordClient.Guilds.Any())
            {
                var discordUserIds = new HashSet<ulong>(userIds.Select(x => ulong.Parse(x)));
                var userNotified = new HashSet<ulong>();

                var channels = GetNotificationChannels();
                await HandleRemovedUsersAsync(discordUserIds, userNotified, token);

                foreach (var channel in channels)
                {
                    if (token.IsCancellationRequested)
                        return new HashSet<string>(userNotified.Select(x => x.ToString()));

                    try
                    {
                        await NotifyUsersInChannel(book, discordUserIds, userNotified, channel);
                        await Task.Delay(TimeSpan.FromSeconds(1));
                    }
                    catch (System.Exception ex)
                    {
                        _logger.LogError(ex, $"An error occurred while sending a book notification to channel \"{channel?.Name}\" in server \"{channel?.Guild?.Name}\": " + ex.Message);
                    }
                }

                return new HashSet<string>(userNotified.Select(x => x.ToString()));
            }

            return new HashSet<string>();
        }

        private DiscordChannel[] GetNotificationChannels()
        {
            return _discordClient.Guilds
                .SelectMany(x => x.Value.Channels.Values)
                .Where(x => _channelIds.Contains(x.Id))
                .OfType<DiscordChannel>()
                .ToArray();
        }

        private async Task HandleRemovedUsersAsync(HashSet<ulong> discordUserIds, HashSet<ulong> userNotified, CancellationToken token)
        {
            foreach (var missingUserIds in await _discordClient.FindRemovedUsersAsync(discordUserIds, _logger, token))
            {
                userNotified.Add(missingUserIds);
                _logger.LogWarning($"Removing book notification for user with ID {missingUserIds} as it could not be found in any of the guilds.");
            }
        }

        private static async Task NotifyUsersInChannel(Book book, HashSet<ulong> discordUserIds, HashSet<ulong> userNotified, DiscordChannel channel)
        {
            var usersToNotify = channel.Users
                .Where(x => discordUserIds.Contains(x.Id))
                .Where(x => !userNotified.Contains(x.Id));

            if (usersToNotify.Any())
            {
                var messageBuilder = new StringBuilder();
                messageBuilder.AppendLine(Language.Current.DiscordNotificationBookChannel.ReplaceTokens(book));

                foreach (var user in usersToNotify)
                {
                    var userMentionText = $"{user.Mention} ";

                    if (messageBuilder.Length + userMentionText.Length < DiscordConstants.MaxMessageLength)
                        messageBuilder.Append(userMentionText);
                }

                await channel.SendMessageAsync(messageBuilder.ToString(), DiscordBookUserInterface.GenerateBookDetails(book));

                foreach (var user in usersToNotify)
                {
                    userNotified.Add(user.Id);
                }
            }
        }
    }
}
