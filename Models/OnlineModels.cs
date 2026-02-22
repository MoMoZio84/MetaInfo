using System.Collections.Generic;

namespace MediaInfo.Models
{
    public enum OnlineSourceType { TMDb, MusicBrainz, iTunes }

    /// <summary>A single search result from an online database.</summary>
    public class OnlineSearchResult
    {
        public OnlineSourceType Source    { get; set; }
        public string Id                  { get; set; } = string.Empty;
        public string Title               { get; set; } = string.Empty;
        public string Year                { get; set; } = string.Empty;
        public string Overview            { get; set; } = string.Empty;
        public string ThumbnailUrl        { get; set; } = string.Empty;

        // For music
        public string Artist              { get; set; } = string.Empty;
        public string Album               { get; set; } = string.Empty;

        public override string ToString() =>
            string.IsNullOrEmpty(Year) ? Title : $"{Title} ({Year})";
    }

    /// <summary>Full metadata fetched for a chosen result.</summary>
    public class OnlineMetadata
    {
        public string Title               { get; set; } = string.Empty;
        public string OriginalTitle       { get; set; } = string.Empty;
        public string Year                { get; set; } = string.Empty;
        public string Overview            { get; set; } = string.Empty;
        public string Genres              { get; set; } = string.Empty;
        public string Director            { get; set; } = string.Empty;
        public string Cast                { get; set; } = string.Empty;
        public string Artist              { get; set; } = string.Empty;
        public string Album               { get; set; } = string.Empty;
        public string AlbumArtist         { get; set; } = string.Empty;
        public string Composer            { get; set; } = string.Empty;
        public string TrackNumber         { get; set; } = string.Empty;
        public string Copyright           { get; set; } = string.Empty;

        /// <summary>List of poster/cover image URLs to show in the picker.</summary>
        public List<string> ImageUrls     { get; set; } = new();
    }
}
