using MediaInfo.Models;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace MediaInfo.Services.Online
{
    public static class TmdbService
    {
        private const string BaseUrl    = "https://api.themoviedb.org/3";
        private const string ImageBase  = "https://image.tmdb.org/t/p";
        private static readonly HttpClient _http = new();

        public static bool HasApiKey => !string.IsNullOrWhiteSpace(SettingsService.Current.TmdbApiKey);

        // ── Search ────────────────────────────────────────────────────────────

        public static async Task<List<OnlineSearchResult>> SearchAsync(string query)
        {
            var key     = SettingsService.Current.TmdbApiKey;
            var lang    = SettingsService.Current.Language;
            var url     = $"{BaseUrl}/search/movie?api_key={key}&query={Uri.EscapeDataString(query)}&language={lang}";
            var results = new List<OnlineSearchResult>();

            try
            {
                var json = await _http.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);
                var items = doc.RootElement.GetProperty("results");

                foreach (var item in items.EnumerateArray())
                {
                    var poster = item.TryGetProperty("poster_path", out var pp) && pp.ValueKind != JsonValueKind.Null
                        ? $"{ImageBase}/w154{pp.GetString()}" : string.Empty;

                    results.Add(new OnlineSearchResult
                    {
                        Source       = OnlineSourceType.TMDb,
                        Id           = item.GetProperty("id").GetInt32().ToString(),
                        Title        = item.TryGetProperty("title", out var t)          ? t.GetString() ?? "" : "",
                        Year         = item.TryGetProperty("release_date", out var rd)  && rd.GetString()?.Length >= 4
                                       ? rd.GetString()![..4] : "",
                        Overview     = item.TryGetProperty("overview", out var ov)      ? ov.GetString() ?? "" : "",
                        ThumbnailUrl = poster
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"TMDb search error: {ex.Message}");
            }

            return results;
        }

        // ── Full detail + images ──────────────────────────────────────────────

        public static async Task<OnlineMetadata> FetchDetailsAsync(string movieId)
        {
            var key  = SettingsService.Current.TmdbApiKey;
            var lang = SettingsService.Current.Language;
            var meta = new OnlineMetadata();

            try
            {
                // Movie details
                var detailUrl = $"{BaseUrl}/movie/{movieId}?api_key={key}&language={lang}&append_to_response=credits";
                var json      = await _http.GetStringAsync(detailUrl);
                using var doc = JsonDocument.Parse(json);
                var root      = doc.RootElement;

                meta.Title         = root.TryGetProperty("title",          out var ti) ? ti.GetString() ?? "" : "";
                meta.OriginalTitle = root.TryGetProperty("original_title", out var ot) ? ot.GetString() ?? "" : "";
                meta.Overview      = root.TryGetProperty("overview",       out var ov) ? ov.GetString() ?? "" : "";

                if (root.TryGetProperty("release_date", out var rd) && rd.GetString()?.Length >= 4)
                    meta.Year = rd.GetString()![..4];

                // Genres
                if (root.TryGetProperty("genres", out var genres))
                {
                    var gList = new List<string>();
                    foreach (var g in genres.EnumerateArray())
                        if (g.TryGetProperty("name", out var gn)) gList.Add(gn.GetString() ?? "");
                    meta.Genres = string.Join(", ", gList);
                }

                // Credits
                if (root.TryGetProperty("credits", out var credits))
                {
                    // Director
                    if (credits.TryGetProperty("crew", out var crew))
                    {
                        var directors = new List<string>();
                        foreach (var c in crew.EnumerateArray())
                            if (c.TryGetProperty("job", out var job) && job.GetString() == "Director"
                                && c.TryGetProperty("name", out var cn))
                                directors.Add(cn.GetString() ?? "");
                        meta.Director = string.Join(", ", directors);
                    }
                    // Top cast (first 5)
                    if (credits.TryGetProperty("cast", out var cast))
                    {
                        var castList = new List<string>();
                        int count = 0;
                        foreach (var c in cast.EnumerateArray())
                        {
                            if (count++ >= 5) break;
                            if (c.TryGetProperty("name", out var cn)) castList.Add(cn.GetString() ?? "");
                        }
                        meta.Cast = string.Join(", ", castList);
                    }
                }

                // Posters (all available)
                await FetchImagesAsync(movieId, meta, key);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"TMDb detail error: {ex.Message}");
            }

            return meta;
        }

        private static async Task FetchImagesAsync(string movieId, OnlineMetadata meta, string key)
        {
            try
            {
                var imgUrl = $"{BaseUrl}/movie/{movieId}/images?api_key={key}";
                var json   = await _http.GetStringAsync(imgUrl);
                using var doc = JsonDocument.Parse(json);
                var root      = doc.RootElement;

                if (root.TryGetProperty("posters", out var posters))
                {
                    foreach (var p in posters.EnumerateArray())
                    {
                        if (p.TryGetProperty("file_path", out var fp))
                        {
                            var url = $"{ImageBase}/w500{fp.GetString()}";
                            if (!meta.ImageUrls.Contains(url))
                                meta.ImageUrls.Add(url);
                            if (meta.ImageUrls.Count >= 20) break; // cap at 20
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"TMDb images error: {ex.Message}");
            }
        }

        // Download artwork bytes from URL
        public static async Task<byte[]?> DownloadImageAsync(string url)
        {
            try { return await _http.GetByteArrayAsync(url); }
            catch { return null; }
        }
    }
}
