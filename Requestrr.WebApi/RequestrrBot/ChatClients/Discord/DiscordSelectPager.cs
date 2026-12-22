using System;
using System.Collections.Generic;
using System.Linq;
using DSharpPlus.Entities;
using Requestrr.WebApi.RequestrrBot.Locale;

namespace Requestrr.WebApi.RequestrrBot.ChatClients.Discord
{
    /// <summary>
    /// Splits a list of select options into pages that fit Discord's 25 option limit.
    /// Page links are added as options in the menu itself, as a message can only hold 5 rows of components.
    /// </summary>
    public static class DiscordSelectPager
    {
        public const int MaxOptions = 25;
        public const string PageValuePrefix = "P";

        /// <summary>
        /// Builds the options for one page.
        /// </summary>
        /// <param name="pinnedOptions">Options shown at the top of the first page only (eg. "All seasons")</param>
        /// <param name="options">Options to page through, in display order</param>
        /// <param name="page">Zero based page number, clamped to the pages that exist</param>
        /// <param name="pageValue">Builds the option value for a link to the given page</param>
        public static List<DiscordSelectComponentOption> GetPage(
            IReadOnlyList<DiscordSelectComponentOption> pinnedOptions,
            IReadOnlyList<DiscordSelectComponentOption> options,
            int page,
            Func<int, string> pageValue)
        {
            var pageStarts = GetPageStarts(pinnedOptions.Count, options.Count);
            page = Math.Clamp(page, 0, pageStarts.Count - 1);

            var start = pageStarts[page];
            var end = page + 1 < pageStarts.Count ? pageStarts[page + 1] : options.Count;
            var result = new List<DiscordSelectComponentOption>();

            //Custom language files made before these keys existed fall back to an arrow
            if (page == 0)
                result.AddRange(pinnedOptions);
            else
                result.Add(new DiscordSelectComponentOption(Language.Current.DiscordSelectPreviousPage ?? "◀", pageValue(page - 1)));

            result.AddRange(options.Skip(start).Take(end - start));

            if (page + 1 < pageStarts.Count)
                result.Add(new DiscordSelectComponentOption(Language.Current.DiscordSelectNextPage ?? "▶", pageValue(page + 1)));

            return result;
        }

        /// <summary>
        /// Returns the zero based page that holds the option at the given index of the paged options.
        /// </summary>
        public static int GetPageOfIndex(int pinnedCount, int optionCount, int index)
        {
            if (index < 0)
                return 0;

            var pageStarts = GetPageStarts(pinnedCount, optionCount);
            return pageStarts.FindLastIndex(x => x <= index);
        }

        /// <summary>
        /// Returns the page number from a page link value, or null if the value is not a page link.
        /// </summary>
        public static int? ParsePageValue(string value)
        {
            if (value != null && value.StartsWith(PageValuePrefix) && int.TryParse(value.Substring(PageValuePrefix.Length), out var page))
                return page;

            return null;
        }

        /// <summary>
        /// Index of the first paged option on each page.
        /// Page 1 holds the pinned options, middle pages hold a previous and next link, the last page only a previous link.
        /// </summary>
        private static List<int> GetPageStarts(int pinnedCount, int optionCount)
        {
            var starts = new List<int> { 0 };

            if (pinnedCount + optionCount <= MaxOptions)
                return starts;

            var index = MaxOptions - pinnedCount - 1;
            while (index < optionCount)
            {
                starts.Add(index);
                var remaining = optionCount - index;
                index += remaining <= MaxOptions - 1 ? remaining : MaxOptions - 2;
            }

            return starts;
        }
    }
}
