namespace Requestrr.WebApi.RequestrrBot.Books
{
    public class Book
    {
        public string Title { get; set; }
        public string Author { get; set; }
        public string DownloadClientId { get; set; }
        public string ForeignBookId { get; set; } // Goodreads work id, the same in every Readarr
        public string ForeignEditionId { get; set; }
        public string PosterPath { get; set; }
        public string Overview { get; set; }
        public string ReleaseDate { get; set; }
        public bool Available { get; set; }
        public bool Requested { get; set; }

        /// <summary>
        /// Prefix of the <see cref="SelectionId"/> of a book that is not yet in the Readarr library
        /// </summary>
        public const string EditionPrefix = "f-";

        /// <summary>
        /// Identifies the book in Discord components: the Readarr id for library books, otherwise the prefixed edition id.
        /// Returns null when the book has neither.
        /// </summary>
        public string SelectionId
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(DownloadClientId))
                    return DownloadClientId;

                return string.IsNullOrWhiteSpace(ForeignEditionId) ? null : EditionPrefix + ForeignEditionId;
            }
        }
    }
}
