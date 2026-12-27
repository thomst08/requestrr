using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Requestrr.WebApi.RequestrrBot.Notifications;
using Requestrr.WebApi.RequestrrBot.Notifications.TvShows;

namespace Requestrr.WebApi.RequestrrBot
{
    public static class NotificationsFile
    {
        private static object _lock = new object();

        public const string _notificationFile = "notifications.json";
        public static string FilePath { get => Path.Combine(SettingsFile.SettingsFolder, _notificationFile); }


        public static dynamic _cachedNotifications = null;

        private static bool _hasChanged = false;

        private static PosixSignalRegistration[] _closeSignals;

        static NotificationsFile()
        {
            SaveOnClose();

            Task.Run(async () =>
            {
                while (true)
                {
                    Save();
                    await Task.Delay(TimeSpan.FromMinutes(1));
                }
            });
        }

        /// <summary>
        /// Writes the cached notifications to the file if they have changed
        /// </summary>
        private static void Save()
        {
            try
            {
                lock (_lock)
                {
                    if (_hasChanged)
                    {
                        File.WriteAllText(FilePath, JsonConvert.SerializeObject(_cachedNotifications));
                        _hasChanged = false;
                    }
                }
            }
            catch
            {
                // Ignore
            }
        }

        /// <summary>
        /// Saves changes that are still waiting to be written when the program is closed or crashes
        /// </summary>
        private static void SaveOnClose()
        {
            AppDomain.CurrentDomain.ProcessExit += (sender, args) => Save();
            AppDomain.CurrentDomain.UnhandledException += (sender, args) => Save();

            //Closing the terminal does not raise ProcessExit, and a slow shutdown can be killed (docker stop) before it is raised
            _closeSignals = new[] { PosixSignal.SIGHUP, PosixSignal.SIGTERM, PosixSignal.SIGINT, PosixSignal.SIGQUIT }
                .Select(x => PosixSignalRegistration.Create(x, context => Save()))
                .ToArray();
        }

        public static dynamic Read()
        {
            dynamic notifications = null;

            lock (_lock)
            {
                if (_cachedNotifications == null)
                {
                    _cachedNotifications = JObject.Parse(File.ReadAllText(FilePath));
                }

                notifications = _cachedNotifications;
            }

            return notifications;
        }

        public static void ClearAllTvShowNotifications()
        {
            lock (_lock)
            {
                _cachedNotifications.TvShows = JToken.FromObject(Array.Empty<int>());
                _hasChanged = true;
            }
        }

        public static void ClearAllMovieNotifications()
        {
            lock (_lock)
            {
                _cachedNotifications.Movies = JToken.FromObject(Array.Empty<int>());
                _hasChanged = true;
            }
        }


        /// <summary>
        /// Handles clearing all music notifications
        /// </summary>
        public static void ClearAllMusicNotifications()
        {
            lock (_lock)
            {
                _cachedNotifications.Music = JToken.FromObject(Array.Empty<int>());
                _hasChanged = true;
            }
        }


        public static void WriteMovies(Dictionary<string, int[]> moviesNotifications)
        {
            lock (_lock)
            {
                _cachedNotifications.Movies = JToken.FromObject(moviesNotifications.Select(x => new
                {
                    UserId = x.Key,
                    MovieIds = x.Value
                }).ToArray());

                _hasChanged = true;
            }
        }

        public static void WriteTvShows(Dictionary<string, TvShowNotification[]> tvShowsNotifications)
        {
            lock (_lock)
            {
                _cachedNotifications.TvShows = JToken.FromObject(tvShowsNotifications.Select(x => new
                {
                    UserId = x.Key,
                    Notifications = x.Value.Select(n =>
                        new
                        {
                            TvShowId = n.TvShowId,
                            SeasonNumber = n.SeasonNumber,
                            IsPermanent = n is FutureSeasonsNotification ? 1 : 0
                        }
                    ).ToArray()
                }).ToArray());
                _hasChanged = true;
            }
        }


        /// <summary>
        /// Reads what is remembered about the titles of a media type, files from older versions do not have any
        /// </summary>
        public static TrackedTitle[] ReadTrackedTitles(string mediaType)
        {
            var notifications = (JObject)Read();

            lock (_lock)
            {
                return notifications["TrackedTitles"]?[mediaType]?.ToObject<TrackedTitle[]>() ?? Array.Empty<TrackedTitle>();
            }
        }

        public static void WriteTrackedTitles(string mediaType, TrackedTitle[] trackedTitles)
        {
            var notifications = (JObject)Read();

            lock (_lock)
            {
                notifications["TrackedTitles"] ??= new JObject();
                notifications["TrackedTitles"][mediaType] = JToken.FromObject(trackedTitles);
                _hasChanged = true;
            }
        }


        public static void WriteMusicArtist(Dictionary<string, string[]> musicNotifications)
        {
            lock (_lock)
            {
                _cachedNotifications.Music = JToken.FromObject(musicNotifications.Select(x => new
                {
                    UserId = x.Key,
                    MusicArtistId = x.Value
                }).ToArray());

                _hasChanged = true;
            }
        }

        public static void ClearAllBookNotifications()
        {
            lock (_lock)
            {
                _cachedNotifications.Books = JToken.FromObject(Array.Empty<int>());
                _hasChanged = true;
            }
        }

        public static void WriteBooks(Dictionary<string, int[]> booksNotifications)
        {
            lock (_lock)
            {
                _cachedNotifications.Books = JToken.FromObject(booksNotifications.Select(x => new
                {
                    UserId = x.Key,
                    BookIds = x.Value
                }).ToArray());

                _hasChanged = true;
            }
        }
    }
}