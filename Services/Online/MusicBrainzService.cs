using MediaInfo.Models;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace MediaInfo.Services.Online
{
    public static class MusicBrainzService
    {
        private const string MbBase  = "https://musicbrainz.org/ws/2";
        private const string CaaBase = "https://coverartarchive.org/release";

        private static readonly HttpClient _http = new()
        {
            DefaultRequestHeaders =
            {
                { "User-Agent", "MediaInfo/1.1 (https://github.com/user/mediainfo)" }
            }
        };

        // ── Search ────────────────────────────────────────────────────────────

        public static async Task<List<OnlineSearchResult>> SearchAsync(string query)
        {
            var results = new List<OnlineSearchResult>();
            try
            {
                var url  = $"{MbBase}/release/?query={Uri.EscapeDataString(query)}&fmt=json&limit=20";
                var json = await _http.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);

                if (!doc.RootElement.TryGetProperty("releases", out var releases)) return results;

                foreach (var rel in releases.EnumerateArray())
                {
                    var id    = rel.TryGetProperty("id",    out var rid)  ? rid.GetString()  ?? "" : "";
                    var title = rel.TryGetProperty("title", out var rtit) ? rtit.GetString() ?? "" : "";

                    var year = "";
                    if (rel.TryGetProperty("date", out var dt) && dt.GetString()?.Length >= 4)
                        year = dt.GetString()![..4];

                    var artist = "";
                    if (rel.TryGetProperty("artist-credit", out var ac))
                        foreach (var a in ac.EnumerateArray())
                            if (a.TryGetProperty("artist", out var aa) && aa.TryGetProperty("name", out var an))
                            { artist = an.GetString() ?? ""; break; }

                    results.Add(new OnlineSearchResult
                    {
                        Source = OnlineSourceType.MusicBrainz,
                        Id     = id,
                        Title  = title,
                        Year   = year,
                        Artist = artist,
                        Album  = title,
                        Overview = artist
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"MusicBrainz search error: {ex.Message}");
            }
            return results;
        }

        // ── Full detail + cover images ────────────────────────────────────────

        public static async Task<OnlineMetadata> FetchDetailsAsync(string releaseId)
        {
            var meta = new OnlineMetadata();
            try
            {
                var url  = $"{MbBase}/release/{releaseId}?inc=artists+recordings+release-groups+labels&fmt=json";
                var json = await _http.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                meta.Title = root.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";

                if (root.TryGetProperty("date", out var dt) && dt.GetString()?.Length >= 4)
                    meta.Year = dt.GetString()![..4];

                // Artist
                if (root.TryGetProperty("artist-credit", out var ac))
                    foreach (var a in ac.EnumerateArray())
                        if (a.TryGetProperty("artist", out var aa) && aa.TryGetProperty("name", out var an))
                        { meta.Artist = an.GetString() ?? ""; meta.AlbumArtist = meta.Artist; break; }

                meta.Album = meta.Title;

                // Label / copyright
                if (root.TryGetProperty("label-info", out var li))
                    foreach (var l in li.EnumerateArray())
                    {
                        if (l.TryGetProperty("label", out var lb) && lb.TryGetProperty("name", out var ln))
                        { meta.Copyright = $"℗ {meta.Year} {ln.GetString()}"; break; }
                    }

                // Track number from recording count
                if (root.TryGetProperty("media", out var media))
                {
                    int trackCount = 0;
                    foreach (var m in media.EnumerateArray())
                        if (m.TryGetProperty("track-count", out var tc))
                            trackCount += tc.GetInt32();
                    if (trackCount > 0) meta.TrackNumber = trackCount.ToString();
                }

                // Cover art
                await FetchCoversAsync(releaseId, meta);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"MusicBrainz detail error: {ex.Message}");
            }
            return meta;
        }

        private static async Task FetchCoversAsync(string releaseId, OnlineMetadata meta)
        {
            try
            {
                var url  = $"{CaaBase}/{releaseId}";
                var json = await _http.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);

                if (!doc.RootElement.TryGetProperty("images", out var images)) return;

                foreach (var img in images.EnumerateArray())
                {
                    // Prefer "large" thumbnail, fall back to "small", then direct image
                    string? imgUrl = null;
                    if (img.TryGetProperty("thumbnails", out var thumbs))
                    {
                        if (thumbs.TryGetProperty("large", out var lg) && lg.ValueKind != JsonValueKind.Null)
                            imgUrl = lg.GetString();
                        else if (thumbs.TryGetProperty("small", out var sm) && sm.ValueKind != JsonValueKind.Null)
                            imgUrl = sm.GetString();
                    }
                    if (imgUrl == null && img.TryGetProperty("image", out var direct))
                        imgUrl = direct.GetString();

                    if (!string.IsNullOrEmpty(imgUrl) && !meta.ImageUrls.Contains(imgUrl))
                    {
                        meta.ImageUrls.Add(imgUrl);
                        if (meta.ImageUrls.Count >= 20) break;
                    }
                }
            }
            catch
            {
                // No cover art available for this release - that's fine
            }
        }

        public static async Task<byte[]?> DownloadImageAsync(string url)
        {
            try { return await _http.GetByteArrayAsync(url); }
            catch { return null; }
        }
    }
}
