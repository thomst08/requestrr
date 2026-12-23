using Microsoft.Extensions.Logging;

namespace Requestrr.WebApi.RequestrrBot.DownloadClients
{
    public static class CategoryLoggerExtensions
    {
        /// <summary>
        /// Logs a clear error when a category was saved without a profile or root folder, as the download client will reject the request
        /// </summary>
        public static void LogIfCategoryIncomplete(this ILogger logger, string clientName, string categoryName, int profileId, string rootFolder)
        {
            if (profileId < 0 || string.IsNullOrWhiteSpace(rootFolder))
            {
                logger.LogError($"The {clientName} category \"{categoryName}\" has no profile or root folder set (profile id: {profileId}, root folder: \"{rootFolder}\"). Open the {clientName} settings, select both for this category and save.");
            }
        }
    }
}
