using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaInfo.Models;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Iptc;
using MetadataExtractor.Formats.Xmp;
using TagLib;

namespace MediaInfo.Services
{
    public static class MediaService
    {
        private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tiff", ".tif", ".webp" };

        private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".flac", ".ogg", ".wav", ".m4a", ".aac", ".wma" };

        private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".m4v" };

        public static MediaType GetMediaType(string path)
        {
            var ext = Path.GetExtension(path);
            if (ImageExtensions.Contains(ext)) return MediaType.Image;
            if (AudioExtensions.Contains(ext)) return MediaType.Audio;
            if (VideoExtensions.Contains(ext)) return MediaType.Video;
            return MediaType.Unknown;
        }

        public static MediaFile Load(string filePath)
        {
            var info = new FileInfo(filePath);
            var media = new MediaFile
            {
                FilePath = filePath,
                FileName = info.Name,
                FileSize = info.Length,
                FileDate = info.LastWriteTime,
                Format = info.Extension.TrimStart('.').ToUpperInvariant(),
                MediaType = GetMediaType(filePath)
            };

            if (media.MediaType == MediaType.Unknown)
                throw new NotSupportedException("Unsupported file type.");

            // Read technical + metadata via TagLib
            LoadWithTagLib(media, filePath);

            // Read EXIF/IPTC/XMP via MetadataExtractor
            LoadWithMetadataExtractor(media, filePath);

            return media;
        }

        private static void LoadWithTagLib(MediaFile media, string filePath)
        {
            try
            {
                using var file = TagLib.File.Create(filePath);
                var tag = file.Tag;

                media.Title = tag.Title ?? string.Empty;
                media.Artist = tag.FirstPerformer ?? string.Empty;
                media.Album = tag.Album ?? string.Empty;
                media.AlbumArtist = tag.FirstAlbumArtist ?? string.Empty;
                media.Year = tag.Year;
                media.Track = tag.Track;
                media.Disc = tag.Disc;
                media.Genre = tag.FirstGenre ?? string.Empty;
                media.Comment = tag.Comment ?? string.Empty;
                media.Composer = tag.FirstComposer ?? string.Empty;
                media.Copyright = tag.Copyright ?? string.Empty;
                media.Description = tag.Description ?? string.Empty;

                // Artwork
                if (tag.Pictures != null && tag.Pictures.Length > 0)
                {
                    var pic = tag.Pictures[0];
                    media.ArtworkData = pic.Data.Data;
                    media.ArtworkMimeType = pic.MimeType ?? "image/jpeg";
                }

                // Technical info
                var props = file.Properties;
                if (props != null)
                {
                    media.Duration = props.Duration;
                    media.Bitrate = props.AudioBitrate;

                    if (media.MediaType == MediaType.Audio)
                    {
                        media.AudioChannels = props.AudioChannels;
                        media.SampleRate = props.AudioSampleRate;
                        media.AudioCodec = GetAudioCodec(file);
                    }
                    else if (media.MediaType == MediaType.Video)
                    {
                        media.VideoWidth = props.VideoWidth;
                        media.VideoHeight = props.VideoHeight;
                        media.VideoCodec = GetVideoCodec(file);
                        media.VideoAudioCodec = GetAudioCodec(file);
                        media.VideoAudioChannels = props.AudioChannels;
                        media.VideoSampleRate = props.AudioSampleRate;
                        // FrameRate: try to extract from codec description string
                        foreach (var codec in props.Codecs)
                        {
                            if (codec.MediaTypes.HasFlag(TagLib.MediaTypes.Video))
                            {
                                // TagLib exposes frame rate in description for some formats
                                var desc = codec.Description ?? string.Empty;
                                // e.g. "XVID Video" — frame rate not always available via TagLib
                                // Will be enriched by MediaService if needed
                            }
                        }
                    }
                    else if (media.MediaType == MediaType.Image)
                    {
                        media.ImageWidth = props.PhotoWidth;
                        media.ImageHeight = props.PhotoHeight;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"TagLib error: {ex.Message}");
            }
        }

        private static string GetAudioCodec(TagLib.File file)
        {
            foreach (var codec in file.Properties?.Codecs ?? Array.Empty<ICodec>())
                if (codec.MediaTypes.HasFlag(TagLib.MediaTypes.Audio))
                    return codec.Description;
            return string.Empty;
        }

        private static string GetVideoCodec(TagLib.File file)
        {
            foreach (var codec in file.Properties?.Codecs ?? Array.Empty<ICodec>())
                if (codec.MediaTypes.HasFlag(TagLib.MediaTypes.Video))
                    return codec.Description;
            return string.Empty;
        }

        private static void LoadWithMetadataExtractor(MediaFile media, string filePath)
        {
            try
            {
                var directories = ImageMetadataReader.ReadMetadata(filePath);

                foreach (var directory in directories)
                {
                    if (directory is ExifIfd0Directory || directory is ExifSubIfdDirectory)
                    {
                        foreach (var tag in directory.Tags)
                        {
                            var desc = directory.GetDescription(tag.Type);
                            if (!string.IsNullOrEmpty(desc))
                                media.ExifData[$"{directory.Name}.{tag.Name}"] = desc;
                        }

                        // GPS
                        if (directory is ExifIfd0Directory ifd0)
                        {
                            // GPS will be in GpsDirectory
                        }
                    }
                    else if (directory is GpsDirectory gps)
                    {
                        var loc = gps.GetGeoLocation();
                        if (loc != null)
                        {
                            media.GpsLatitude = loc.Latitude;
                            media.GpsLongitude = loc.Longitude;
                        }
                        if (gps.ContainsTag(GpsDirectory.TagAltitude))
                            media.GpsAltitude = gps.GetDouble(GpsDirectory.TagAltitude);

                        foreach (var tag in gps.Tags)
                        {
                            var desc = gps.GetDescription(tag.Type);
                            if (!string.IsNullOrEmpty(desc))
                                media.ExifData[$"GPS.{tag.Name}"] = desc;
                        }
                    }
                    else if (directory is IptcDirectory iptc)
                    {
                        // Common IPTC fields
                        AddIfPresent(media.IptcData, "Headline", iptc.GetDescription(IptcDirectory.TagHeadline));
                        AddIfPresent(media.IptcData, "Caption", iptc.GetDescription(IptcDirectory.TagCaption));
                        AddIfPresent(media.IptcData, "Byline", iptc.GetDescription(IptcDirectory.TagByLine));
                        AddIfPresent(media.IptcData, "Credit", iptc.GetDescription(IptcDirectory.TagCredit));
                        AddIfPresent(media.IptcData, "Source", iptc.GetDescription(IptcDirectory.TagSource));
                        AddIfPresent(media.IptcData, "City", iptc.GetDescription(IptcDirectory.TagCity));
                        AddIfPresent(media.IptcData, "Country", iptc.GetDescription(IptcDirectory.TagCountryOrPrimaryLocationName));
                        AddIfPresent(media.IptcData, "Category", iptc.GetDescription(IptcDirectory.TagCategory));
                        AddIfPresent(media.IptcData, "Keywords", iptc.GetDescription(IptcDirectory.TagKeywords));
                        AddIfPresent(media.IptcData, "Copyright", iptc.GetDescription(IptcDirectory.TagCopyrightNotice));
                        foreach (var tag in iptc.Tags)
                        {
                            var desc = iptc.GetDescription(tag.Type);
                            if (!string.IsNullOrEmpty(desc))
                                media.IptcData[$"IPTC.{tag.Name}"] = desc;
                        }
                    }
                    else if (directory is XmpDirectory xmp)
                    {
                        if (xmp.XmpMeta != null)
                        {
                            foreach (var prop in xmp.XmpMeta.Properties)
                            {
                                if (!string.IsNullOrEmpty(prop.Value))
                                    media.XmpData[prop.Path ?? prop.Namespace ?? "?"] = prop.Value;
                            }
                        }
                    }
                    else
                    {
                        // Catch-all for other directories (PNG info, JFIF, etc.)
                        foreach (var tag in directory.Tags)
                        {
                            var desc = directory.GetDescription(tag.Type);
                            if (!string.IsNullOrEmpty(desc))
                                media.ExifData[$"{directory.Name}.{tag.Name}"] = desc;
                        }
                    }

                    // Image dimensions from metadata if not set by TagLib
                    if (media.MediaType == MediaType.Image)
                    {
                        if (media.ImageWidth == 0)
                        {
                            if (directory is ExifIfd0Directory d0 && d0.ContainsTag(ExifIfd0Directory.TagImageWidth))
                                media.ImageWidth = d0.GetInt32(ExifIfd0Directory.TagImageWidth);
                            else if (directory is ExifSubIfdDirectory dsub && dsub.ContainsTag(ExifSubIfdDirectory.TagExifImageWidth))
                                media.ImageWidth = dsub.GetInt32(ExifSubIfdDirectory.TagExifImageWidth);
                        }
                        if (media.ImageHeight == 0)
                        {
                            if (directory is ExifIfd0Directory d0h && d0h.ContainsTag(ExifIfd0Directory.TagImageHeight))
                                media.ImageHeight = d0h.GetInt32(ExifIfd0Directory.TagImageHeight);
                            else if (directory is ExifSubIfdDirectory dsubh && dsubh.ContainsTag(ExifSubIfdDirectory.TagExifImageHeight))
                                media.ImageHeight = dsubh.GetInt32(ExifSubIfdDirectory.TagExifImageHeight);
                        }
                        if (media.ResolutionX == 0 && directory is ExifIfd0Directory dres)
                        {
                            if (dres.ContainsTag(ExifIfd0Directory.TagXResolution))
                                media.ResolutionX = dres.GetDouble(ExifIfd0Directory.TagXResolution);
                            if (dres.ContainsTag(ExifIfd0Directory.TagYResolution))
                                media.ResolutionY = dres.GetDouble(ExifIfd0Directory.TagYResolution);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"MetadataExtractor error: {ex.Message}");
            }

            // Fallback image dimensions using System.Windows.Media.Imaging
            if (media.MediaType == MediaType.Image && (media.ImageWidth == 0 || media.ImageHeight == 0))
            {
                TryReadImageDimensions(media, filePath);
            }
        }

        private static void TryReadImageDimensions(MediaFile media, string filePath)
        {
            try
            {
                var decoder = System.Windows.Media.Imaging.BitmapDecoder.Create(
                    new Uri(filePath),
                    System.Windows.Media.Imaging.BitmapCreateOptions.DelayCreation,
                    System.Windows.Media.Imaging.BitmapCacheOption.None);
                var frame = decoder.Frames[0];
                media.ImageWidth = frame.PixelWidth;
                media.ImageHeight = frame.PixelHeight;
            }
            catch { }
        }

        private static void AddIfPresent(Dictionary<string, string> dict, string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                dict[key] = value;
        }

        public static void Save(MediaFile media)
        {
            using var file = TagLib.File.Create(media.FilePath);
            var tag = file.Tag;

            tag.Title = NullIfEmpty(media.Title);
            tag.Performers = SplitTag(media.Artist);
            tag.Album = NullIfEmpty(media.Album);
            tag.AlbumArtists = SplitTag(media.AlbumArtist);
            tag.Year = media.Year;
            tag.Track = media.Track;
            tag.Disc = media.Disc;
            tag.Genres = SplitTag(media.Genre);
            tag.Comment = NullIfEmpty(media.Comment);
            tag.Composers = SplitTag(media.Composer);
            tag.Copyright = NullIfEmpty(media.Copyright);
            tag.Description = NullIfEmpty(media.Description);

            // Artwork
            if (media.ArtworkData != null && media.ArtworkData.Length > 0)
            {
                var pic = new TagLib.Picture(new TagLib.ByteVector(media.ArtworkData))
                {
                    Type = TagLib.PictureType.FrontCover,
                    MimeType = media.ArtworkMimeType
                };
                tag.Pictures = new TagLib.IPicture[] { pic };
            }
            else
            {
                tag.Pictures = Array.Empty<TagLib.IPicture>();
            }

            file.Save();
        }

        private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s;
        private static string[] SplitTag(string s) => string.IsNullOrWhiteSpace(s)
            ? Array.Empty<string>()
            : new[] { s };
    }
}
