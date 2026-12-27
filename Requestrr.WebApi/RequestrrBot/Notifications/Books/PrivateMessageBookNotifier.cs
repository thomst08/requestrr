using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.Exceptions;
using Microsoft.Extensions.Logging;
using Requestrr.WebApi.RequestrrBot.ChatClients.Discord;
using Requestrr.WebApi.RequestrrBot.Locale;
using Requestrr.WebApi.RequestrrBot.Books;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Requestrr.WebApi.RequestrrBot.Notifications.Books
{
    public class PrivateMessageBookNotifier : IBookNotifier
    {
        private readonly DiscordClient _discordClient;
        private readonly ILogger _logger;

        public PrivateMessageBookNotifier(DiscordClient discordClient, ILogger logger)
        {
            _discordClient = discordClient;
            _logger = logger;
        }


        public async Task<HashSet<string>> NotifyBookAsync(IReadOnlyCollection<string> userIds, Book book, CancellationToken token)
        {
            HashSet<string> userNotified = new HashSet<string>();

            if (_discordClient.Guilds.Any())
            {
                foreach (string userId in userIds)
                {
                    if (token.IsCancellationRequested)
                        return userNotified;

                    try
                    {
                        DiscordMember user = null;
                        bool lookupFailed = false;
                        foreach (DiscordGuild guild in _discordClient.Guilds.Values)
                        {
                            try
                            {
                                user = await guild.GetMemberAsync(ulong.Parse(userId));
                                break;
                            }
                            catch (NotFoundException)
                            {
                                // Ignore and keep searching other guilds
                            }
                            catch (System.Exception ex)
                            {
                                lookupFailed = true;
                                _logger.LogError(ex, $"An error occurred while looking up user with ID {userId} for a book notification: " + ex.Message);
                            }
                        }

                        if (user != null)
                        {
                            DiscordDmChannel channel = await user.CreateDmChannelAsync();
                            await channel.SendMessageAsync(Language.Current.DiscordNotificationBookDM.ReplaceTokens(book), DiscordBookUserInterface.GenerateBookDetails(book));
                            await Task.Delay(TimeSpan.FromSeconds(1));
                        }
                        else if (lookupFailed)
                        {
                            // Discord could not tell if the user has left, keep the notification for the next check
                            continue;
                        }
                        else
                        {
                            _logger.LogWarning($"Removing book notification for user with ID {userId} as it could not be found in any of the guilds.");
                        }

                        userNotified.Add(userId);
                    }
                    catch (UnauthorizedException ex)
                    {
                        userNotified.Add(userId);
                        _logger.LogWarning($"Removing book notification [{book.Title}] for user [{userId}] as we are missing permissions to do so [Unauthorized].");
                    }
                    catch (System.Exception ex)
                    {
                        _logger.LogError(ex, "An error occurred while sending a private message book notification to a specific user: " + ex.Message);
                    }
                }
            }

            return userNotified;
        }
    }
}
