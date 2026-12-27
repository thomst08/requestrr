using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Net.WebSocket;
using DSharpPlus.SlashCommands;
using DSharpPlus.SlashCommands.EventArgs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Requestrr.WebApi.Extensions;
using Requestrr.WebApi.RequestrrBot.Books;
using Requestrr.WebApi.RequestrrBot.ChatClients.Discord;
using Requestrr.WebApi.RequestrrBot.DownloadClients;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Lidarr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Ombi;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Overseerr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Radarr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Readarr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Sonarr;
using Requestrr.WebApi.RequestrrBot.Extensions;
using Requestrr.WebApi.RequestrrBot.Locale;
using Requestrr.WebApi.RequestrrBot.Logging;
using Requestrr.WebApi.RequestrrBot.Movies;
using Requestrr.WebApi.RequestrrBot.Music;
using Requestrr.WebApi.RequestrrBot.Notifications;
using Requestrr.WebApi.RequestrrBot.Notifications.Books;
using Requestrr.WebApi.RequestrrBot.Notifications.Movies;
using Requestrr.WebApi.RequestrrBot.Notifications.Music;
using Requestrr.WebApi.RequestrrBot.Notifications.TvShows;
using Requestrr.WebApi.RequestrrBot.TvShows;
using Requestrr.WebApi.RequestrrBot.Approvals;

namespace Requestrr.WebApi.RequestrrBot
{
    public class ChatBot
    {
        private DiscordClient _client;
        private MovieNotificationEngine _movieNotificationEngine;
        private TvShowNotificationEngine _tvShowNotificationEngine;
        private MusicNotificationEngine _musicNotificationEngine;
        private BookNotificationEngine _bookNotificationEngine;
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<ChatBot> _logger;
        private readonly DiscordSettingsProvider _discordSettingsProvider;
        private readonly IRequestLogger _requestLogger;
        private readonly ConcurrentBag<Func<Task>> _refreshQueue = new ConcurrentBag<Func<Task>>();
        private DiscordSettings _currentSettings = new DiscordSettings();
        private MovieWorkflowFactory _movieWorkflowFactory;
        private TvShowWorkflowFactory _tvShowWorkflowFactory;
        private MusicWorkflowFactory _musicWorkflowFactory;
        private BookWorkflowFactory _bookWorkflowFactory;
        private MovieNotificationsRepository _movieNotificationRepository = new MovieNotificationsRepository();
        private TvShowNotificationsRepository _tvShowNotificationRepository = new TvShowNotificationsRepository();
        private MusicNotificationsRepository _musicNotificationRepository = new MusicNotificationsRepository();
        private BookNotificationsRepository _bookNotificationRepository = new BookNotificationsRepository();
        private RequestApprovalRepository _requestApprovalRepository = new RequestApprovalRepository();
        private OverseerrClient _overseerrClient;
        private OmbiClient _ombiDownloadClient;
        private RadarrClient _radarrDownloadClient;
        private SonarrClient _sonarrDownloadClient;
        private LidarrClient _lidarrDownloadClient;
        private ReadarrClient _readarrDownloadClient;
        private SlashCommandsExtension _slashCommands = null;
        private KeyValuePair<ulong?, Type>[] _pendingSlashCommands = null;
        private DateTime? _slashCommandsRetryAt = null;
        private int _slashCommandsRetryCount = 0;
        private const int SlashCommandsMinRetryMinutes = 5;
        private const int SlashCommandsMaxRetryMinutes = 60;
        private HashSet<ulong> _currentGuilds = new HashSet<ulong>();
        private Language _previousLanguage = Language.Current;
        private int _waitTimeout = 0;
        private static readonly Regex OverseerrRequestIdRegex = new Regex($"{Regex.Escape(DiscordConstants.OverseerrRequestIdMarker)}\\s*(\\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private readonly SemaphoreSlim _overseerrSyncGate = new SemaphoreSlim(1, 1);
        private static readonly TimeSpan OverseerrApprovalSyncInterval = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan ApprovalRecordRetention = TimeSpan.FromDays(7);
        private DateTime _lastOverseerrApprovalSyncAt = DateTime.UtcNow;
        private const string DefaultApprovalEmojiApprove = "✅";
        private const string DefaultApprovalEmojiDeny = "❌";
        private DateTime? _socketClosedAt = null;
        private bool _isReconnecting = false;
        private DateTime? _heartbeatSentAt = null;
        private const int UnrecoverableHeartbeatInterval = 4;
        private const int UnrecoverableDisconnectTimeoutMinutes = 10;
        private const int DisallowedIntentsCloseCode = 4014;

        public ChatBot(IServiceProvider serviceProvider, ILogger<ChatBot> logger, DiscordSettingsProvider discordSettingsProvider, IRequestLogger requestLogger)
        {
            _logger = logger;
            _serviceProvider = serviceProvider;
            _discordSettingsProvider = discordSettingsProvider;
            _requestLogger = requestLogger;
            _overseerrClient = new OverseerrClient(serviceProvider.Get<IHttpClientFactory>(), serviceProvider.Get<ILogger<OverseerrClient>>(), serviceProvider.Get<OverseerrSettingsProvider>());
            _ombiDownloadClient = new OmbiClient(serviceProvider.Get<IHttpClientFactory>(), serviceProvider.Get<ILogger<OmbiClient>>(), serviceProvider.Get<OmbiSettingsProvider>());
            _radarrDownloadClient = new RadarrClient(serviceProvider.Get<IHttpClientFactory>(), serviceProvider.Get<ILogger<RadarrClient>>(), serviceProvider.Get<RadarrSettingsProvider>());
            _sonarrDownloadClient = new SonarrClient(serviceProvider.Get<IHttpClientFactory>(), serviceProvider.Get<ILogger<SonarrClient>>(), serviceProvider.Get<SonarrSettingsProvider>());
            _lidarrDownloadClient = new LidarrClient(serviceProvider.Get<IHttpClientFactory>(), serviceProvider.Get<ILogger<LidarrClient>>(), serviceProvider.Get<LidarrSettingsProvider>());
            _readarrDownloadClient = new ReadarrClient(serviceProvider.Get<IHttpClientFactory>(), serviceProvider.Get<ILogger<ReadarrClient>>(), serviceProvider.Get<ReadarrSettingsProvider>());
            _movieWorkflowFactory = new MovieWorkflowFactory(_discordSettingsProvider, _movieNotificationRepository, _requestApprovalRepository, _overseerrClient, _ombiDownloadClient, _radarrDownloadClient, _requestLogger);
            _tvShowWorkflowFactory = new TvShowWorkflowFactory(serviceProvider.Get<TvShowsSettingsProvider>(), _discordSettingsProvider, _tvShowNotificationRepository, _requestApprovalRepository, _overseerrClient, _ombiDownloadClient, _sonarrDownloadClient, _requestLogger);
            _musicWorkflowFactory = new MusicWorkflowFactory(_discordSettingsProvider, _musicNotificationRepository, _lidarrDownloadClient, _requestLogger);
            _bookWorkflowFactory = new BookWorkflowFactory(_discordSettingsProvider, _bookNotificationRepository, _readarrDownloadClient, _requestLogger);
        }

        public async void Start()
        {
            DiagnosticListener.AllListeners.Subscribe(new DiscordReplyTimingLogger(_logger));

            _ = Task.Run(async () =>
            {
                while (true)
                {
                    if (_waitTimeout > 0)
                        _waitTimeout--;
                    try
                    {
                        bool guildsChanged = false;
                        var newSettings = _discordSettingsProvider.Provide();

                        try
                        {
                            HashSet<ulong> guilds = new HashSet<ulong>(_client?.Guilds.Keys.ToArray() ?? Array.Empty<ulong>());
                            guildsChanged = !(new HashSet<ulong>(guilds).SetEquals(_currentGuilds)) && _client != null;

                            if (guildsChanged)
                            {
                                _currentGuilds.Clear();
                                _currentGuilds.UnionWith(guilds);
                            }
                        }
                        catch (System.Exception)
                        {
                            guildsChanged = false;
                        }


                        if (!_currentSettings.Equals(newSettings) || Language.Current != _previousLanguage || guildsChanged || (_client == null && _waitTimeout <= 0 && !string.IsNullOrWhiteSpace(newSettings.BotToken)))
                        {
                            var previousSettings = _currentSettings;
                            _logger.LogWarning("Bot configuration changed: restarting bot");
                            _currentSettings = newSettings;
                            _previousLanguage = Language.Current;
                            await RestartBot(previousSettings, newSettings, _currentGuilds);
                            _logger.LogWarning("Bot has been restarted.");

                            SlashCommandBuilder.CleanUp();

                            //Delay till next restart
                            if (_waitTimeout <= 0)
                                _waitTimeout = 5;
                        }
                        else if (_client != null && _slashCommandsRetryAt <= DateTime.UtcNow)
                        {
                            await RegisterSlashCommandsAsync(_currentSettings);
                            SlashCommandBuilder.CleanUp();
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error while restarting the bot: " + ex.Message);
                    }

                    await CheckConnectionAsync();

                    if (_client != null && DateTime.UtcNow - _lastOverseerrApprovalSyncAt >= OverseerrApprovalSyncInterval)
                    {
                        _lastOverseerrApprovalSyncAt = DateTime.UtcNow;
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await SyncPendingOverseerrApprovalsAsync();
                            }
                            catch (Exception ex)
                            {
                                _logger.LogWarning(ex, "Error while running the periodic Overseerr approval sync.");
                            }
                        });
                    }

                    await Task.Delay(5000);
                }
            });
        }

        /// <summary>
        /// Gets the bot back online when DSharpPlus does not manage to reconnect by itself
        /// </summary>
        private async Task CheckConnectionAsync()
        {
            if (_client == null)
                return;

            try
            {
                if (!_socketClosedAt.HasValue)
                {
                    if ((DateTime.UtcNow - _heartbeatSentAt.Value).TotalMinutes >= UnrecoverableHeartbeatInterval)
                    {
                        _logger.LogError("Discord bot heartbeat has been stopped. Reconnecting!");
                        AbortConnection();
                    }
                }
                else if ((DateTime.UtcNow - _socketClosedAt.Value).TotalMinutes >= UnrecoverableDisconnectTimeoutMinutes)
                {
                    if (_isReconnecting)
                    {
                        // Only has an effect if an attempt is stuck, otherwise DSharpPlus keeps trying
                        _logger.LogError("Discord bot is still disconnected, trying to reconnect.");
                        AbortConnection();
                        _socketClosedAt = DateTime.UtcNow;
                    }
                    else
                    {
                        _logger.LogError($"Discord bot has been disconnected for over {UnrecoverableDisconnectTimeoutMinutes} minutes without reconnecting. Creating a new connection.");
                        await DisposeClient();
                        _client = null;
                        _slashCommands = null;
                    }
                }
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while checking the connection to Discord: " + ex.Message);
            }
        }

        private void AbortConnection()
        {
            _heartbeatSentAt = DateTime.UtcNow;

            if (!_client.AbortConnection())
            {
                _logger.LogError("Could not reset the connection to Discord. Exiting process to allow container restart.");
                Environment.Exit(1);
            }
        }

        private async Task DisposeClient()
        {
            if (_client != null)
            {
                await _client.DisconnectAsync();
                _client.Ready -= Connected;
                _client.ComponentInteractionCreated -= DiscordComponentInteractionCreatedHandler;
                _client.ModalSubmitted -= DiscordModalSubmittedHandler;
                _client.MessageReactionAdded -= DiscordMessageReactionAddedHandler;
                _client.SocketOpened -= OnSocketOpen;
                _client.SocketClosed -= OnSocketClosed;
                _client.Heartbeated -= Heartbeat;
                _client.Dispose();
            }

            if (_slashCommands != null)
            {
                _slashCommands.SlashCommandErrored -= SlashCommandErrorHandler;
                _slashCommands.Dispose();
            }
        }

        private async Task RestartBot(DiscordSettings previousSettings, DiscordSettings newSettings, HashSet<ulong> currentGuilds)
        {
            if (!string.IsNullOrEmpty(newSettings.BotToken))
            {
                if (!string.Equals(previousSettings.BotToken, newSettings.BotToken, StringComparison.OrdinalIgnoreCase) || _client == null || _slashCommands == null)
                {
                    await DisposeClient();
                    _slashCommandsRetryAt = null;

                    var config = new DiscordConfiguration()
                    {
                        Token = newSettings.BotToken,
                        TokenType = TokenType.Bot,
                        AutoReconnect = true,
                        MinimumLogLevel = LogLevel.Warning,
                        Intents = DiscordIntents.All,
                        ReconnectIndefinitely = true,
                        // Full compression hides the messages from OnSocketMessage
                        GatewayCompressionLevel = GatewayCompressionLevel.Payload,
                        WebSocketClientFactory = proxy =>
                        {
                            var socketClient = WebSocketClient.CreateNew(proxy);
                            socketClient.MessageReceived += OnSocketMessage;
                            return socketClient;
                        }
                    };

                    _client = new DiscordClient(config);

                    _slashCommands = _client.UseSlashCommands(new SlashCommandsConfiguration
                    {
                        Services = new ServiceCollection()
                            .AddSingleton<DiscordClient>(_client)
                            .AddSingleton<ILogger>(_logger)
                            .AddSingleton<DiscordSettingsProvider>(_discordSettingsProvider)
                            .AddSingleton<MovieWorkflowFactory>(_movieWorkflowFactory)
                            .AddSingleton<TvShowWorkflowFactory>(_tvShowWorkflowFactory)
                            .AddSingleton<MusicWorkflowFactory>(_musicWorkflowFactory)
                            .AddSingleton<BookWorkflowFactory>(_bookWorkflowFactory)
                            .BuildServiceProvider()
                    });

                    _slashCommands.SlashCommandErrored += SlashCommandErrorHandler;

                    _client.Ready += Connected;
                    _client.ComponentInteractionCreated += DiscordComponentInteractionCreatedHandler;
                    _client.ModalSubmitted += DiscordModalSubmittedHandler;
                    _client.MessageReactionAdded += DiscordMessageReactionAddedHandler;
                    _client.SocketOpened += OnSocketOpen;
                    _client.SocketClosed += OnSocketClosed;
                    _client.Heartbeated += Heartbeat;

                    _currentGuilds = new HashSet<ulong>();

                    try
                    {
                        _heartbeatSentAt = DateTime.UtcNow;
                        _socketClosedAt = null;
                        await _client.ConnectAsync();
                        
                        // Set the Discord client for request logging
                        if (_requestLogger is RequestLogger logger)
                        {
                            logger.SetDiscordClient(_client);
                        }
                    }
                    catch (Exception ex) when (ex.InnerException is DSharpPlus.Exceptions.UnauthorizedException)
                    {
                        _logger.LogError("Discord token is incorrect, please check your token settings.");
                        _client = null;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError($"Error connecting to Discord, error: {ex.Message}");
                        _client = null;
                    }
                }

                if (_client != null)
                {
                    if (_client.Guilds.Any())
                    {
                        await ApplyBotConfigurationAsync(newSettings);

                        _pendingSlashCommands = null;
                        _slashCommandsRetryCount = 0;
                        await RegisterSlashCommandsAsync(newSettings);
                    }
                }
                else
                {
                    _logger.LogWarning("No Bot Token for Discord has been configured.");
                }
            }
        }

        /// <summary>
        /// Registers the slash commands that are still pending, or builds and registers all of them if there are none.
        /// Anything that fails is tried again later, without reconnecting as Discord limits the number of logins per day.
        /// </summary>
        private async Task RegisterSlashCommandsAsync(DiscordSettings settings)
        {
            _slashCommandsRetryAt = null;

            try
            {
                var registrar = new SlashCommandRegistrar(_slashCommands, _logger);

                if (_pendingSlashCommands == null)
                {
                    // Build first, so the current commands keep working if this fails
                    var targets = GetSlashCommandTargets(settings);
                    await registrar.ClearAsync();
                    _pendingSlashCommands = targets;
                }

                _pendingSlashCommands = await registrar.RegisterAsync(_pendingSlashCommands);

                if (!_pendingSlashCommands.Any())
                {
                    if (_slashCommandsRetryCount > 0)
                        _logger.LogWarning("All slash commands are registered now.");

                    return;
                }
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while setting up the slash commands: " + ex.Message);
            }

            var retryMinutes = Math.Min(SlashCommandsMinRetryMinutes * Math.Pow(2, _slashCommandsRetryCount), SlashCommandsMaxRetryMinutes);
            _slashCommandsRetryCount++;
            _slashCommandsRetryAt = DateTime.UtcNow.AddMinutes(retryMinutes);
            _logger.LogWarning($"Trying to register the slash commands again in {retryMinutes} minutes.");
        }

        /// <summary>
        /// Commands are either global or for each server, the other one is emptied so no command is shown twice
        /// </summary>
        private KeyValuePair<ulong?, Type>[] GetSlashCommandTargets(DiscordSettings settings)
        {
            var slashCommandType = SlashCommandBuilder.Build(_logger, settings, _serviceProvider.Get<RadarrSettingsProvider>(), _serviceProvider.Get<SonarrSettingsProvider>(), _serviceProvider.Get<OverseerrSettingsProvider>(), _serviceProvider.Get<OmbiSettingsProvider>(), _serviceProvider.Get<LidarrSettingsProvider>(), _serviceProvider.Get<ReadarrSettingsProvider>());
            var globalType = settings.EnableRequestsThroughDirectMessages ? slashCommandType : typeof(EmptySlashCommands);
            var guildType = settings.EnableRequestsThroughDirectMessages ? typeof(EmptySlashCommands) : slashCommandType;

            return new[] { new KeyValuePair<ulong?, Type>(null, globalType) }
                .Concat(_client.Guilds.Keys.Select(x => new KeyValuePair<ulong?, Type>(x, guildType)))
                .ToArray();
        }

        private Task OnSocketMessage(IWebSocketClient socketClient, SocketMessageEventArgs args)
        {
            if (args is SocketTextMessageEventArgs message)
                _client.FixEmptyHeartbeatRequest(message);

            return Task.CompletedTask;
        }

        private Task Heartbeat(DiscordClient client, HeartbeatEventArgs args)
        {
            _heartbeatSentAt = DateTime.UtcNow;
            return Task.CompletedTask;
        }

        private Task OnSocketOpen(DiscordClient client, SocketEventArgs args)
        {
            _heartbeatSentAt = DateTime.UtcNow;
            _socketClosedAt = null;
            _logger.LogDebug($"Discord socket reconnected ({DateTime.Now})");
            return Task.CompletedTask;
        }

        private Task OnSocketClosed(DiscordClient client, SocketCloseEventArgs args)
        {
            // DSharpPlus does not reconnect after the other codes, for example when the token or intents are refused
            _isReconnecting = args.CloseCode < 4001 || args.CloseCode >= 5000;
            _socketClosedAt = DateTime.UtcNow;
            _logger.LogDebug($"Discord socket closed (code: {args.CloseCode}): {args.CloseMessage}");

            if (args.CloseCode == DisallowedIntentsCloseCode)
                _logger.LogError("Discord refused the bot because its intents are not turned on. Open your application in the Discord Developer Portal, go to \"Bot\" and turn on the Presence, Server Members and Message Content intents, then restart Requestrr.");
            else if (!_isReconnecting)
                _logger.LogError($"Discord refused the bot (code: {args.CloseCode}): {args.CloseMessage}");

            return Task.CompletedTask;
        }

        private async Task Connected(DiscordClient client, ReadyEventArgs args)
        {
            _socketClosedAt = null;
            await ApplyBotConfigurationAsync(_currentSettings);
        }

        private async Task ApplyBotConfigurationAsync(DiscordSettings discordSettings)
        {
            try
            {
                await _client.UpdateStatusAsync(new DiscordActivity(discordSettings.StatusMessage, ActivityType.Playing));
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error update the bot's status: " + ex.Message);
            }

            try
            {
                if (_movieNotificationEngine != null)
                {
                    await _movieNotificationEngine.StopAsync();
                }

                if (_currentSettings.MovieDownloadClient != DownloadClient.Disabled && _currentSettings.NotificationMode != NotificationMode.Disabled)
                {
                    _movieNotificationEngine = _movieWorkflowFactory.CreateMovieNotificationEngine(_client, _logger);
                }

                _movieNotificationEngine?.Start();
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while starting movie notification engine: " + ex.Message);
            }

            try
            {
                if (_tvShowNotificationEngine != null)
                {
                    await _tvShowNotificationEngine.StopAsync();
                }

                if (_currentSettings.TvShowDownloadClient != DownloadClient.Disabled && _currentSettings.NotificationMode != NotificationMode.Disabled)
                {
                    _tvShowNotificationEngine = _tvShowWorkflowFactory.CreateTvShowNotificationEngine(_client, _logger);
                }

                _tvShowNotificationEngine?.Start();
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while starting tv show notification engine: " + ex.Message);
            }


            try
            {
                if (_musicNotificationEngine != null)
                {
                    await _musicNotificationEngine.StopAsync();
                }

                if (_currentSettings.MusicDownloadClient != DownloadClient.Disabled && _currentSettings.NotificationMode != NotificationMode.Disabled)
                {
                    _musicNotificationEngine = _musicWorkflowFactory.CreateMusicNotificationEngine(_client, _logger);
                }

                _musicNotificationEngine?.Start();
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while starting music notification engine: " + ex.Message);
            }

            try
            {
                if (_bookNotificationEngine != null)
                {
                    await _bookNotificationEngine.StopAsync();
                }

                if (_currentSettings.BookDownloadClient != DownloadClient.Disabled && _currentSettings.NotificationMode != NotificationMode.Disabled)
                {
                    _bookNotificationEngine = _bookWorkflowFactory.CreateBookNotificationEngine(_client, _logger);
                }

                _bookNotificationEngine?.Start();
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while starting book notification engine: " + ex.Message);
            }

            try
            {
                await SyncPendingOverseerrApprovalsAsync();
                ScheduleOverseerrApprovalSyncRetries();
            }
            catch (System.Exception ex)
            {
                _logger.LogWarning(ex, "Error while syncing Overseerr approval messages.");
            }
        }


        /// <summary>
        /// Handles any Modal inputs form the user
        /// </summary>
        /// <param name="client"></param>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task DiscordModalSubmittedHandler(DiscordClient client, ModalSubmitEventArgs e)
        {
            try
            {
                if (e.Values.FirstOrDefault().Key.ToLower().StartsWith("mir"))
                {
                    await HandleMovieIssueModalAsync(e);
                }
                else if (e.Values.FirstOrDefault().Key.ToLower().StartsWith("tir"))
                {
                    await HandleTvShowIssueModalAsync(e);
                }
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while handling interaction: " + ex.Message);
                await e.Interaction.EditOriginalResponseAsync(new DiscordWebhookBuilder().WithContent(Language.Current.Error));
            }
        }



        private async Task DiscordComponentInteractionCreatedHandler(DiscordClient client, ComponentInteractionCreateEventArgs e)
        {
            try
            {
                if (!e.Id.ToLower().Contains("modal"))
                    await e.Interaction.CreateResponseAsync(InteractionResponseType.UpdateMessage);

                var authorId = ulong.Parse(e.Id.Split("/").Skip(1).First());

                if (e.User.Id == authorId)
                {
                    if (e.Id.ToLower().StartsWith("mr"))
                    {
                        await HandleMovieRequestAsync(e);
                    }
                    else if (e.Id.ToLower().StartsWith("mir"))
                    {
                        await HandleMovieIssueAsync(e);
                    }
                    else if (e.Id.ToLower().StartsWith("mnr"))
                    {
                        var userId = e.Id.Split("/").Skip(1).First();
                        var theMovieDbId = int.Parse(e.Id.Split("/").Last());
                        
                        var movie = await CreateMovieNotificationWorkflow(e)
                            .AddNotificationAsync(userId, theMovieDbId);
                        
                        // Log the notification subscription
                        if (movie != null)
                        {
                            await _requestLogger.LogMovieNotificationAsync(e.User.Id.ToString(), e.User.Username, movie.Title, theMovieDbId);
                        }
                    }
                    else if (e.Id.ToLower().StartsWith("tr") || e.Id.ToLower().StartsWith("ts"))
                    {
                        await HandleTvRequestAsync(e);
                    }
                    else if (e.Id.ToLower().StartsWith("tir"))
                    {
                        await HandleTvIssueRequestAsync(e);
                    }
                    else if (e.Id.ToLower().StartsWith("tnr"))
                    {
                        var splitValues = e.Id.Split("/").Skip(1).ToArray();
                        var userId = splitValues[0];
                        var tvDbId = int.Parse(splitValues[1]);
                        var seasonType = splitValues[2];
                        var seasonNumber = splitValues[3];

                        var tvShow = await CreateTvShowNotificationWorkflow(e)
                            .AddNotificationAsync(userId, tvDbId, seasonType, int.Parse(seasonNumber));
                        
                        // Log the notification subscription
                        if (tvShow != null)
                        {
                            await _requestLogger.LogTvShowNotificationAsync(e.User.Id.ToString(), e.User.Username, tvShow.Title, tvDbId, $"{seasonType} Season {seasonNumber}");
                        }
                    }
                    else if (e.Id.ToLower().StartsWith("mur"))
                    {
                        await HandleMusicRequestAsync(e);
                    }
                    else if (e.Id.ToLower().StartsWith("munr"))
                    {
                        var userId = e.Id.Split("/").Skip(1).First();
                        var artistId = e.Id.Split("/").Last();
                        
                        var musicArtist = await CreateMusicNotificationWorkflow(e)
                            .AddNotificationArtistAsync(userId, artistId);
                        
                        // Log the notification subscription
                        if (musicArtist != null)
                        {
                            await _requestLogger.LogMusicNotificationAsync(e.User.Id.ToString(), e.User.Username, musicArtist.ArtistName, artistId);
                        }
                    }
                    else if (e.Id.ToLower().StartsWith("br"))
                    {
                        await HandleBookRequestAsync(e);
                    }
                    else if (e.Id.ToLower().StartsWith("bnr"))
                    {
                        var userId = e.Id.Split("/").Skip(1).First();
                        var bookId = e.Id.Split("/").Last();

                        var book = await CreateBookNotificationWorkflow(e)
                            .AddNotificationAsync(userId, bookId);

                        // Log the notification subscription
                        if (book != null)
                        {
                            await _requestLogger.LogBookNotificationAsync(e.User.Id.ToString(), e.User.Username, book.Title, book.ForeignBookId);
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while handling interaction: " + ex.Message);
                await e.Interaction.EditOriginalResponseAsync(new DiscordWebhookBuilder().WithContent(Language.Current.Error));
            }
        }

        private async Task DiscordMessageReactionAddedHandler(DiscordClient client, MessageReactionAddEventArgs e)
        {
            try
            {
                if (e.User == null || e.User.IsBot || _currentSettings == null)
                {
                    return;
                }

                if (!_currentSettings.RequestApprovalEnabled || _currentSettings.RequestApprovalAdminRoleIds == null || !_currentSettings.RequestApprovalAdminRoleIds.Any())
                {
                    return;
                }

                var isAdmin = await IsApprovalAdminAsync(e.Guild ?? e.Channel?.Guild, e.User.Id);

                if (!isAdmin)
                {
                    return;
                }

                var message = e.Message;
                if (message == null && e.Channel != null)
                {
                    try
                    {
                        var messageIdProperty = e.GetType().GetProperty("MessageId");
                        if (messageIdProperty != null)
                        {
                            var messageIdValue = messageIdProperty.GetValue(e);
                            if (messageIdValue is ulong messageId)
                            {
                                message = await e.Channel.GetMessageAsync(messageId);
                            }
                        }
                    }
                    catch
                    {
                        return;
                    }
                }
                else if (message != null && message.Author == null && e.Channel != null)
                {
                    try
                    {
                        message = await e.Channel.GetMessageAsync(message.Id);
                    }
                    catch
                    {
                        return;
                    }
                }
                if (message == null || message.Author == null || client.CurrentUser == null || message.Author.Id != client.CurrentUser.Id)
                {
                    return;
                }

                if (!TryGetOverseerrRequestId(message, out var requestId))
                {
                    return;
                }

                var emojiName = e.Emoji?.Name ?? string.Empty;
                if (IsApproveEmoji(emojiName))
                {
                    await HandleOverseerrRequestDecisionAsync(message, requestId, true, e.User);
                }
                else if (IsDenyEmoji(emojiName))
                {
                    await HandleOverseerrRequestDecisionAsync(message, requestId, false, e.User);
                }
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while handling reaction: " + ex.Message);
            }
        }

        private async Task HandleOverseerrRequestDecisionAsync(DiscordMessage message, int requestId, bool approved, DiscordUser admin)
        {
            try
            {
                var existingRequest = await TryGetOverseerrRequestAsync(requestId);
                if (existingRequest != null && existingRequest.Status != OverseerrClient.MediaRequestStatus.PENDING)
                {
                    await UpdateMessagesFromExistingStatusAsync(message, requestId, existingRequest);
                    return;
                }

                if (approved)
                {
                    await _overseerrClient.ApproveRequestAsync(requestId);
                }
                else
                {
                    await _overseerrClient.DeclineRequestAsync(requestId);
                }

                var approvalRecord = _requestApprovalRepository.GetSnapshot(requestId);
                await HandleApprovalDecisionAsync(requestId, approved, $"via Discord ({admin.Username})", approvalRecord, existingRequest);

                if (approvalRecord != null && approvalRecord.Messages.Any())
                {
                    await UpdateApprovalMessagesAsync(approvalRecord, approved);
                }
                else
                {
                    await UpdateApprovalMessageAsync(message, approved, IsAdminChannel(message.ChannelId));
                }
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, $"Error while updating Overseerr request {requestId}: " + ex.Message);
            }
        }

        /// <summary>
        /// Shows the decision on all messages of a request, messages that failed because of a Discord error are kept for the next approval sync
        /// </summary>
        private async Task UpdateApprovalMessagesAsync(RequestApprovalRecord record, bool approved)
        {
            var failedMessages = new List<RequestApprovalMessageReference>();

            foreach (var messageRef in record.Messages)
            {
                if (!await TryUpdateApprovalMessageAsync(record, messageRef, approved))
                {
                    failedMessages.Add(messageRef);
                }
            }

            if (failedMessages.Any())
            {
                _requestApprovalRepository.KeepMessages(record.RequestId, approved, failedMessages);
            }
            else
            {
                _requestApprovalRepository.Remove(record.RequestId);
            }
        }

        /// <returns>Returns false if it should be tried again later</returns>
        private async Task<bool> TryUpdateApprovalMessageAsync(RequestApprovalRecord record, RequestApprovalMessageReference messageRef, bool approved)
        {
            try
            {
                var channel = await _client.GetChannelAsync(messageRef.ChannelId);
                if (channel == null)
                {
                    return await TryUpdateRequesterDmAsync(record, messageRef, approved);
                }

                DiscordMessage message = null;
                try
                {
                    message = await channel.GetMessageAsync(messageRef.MessageId);
                }
                catch (NullReferenceException)
                {
                    return await TryUpdateRequesterDmAsync(record, messageRef, approved);
                }
                if (message == null)
                {
                    return await TryUpdateRequesterDmAsync(record, messageRef, approved);
                }

                await UpdateApprovalMessageAsync(message, approved, messageRef.IsAdmin, record.RequesterUsername);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"Error while updating approval message {messageRef.MessageId}.");
                return IsPermanentDiscordError(ex);
            }
        }

        /// <summary>
        /// Checks if Discord refused the request, for example because the message was deleted or permissions are missing, so trying again will not help
        /// </summary>
        private static bool IsPermanentDiscordError(Exception ex)
        {
            return ex is DSharpPlus.Exceptions.NotFoundException
                || ex is DSharpPlus.Exceptions.UnauthorizedException
                || ex is DSharpPlus.Exceptions.BadRequestException;
        }

        /// <returns>Returns false if it should be tried again later</returns>
        private async Task<bool> TryUpdateRequesterDmAsync(RequestApprovalRecord record, RequestApprovalMessageReference messageRef, bool approved)
        {
            if (messageRef == null || !messageRef.IsDirectMessage)
            {
                return true;
            }

            if (record == null || record.RequesterUserId == 0)
            {
                return true;
            }

            try
            {
                DiscordMember member = null;
                // The guilds are empty until the bot has connected
                var lookupFailed = !_client.Guilds.Any();
                foreach (var guild in _client.Guilds.Values)
                {
                    try
                    {
                        member = await guild.GetMemberAsync(record.RequesterUserId);
                        break;
                    }
                    catch (DSharpPlus.Exceptions.NotFoundException)
                    {
                        // Ignore and keep searching other guilds
                    }
                    catch (Exception ex)
                    {
                        lookupFailed = true;
                        _logger.LogWarning(ex, $"Error while looking up user {record.RequesterUserId} for approval message {messageRef.MessageId}.");
                    }
                }

                if (member == null)
                {
                    return !lookupFailed;
                }

                var dm = await member.CreateDmChannelAsync();

                DiscordMessage message = null;
                try
                {
                    message = await dm.GetMessageAsync(messageRef.MessageId);
                }
                catch (DSharpPlus.Exceptions.NotFoundException)
                {
                    var statusMessage = approved ? Language.Current.DiscordCommandRequestApproved : Language.Current.DiscordCommandRequestDenied;
                    await dm.SendMessageAsync(statusMessage);
                    return true;
                }

                if (message == null)
                {
                    return true;
                }

                await UpdateApprovalMessageAsync(message, approved, messageRef.IsAdmin, record.RequesterUsername);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"Error while updating DM approval message {messageRef.MessageId}.");
                return IsPermanentDiscordError(ex);
            }
        }

        private async Task UpdateApprovalMessageAsync(DiscordMessage message, bool approved, bool isAdminMessage, string requesterUsername = "")
        {
            if (isAdminMessage && _currentSettings?.RequestApprovalDeleteAdminMessages == true)
            {
                try
                {
                    await message.DeleteAsync();
                    return;
                }
                catch (Exception ex)
                {
                    // Fall back to updating the message so the decision is still shown
                    _logger.LogWarning(ex, $"Could not delete admin approval message {message.Id}, updating it instead.");
                }
            }

            var statusMessage = approved ? Language.Current.DiscordCommandRequestApproved : Language.Current.DiscordCommandRequestDenied;
            var content = isAdminMessage
                ? Language.Current.DiscordCommandRequestAdminSummary
                    .ReplaceTokens(LanguageTokens.AuthorUsername, requesterUsername ?? string.Empty)
                    .ReplaceTokens(LanguageTokens.RequestStatus, statusMessage)
                : statusMessage;

            var builder = new DiscordMessageBuilder().WithContent(content);
            foreach (var embed in message.Embeds)
            {
                builder.AddEmbed(embed);
            }

            await message.ModifyAsync(builder);
            await message.DeleteAllReactionsAsync();
        }

        private bool IsAdminChannel(ulong channelId)
        {
            if (_currentSettings?.RequestApprovalAdminChannelIds == null || !_currentSettings.RequestApprovalAdminChannelIds.Any())
            {
                return false;
            }

            foreach (var adminChannelId in _currentSettings.RequestApprovalAdminChannelIds)
            {
                if (ulong.TryParse(adminChannelId, out var parsedChannelId) && parsedChannelId == channelId)
                {
                    return true;
                }
            }

            return false;
        }

        private async Task SyncPendingOverseerrApprovalsAsync()
        {
            if (!_currentSettings.RequestApprovalEnabled)
            {
                // No syncing while approvals are off, old records are only kept for a while in case it is turned back on
                _requestApprovalRepository.RemoveOlderThan(ApprovalRecordRetention);
                return;
            }

            if (_currentSettings.MovieDownloadClient != DownloadClient.Overseerr && _currentSettings.TvShowDownloadClient != DownloadClient.Overseerr)
            {
                return;
            }

            if (!await _overseerrSyncGate.WaitAsync(0))
            {
                return;
            }

            List<RequestApprovalRecord> records;
            try
            {
                records = _requestApprovalRepository.GetAllSnapshots();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error while loading approval records.");
                _overseerrSyncGate.Release();
                return;
            }

            if (records == null || records.Count == 0)
            {
                _overseerrSyncGate.Release();
                return;
            }

            foreach (var record in records)
            {
                try
                {
                    if (record.DecidedAt.HasValue)
                    {
                        if (DateTime.UtcNow - record.DecidedAt.Value > ApprovalRecordRetention)
                        {
                            _requestApprovalRepository.Remove(record.RequestId);
                        }
                        else
                        {
                            await UpdateApprovalMessagesAsync(record, record.Approved);
                        }

                        continue;
                    }

                    var request = await _overseerrClient.TryGetRequestAsync(record.RequestId);
                    if (request == null)
                    {
                        continue;
                    }

                    if (request.Status == OverseerrClient.MediaRequestStatus.PENDING)
                    {
                        var (pendingDecision, decidedBy) = await TryGetPendingDecisionFromMessagesAsync(record);
                        if (pendingDecision.HasValue)
                        {
                            if (pendingDecision.Value)
                            {
                                await _overseerrClient.ApproveRequestAsync(record.RequestId);
                            }
                            else
                            {
                                await _overseerrClient.DeclineRequestAsync(record.RequestId);
                            }

                            await HandleApprovalDecisionAsync(record.RequestId, pendingDecision.Value, $"via Discord ({decidedBy})", record, request);
                            await UpdateApprovalMessagesAsync(record, pendingDecision.Value);
                        }

                        continue;
                    }

                    var approved = request.WasApproved;
                    await HandleApprovalDecisionAsync(record.RequestId, approved, GetSeerrDecidedBy(request), record, request);
                    if (record.Messages != null && record.Messages.Any())
                    {
                        await UpdateApprovalMessagesAsync(record, approved);
                    }
                    else
                    {
                        _requestApprovalRepository.Remove(record.RequestId);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, $"Error while syncing Overseerr request {record.RequestId}.");
                }
            }

            _overseerrSyncGate.Release();
        }

        private async Task<(bool? Approved, string DecidedBy)> TryGetPendingDecisionFromMessagesAsync(RequestApprovalRecord record)
        {
            if (record?.Messages == null || !record.Messages.Any())
            {
                return (null, null);
            }

            foreach (var messageRef in record.Messages.OrderByDescending(x => x.IsAdmin))
            {
                try
                {
                    var channel = await _client.GetChannelAsync(messageRef.ChannelId);
                    if (channel == null)
                    {
                        continue;
                    }

                    var message = await channel.GetMessageAsync(messageRef.MessageId);
                    if (message == null)
                    {
                        continue;
                    }

                    // The bot reacts with both emojis itself, so only reactions from approval admins count
                    var approvers = await GetAdminReactionUsernamesAsync(message, channel.Guild, IsApproveEmoji);
                    var deniers = await GetAdminReactionUsernamesAsync(message, channel.Guild, IsDenyEmoji);

                    if (approvers.Any() && deniers.Any())
                    {
                        return (null, null);
                    }

                    if (approvers.Any())
                    {
                        return (true, string.Join(", ", approvers));
                    }

                    if (deniers.Any())
                    {
                        return (false, string.Join(", ", deniers));
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, $"Error while checking reactions for approval message {messageRef.MessageId}.");
                }
            }

            return (null, null);
        }

        private async Task<List<string>> GetAdminReactionUsernamesAsync(DiscordMessage message, DiscordGuild guild, Func<string, bool> isEmoji)
        {
            var usernames = new List<string>();
            var reaction = message.Reactions?.FirstOrDefault(x => isEmoji(x.Emoji?.Name ?? string.Empty));
            if (reaction == null || guild == null)
            {
                return usernames;
            }

            var users = await message.GetReactionsAsync(reaction.Emoji, 100);
            foreach (var user in users)
            {
                if (!user.IsBot && await IsApprovalAdminAsync(guild, user.Id))
                {
                    usernames.Add(user.Username);
                }
            }

            return usernames;
        }

        private async Task<bool> IsApprovalAdminAsync(DiscordGuild guild, ulong userId)
        {
            if (guild == null || _currentSettings?.RequestApprovalAdminRoleIds == null || !_currentSettings.RequestApprovalAdminRoleIds.Any())
            {
                return false;
            }

            try
            {
                var member = await guild.GetMemberAsync(userId);
                return member?.Roles != null && member.Roles.Any(x => _currentSettings.RequestApprovalAdminRoleIds.Contains(x.Id.ToString()));
            }
            catch
            {
                return false;
            }
        }

        private async Task HandleApprovalDecisionAsync(int requestId, bool approved, string decidedBy, RequestApprovalRecord record, OverseerrClient.JSONRequest request)
        {
            // Already handled, only some messages are still waiting to be updated
            if (record?.DecidedAt != null)
            {
                return;
            }

            await LogApprovalDecisionAsync(requestId, approved, decidedBy, record, request);

            if (!approved)
            {
                await RemoveDeclinedNotificationsAsync(requestId, record, request);
            }
        }

        /// <summary>
        /// Requesters are added to the notifications while their request is pending, so they are removed again when it is declined
        /// </summary>
        private async Task RemoveDeclinedNotificationsAsync(int requestId, RequestApprovalRecord record, OverseerrClient.JSONRequest request)
        {
            try
            {
                request ??= await TryGetOverseerrRequestAsync(requestId);

                if (record == null || record.RequesterUserId == 0 || request?.Media?.TmdbId == null)
                {
                    return;
                }

                var userId = record.RequesterUserId.ToString();
                var tmdbId = request.Media.TmdbId.Value;

                // Other download clients can save notifications under a different type of ID
                if (request.Type == "tv" && _currentSettings.TvShowDownloadClient == DownloadClient.Overseerr)
                {
                    foreach (var season in request.Seasons ?? new List<OverseerrClient.JSONTvSeason>())
                    {
                        _tvShowNotificationRepository.RemoveSeasonNotification(new SeasonNotification(userId, tmdbId, season.SeasonNumber));
                    }
                }
                else if (request.Type != "tv" && _currentSettings.MovieDownloadClient == DownloadClient.Overseerr)
                {
                    _movieNotificationRepository.RemoveNotification(userId, tmdbId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"Error while removing the notifications for declined Overseerr request {requestId}.");
            }
        }

        private async Task LogApprovalDecisionAsync(int requestId, bool approved, string decidedBy, RequestApprovalRecord record, OverseerrClient.JSONRequest request)
        {
            try
            {
                var decision = $"{(approved ? "Approved" : "Declined")} {decidedBy}";
                var requesterUserId = record != null && record.RequesterUserId != 0 ? record.RequesterUserId.ToString() : string.Empty;
                await _requestLogger.LogApprovalDecisionAsync(requestId, approved, decision, request?.Type != "tv", requesterUserId, record?.RequesterUsername ?? string.Empty);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"Error while logging the decision for Overseerr request {requestId}.");
            }
        }

        private static string GetSeerrDecidedBy(OverseerrClient.JSONRequest request)
        {
            var name = request?.ModifiedBy?.DisplayName;
            return string.IsNullOrWhiteSpace(name) ? "in Seerr" : $"in Seerr ({name})";
        }

        private void ScheduleOverseerrApprovalSyncRetries()
        {
            _ = Task.Run(async () =>
            {
                var delays = new[]
                {
                    TimeSpan.FromSeconds(30),
                    TimeSpan.FromMinutes(2),
                    TimeSpan.FromMinutes(5)
                };

                foreach (var delay in delays)
                {
                    await Task.Delay(delay);
                    try
                    {
                        await SyncPendingOverseerrApprovalsAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error while retrying Overseerr approval sync.");
                    }
                }
            });
        }

        private async Task<OverseerrClient.JSONRequest> TryGetOverseerrRequestAsync(int requestId)
        {
            try
            {
                return await _overseerrClient.TryGetRequestAsync(requestId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"Error while checking Overseerr request {requestId} status.");
                return null;
            }
        }

        private async Task UpdateMessagesFromExistingStatusAsync(DiscordMessage message, int requestId, OverseerrClient.JSONRequest request)
        {
            var approved = request.WasApproved;
            var approvalRecord = _requestApprovalRepository.GetSnapshot(requestId);
            await HandleApprovalDecisionAsync(requestId, approved, GetSeerrDecidedBy(request), approvalRecord, request);
            if (approvalRecord != null && approvalRecord.Messages.Any())
            {
                await UpdateApprovalMessagesAsync(approvalRecord, approved);
            }
            else
            {
                await UpdateApprovalMessageAsync(message, approved, IsAdminChannel(message.ChannelId));
            }
        }

        private static bool TryGetOverseerrRequestId(DiscordMessage message, out int requestId)
        {
            requestId = 0;
            var content = message.Content ?? string.Empty;
            var footerText = message.Embeds.FirstOrDefault()?.Footer?.Text ?? string.Empty;
            var match = OverseerrRequestIdRegex.Match(content);
            if (!match.Success)
            {
                match = OverseerrRequestIdRegex.Match(footerText);
            }
            return match.Success && int.TryParse(match.Groups[1].Value, out requestId);
        }

        private bool IsApproveEmoji(string emojiName)
        {
            return string.Equals(emojiName, GetApprovalEmojiApprove(), StringComparison.Ordinal);
        }

        private bool IsDenyEmoji(string emojiName)
        {
            return string.Equals(emojiName, GetApprovalEmojiDeny(), StringComparison.Ordinal);
        }

        private string GetApprovalEmojiApprove()
        {
            if (!string.IsNullOrWhiteSpace(_currentSettings?.RequestApprovalEmojiApprove))
            {
                return _currentSettings.RequestApprovalEmojiApprove.Trim();
            }

            return DefaultApprovalEmojiApprove;
        }

        private string GetApprovalEmojiDeny()
        {
            if (!string.IsNullOrWhiteSpace(_currentSettings?.RequestApprovalEmojiDeny))
            {
                return _currentSettings.RequestApprovalEmojiDeny.Trim();
            }

            return DefaultApprovalEmojiDeny;
        }

        private async Task SlashCommandErrorHandler(SlashCommandsExtension extension, SlashCommandErrorEventArgs args)
        {
            try
            {
                if (args.Exception is SlashExecutionChecksFailedException slex)
                {
                    foreach (var check in slex.FailedChecks)
                        if (check is RequireChannelsAttribute requireChannelAttribute)
                            await args.Context.CreateResponseAsync(InteractionResponseType.ChannelMessageWithSource, new DiscordInteractionResponseBuilder().AsEphemeral(true).WithContent(Language.Current.DiscordCommandNotAvailableInChannel));
                        else if (check is RequireRolesAttribute requireRoleAttribute)
                            await args.Context.CreateResponseAsync(InteractionResponseType.ChannelMessageWithSource, new DiscordInteractionResponseBuilder().AsEphemeral(true).WithContent(Language.Current.DiscordCommandMissingRoles));
                        else
                            await args.Context.CreateResponseAsync(InteractionResponseType.ChannelMessageWithSource, new DiscordInteractionResponseBuilder().AsEphemeral(true).WithContent(Language.Current.DiscordCommandUnknownPrecondition));
                }
                else
                {
                    _logger.LogError(args.Exception, $"Error while running slash command \"{args.Context.QualifiedName}\": " + args.Exception.Message);
                    await args.Context.CreateResponseAsync(InteractionResponseType.ChannelMessageWithSource, new DiscordInteractionResponseBuilder().AsEphemeral(true).WithContent(Language.Current.Error));
                }
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while handling interaction error: " + ex.Message);
            }
        }

        private async Task HandleMovieRequestAsync(ComponentInteractionCreateEventArgs e)
        {
            if (e.Id.ToLower().StartsWith("mrs"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    await CreateMovieRequestWorkFlow(e, int.Parse(e.Values.Single().Split("/").First()))
                        .HandleMovieSelectionAsync(int.Parse(e.Values.Single().Split("/").Last()));
                }
            }
            else if (e.Id.ToLower().StartsWith("mrc"))
            {
                var categoryId = int.Parse(e.Id.Split("/").Skip(2).First());

                await CreateMovieRequestWorkFlow(e, categoryId)
                    .RequestMovieAsync(int.Parse(e.Id.Split("/").Last()));
            }
        }


        /// <summary>
        /// Handles the request back to the user for an issue
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task HandleMovieIssueAsync(ComponentInteractionCreateEventArgs e)
        {
            if (e.Id.ToLower().StartsWith("mirs"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    string[] values = e.Values.Single().Split("/");
                    string category = values[0];
                    string movie = values[1];
                    string issue = values.Length >= 3 ? values[2] : string.Empty;

                    await CreateMovieIssueWorkFlow(e, int.Parse(category))
                        .HandleIssueMovieSelectionAsync(int.Parse(movie), issue);
                }
            }
            else if (e.Id.ToLower().StartsWith("mirb"))
            {
                //Pull out the details form the message link
                string[] values = e.Id.Split("/");
                string category = values[2];
                string movie = values[3];
                string issue = values[4];

                await CreateMovieIssueWorkFlow(e, int.Parse(category))
                    .HandleIssueMovieSendModalAsync(int.Parse(movie), issue);
            }
        }


        /// <summary>
        /// Handle the modal input form the user connected to issues
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task HandleMovieIssueModalAsync(ModalSubmitEventArgs e)
        {
            KeyValuePair<string, string> firstTextbox = e.Values.FirstOrDefault();

            if (firstTextbox.Key.ToLower().StartsWith("mirc"))
            {
                string[] values = firstTextbox.Key.Split("/");
                string category = values[2];

                await CreateMovieIssueWorkFlow(e, int.Parse(category))
                    .SubmitIssueMovieModalReadAsync(firstTextbox);
            }
        }


        private async Task HandleTvRequestAsync(ComponentInteractionCreateEventArgs e)
        {
            if (e.Id.ToLower().StartsWith("trs"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    await CreateTvShowRequestWorkFlow(e, int.Parse(e.Values.Single().Split("/").First()))
                        .HandleTvShowSelectionAsync(int.Parse(e.Values.Single().Split("/").Last()));
                }
            }
            else if (e.Id.ToLower().StartsWith("tss"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    var splitValues = e.Values.Single().Split("/");
                    var categoryId = int.Parse(splitValues[0]);
                    var tvDbId = int.Parse(splitValues[1]);
                    var page = DiscordSelectPager.ParsePageValue(splitValues[2]);

                    if (page != null)
                    {
                        await CreateTvShowRequestWorkFlow(e, categoryId)
                            .HandleSeasonPageAsync(tvDbId, page.Value);
                    }
                    else
                    {
                        await CreateTvShowRequestWorkFlow(e, categoryId)
                            .HandleSeasonSelectionAsync(tvDbId, int.Parse(splitValues[2]));
                    }
                }
            }
            else if (e.Id.ToLower().StartsWith("trc"))
            {
                var splitValues = e.Id.Split("/").Skip(2).ToArray();
                var categoryId = int.Parse(splitValues[0]);
                var tvDbId = int.Parse(splitValues[1]);
                var seasonNumber = int.Parse(splitValues[2]);

                await CreateTvShowRequestWorkFlow(e, categoryId)
                    .RequestSeasonSelectionAsync(tvDbId, seasonNumber);
            }
        }


        /// <summary>
        /// Handles issue responces
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task HandleTvIssueRequestAsync(ComponentInteractionCreateEventArgs e)
        {
            if (e.Id.ToLower().StartsWith("tirss"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    var values = e.Id.Split("/");
                    var category = values[2];
                    var tvShow = values[3];
                    var issue = values.Length > 4 ? values[4] : string.Empty;
                    var episodeNumber = values.Length > 5 ? int.Parse(values[5]) : -1;
                    var seasonPage = DiscordSelectPager.ParsePageValue(e.Values.Single());

                    //A page link keeps the season already selected, which is stored at the end of the id
                    var seasonNumber = seasonPage != null
                        ? (values.Length > 6 ? int.Parse(values[6]) : 0)
                        : int.Parse(e.Values.Single());

                    if (issue == "0")
                    {
                        issue = string.Empty;
                    }

                    if (seasonNumber == 0)
                    {
                        episodeNumber = -1;
                    }

                    await CreateTvShowIssueWorkFlow(e, int.Parse(category))
                        .HandleIssueTvSelectionAsync(int.Parse(tvShow), issue, seasonNumber, episodeNumber, seasonPage);
                }
            }
            else if (e.Id.ToLower().StartsWith("tirse"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    var values = e.Id.Split("/");
                    var category = values[2];
                    var tvShow = values[3];
                    var issue = values.Length > 4 ? values[4] : string.Empty;
                    var seasonNumber = values.Length > 5 ? int.Parse(values[5]) : 0;
                    var episodePage = DiscordSelectPager.ParsePageValue(e.Values.Single());

                    //A page link keeps the episode already selected, which is stored at the end of the id
                    var episodeNumber = episodePage != null
                        ? (values.Length > 6 ? int.Parse(values[6]) : -1)
                        : int.Parse(e.Values.Single());

                    if (issue == "0")
                    {
                        issue = string.Empty;
                    }

                    if (seasonNumber == 0)
                    {
                        episodeNumber = -1;
                    }

                    await CreateTvShowIssueWorkFlow(e, int.Parse(category))
                        .HandleIssueTvSelectionAsync(int.Parse(tvShow), issue, seasonNumber, episodeNumber, null, episodePage);
                }
            }
            else if (e.Id.ToLower().StartsWith("tirs"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    var selectedValue = e.Values.Single();

                    if (selectedValue.Contains("/"))
                    {
                        string[] values = selectedValue.Split("/");
                        string category = values[0];
                        string tvShow = values[1];
                        string issue = values.Length >= 3 ? values[2] : string.Empty;

                        await CreateTvShowIssueWorkFlow(e, int.Parse(category)).HandleIssueTvSelectionAsync(int.Parse(tvShow), issue);
                    }
                    else
                    {
                        var values = e.Id.Split("/");
                        var category = values[2];
                        var tvShow = values[3];
                        var seasonNumber = values.Length > 4 ? int.Parse(values[4]) : 0;
                        var episodeNumber = values.Length > 5 ? int.Parse(values[5]) : -1;

                        if (seasonNumber == 0)
                        {
                            episodeNumber = -1;
                        }

                        await CreateTvShowIssueWorkFlow(e, int.Parse(category))
                            .HandleIssueTvSelectionAsync(int.Parse(tvShow), selectedValue, seasonNumber, episodeNumber);
                    }
                }
            }
            else if (e.Id.ToLower().StartsWith("tirb"))
            {
                //Pull out the details form the message link
                string[] values = e.Id.Split("/");
                string category = values[2];
                string tvShow = values[3];
                string issue = values[4];
                int seasonNumber = values.Length > 5 ? int.Parse(values[5]) : -1;
                int episodeNumber = values.Length > 6 ? int.Parse(values[6]) : -1;

                await CreateTvShowIssueWorkFlow(e, int.Parse(category))
                    .HandleIssueTvShowSendModalAsync(int.Parse(tvShow), issue, seasonNumber, episodeNumber);
            }
        }


        /// <summary>
        /// Handle the modal input form the user connected to issues
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task HandleTvShowIssueModalAsync(ModalSubmitEventArgs e)
        {
            KeyValuePair<string, string> firstTextbox = e.Values.FirstOrDefault();

            if (firstTextbox.Key.ToLower().StartsWith("tirc"))
            {
                string[] values = firstTextbox.Key.Split("/");
                string category = values[2];

                await CreateTvShowIssueWorkFlow(e, int.Parse(category))
                    .SubmitIssueTvShowModalReadAsync(firstTextbox);
            }
        }



        /// <summary>
        /// Handles requests for music artist coming in
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task HandleMusicRequestAsync(ComponentInteractionCreateEventArgs e)
        {
            if (e.Id.ToLower().StartsWith("mursa"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    await CreateMusicRequestWorkFlow(e, int.Parse(e.Values.Single().Split("/").First()))
                        .HandleMusicArtistSelectionAsync(e.Values.Single().Split("/").Last());
                }
            }
            else if (e.Id.ToLower().StartsWith("murca"))
            {
                var categoryId = int.Parse(e.Id.Split("/").Skip(2).First());

                await CreateMusicRequestWorkFlow(e, categoryId)
                    .RequestMusicArtistAsync(e.Id.Split("/").Last());
            }
        }

        private async Task HandleBookRequestAsync(ComponentInteractionCreateEventArgs e)
        {
            if (e.Id.ToLower().StartsWith("brs"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    await CreateBookRequestWorkFlow(e, int.Parse(e.Values.Single().Split("/").First()))
                        .HandleBookSelectionAsync(e.Values.Single().Split("/").Last());
                }
            }
            else if (e.Id.ToLower().StartsWith("brc"))
            {
                var categoryId = int.Parse(e.Id.Split("/").Skip(2).First());

                await CreateBookRequestWorkFlow(e, categoryId)
                    .RequestBookAsync(e.Id.Split("/").Last());
            }
        }



        /// <summary>
        /// Returns Music Requesting workflow
        /// </summary>
        /// <param name="e"></param>
        /// <param name="categoryId"></param>
        /// <returns></returns>
        private MusicRequestingWorkflow CreateMusicRequestWorkFlow(ComponentInteractionCreateEventArgs e, int categoryId)
        {
            return _musicWorkflowFactory.CreateRequestingWorkflow(e.Interaction, categoryId);
        }

        private BookRequestingWorkflow CreateBookRequestWorkFlow(ComponentInteractionCreateEventArgs e, int categoryId)
        {
            return _bookWorkflowFactory.CreateRequestingWorkflow(e.Interaction, categoryId);
        }



        private MovieRequestingWorkflow CreateMovieRequestWorkFlow(ComponentInteractionCreateEventArgs e, int categoryId)
        {
            return _movieWorkflowFactory
                .CreateRequestingWorkflow(e.Interaction, categoryId);
        }


        /// <summary>
        /// Used to connect the movie issue workflow
        /// </summary>
        /// <param name="e"></param>
        /// <param name="categoryId"></param>
        /// <returns></returns>
        private MovieIssueWorkflow CreateMovieIssueWorkFlow(ComponentInteractionCreateEventArgs e, int categoryId)
        {
            return _movieWorkflowFactory
                .CreateIssueWorkflow(e.Interaction, categoryId);
        }


        private MovieIssueWorkflow CreateMovieIssueWorkFlow(ModalSubmitEventArgs e, int categoryId)
        {
            return _movieWorkflowFactory
                .CreateIssueWorkflow(e.Interaction, categoryId);
        }


        private IMovieNotificationWorkflow CreateMovieNotificationWorkflow(ComponentInteractionCreateEventArgs e)
        {
            return _movieWorkflowFactory
                .CreateNotificationWorkflow(e.Interaction);
        }

        private TvShowRequestingWorkflow CreateTvShowRequestWorkFlow(ComponentInteractionCreateEventArgs e, int categoryId)
        {
            return _tvShowWorkflowFactory
                .CreateRequestingWorkflow(e.Interaction, categoryId);
        }


        private IMusicNotificationWorkflow CreateMusicNotificationWorkflow(ComponentInteractionCreateEventArgs e)
        {
            return _musicWorkflowFactory
                .CreateNotificationWorkflow(e.Interaction);
        }


        private IBookNotificationWorkflow CreateBookNotificationWorkflow(ComponentInteractionCreateEventArgs e)
        {
            return _bookWorkflowFactory
                .CreateNotificationWorkflow(e.Interaction);
        }


        /// <summary>
        /// Returns a Workflow for creating issues
        /// </summary>
        /// <param name="e"></param>
        /// <param name="categoryId"></param>
        /// <returns></returns>
        private TvShowIssueWorkflow CreateTvShowIssueWorkFlow(ComponentInteractionCreateEventArgs e, int categoryId)
        {
            return _tvShowWorkflowFactory
                .CreateIssueWorkflow(e.Interaction, categoryId);
        }

        private TvShowIssueWorkflow CreateTvShowIssueWorkFlow(ModalSubmitEventArgs e, int categoryId)
        {
            return _tvShowWorkflowFactory
                .CreateIssueWorkflow(e.Interaction, categoryId);
        }


        private ITvShowNotificationWorkflow CreateTvShowNotificationWorkflow(ComponentInteractionCreateEventArgs e)
        {
            return _tvShowWorkflowFactory
                .CreateNotificationWorkflow(e.Interaction);
        }
    }
}
