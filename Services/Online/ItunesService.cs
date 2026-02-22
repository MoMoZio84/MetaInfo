using MediaInfo.Models;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace MediaInfo.Services.Online
{
    public static class ItunesService
    {
        private const string SearchUrl = "https://itunes.apple.com/search";
        private const string LookupUrl = "https://itunes.apple.com/lookup";

        private static readonly HttpClient _http = new()
        {
            DefaultRequestHeaders = { { "User-Agent", "MediaInfo/1.1" } }
        };

        // ── Search ────────────────────────────────────────────────────────────

        public static async Task<List<OnlineSearchResult>> SearchAsync(string query)
        {
            var results = new List<OnlineSearchResult>();
            try
            {
                // Search for songs first (gives track + album + artist + artwork)
                var url  = $"{SearchUrl}?term={Uri.EscapeDataString(query)}&media=music&entity=song&limit=25";
                var json = await _http.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);

                if (!doc.RootElement.TryGetProperty("results", out var items)) return results;

                foreach (var item in items.EnumerateArray())
                {
                    var trackId   = item.TryGetProperty("trackId",       out var tid)  ? tid.GetInt64().ToString()  : "";
                    var trackName = item.TryGetProperty("trackName",      out var tn)   ? tn.GetString()  ?? ""      : "";
                    var artist    = item.TryGetProperty("artistName",     out var an)   ? an.GetString()  ?? ""      : "";
                    var album     = item.TryGetProperty("collectionName", out var cn)   ? cn.GetString()  ?? ""      : "";
                    var thumb     = item.TryGetProperty("artworkUrl100",  out var au)   ? au.GetString()  ?? ""      : "";
                    var year      = "";
                    if (item.TryGetProperty("releaseDate", out var rd) && rd.GetString()?.Length >= 4)
                        year = rd.GetString()![..4];

                    results.Add(new OnlineSearchResult
                    {
                        Source       = OnlineSourceType.iTunes,
                        Id           = trackId,
                        Title        = trackName,
                        Year         = year,
                        Artist       = artist,
                        Album        = album,
                        Overview     = $"{artist} — {album}",
                        ThumbnailUrl = thumb
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"iTunes search error: {ex.Message}");
            }
            return results;
        }

        // ── Full detail ───────────────────────────────────────────────────────

        public static async Task<OnlineMetadata> FetchDetailsAsync(string trackId)
        {
            var meta = new OnlineMetadata();
            try
            {
                var url  = $"{LookupUrl}?id={trackId}&entity=song";
                var json = await _http.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);

                if (!doc.RootElement.TryGetProperty("results", out var results)) return meta;

                foreach (var item in results.EnumerateArray())
                {
                    meta.Title       = item.TryGetProperty("trackName",        out var tn)  ? tn.GetString()  ?? "" : "";
                    meta.Artist      = item.TryGetProperty("artistName",        out var an)  ? an.GetString()  ?? "" : "";
                    meta.Album       = item.TryGetProperty("collectionName",    out var cn)  ? cn.GetString()  ?? "" : "";
                    meta.AlbumArtist = meta.Artist;
                    meta.Genres      = item.TryGetProperty("primaryGenreName",  out var gn)  ? gn.GetString()  ?? "" : "";
                    meta.Copyright   = item.TryGetProperty("collectionCensoredName", out var cc) ? cc.GetString() ?? "" : "";

                    if (item.TryGetProperty("releaseDate", out var rd) && rd.GetString()?.Length >= 4)
                        meta.Year = rd.GetString()![..4];

                    if (item.TryGetProperty("trackNumber", out var trk))
                        meta.TrackNumber = trk.GetInt32().ToString();

                    // Artwork: iTunes gives 100px by default — replace with up to 3000px
                    if (item.TryGetProperty("artworkUrl100", out var art))
                    {
                        var baseUrl = art.GetString() ?? "";
                        if (!string.IsNullOrEmpty(baseUrl))
                        {
                            // Add multiple sizes for the picker
                            meta.ImageUrls.Add(baseUrl.Replace("100x100bb", "3000x3000bb"));
                            meta.ImageUrls.Add(baseUrl.Replace("100x100bb", "1000x1000bb"));
                            meta.ImageUrls.Add(baseUrl.Replace("100x100bb", "600x600bb"));
                            meta.ImageUrls.Add(baseUrl.Replace("100x100bb", "300x300bb"));
                        }
                    }

                    break; // first result is the track
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"iTunes detail error: {ex.Message}");
            }
            return meta;
        }

        public static async Task<byte[]?> DownloadImageAsync(string url)
        {
            try { return await _http.GetByteArrayAsync(url); }
            catch { return null; }
        }
    }
}
