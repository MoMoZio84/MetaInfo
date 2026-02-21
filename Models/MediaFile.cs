using System.Collections.Generic;

namespace MediaInfo.Models
{
    public enum MediaType { Unknown, Image, Audio, Video }

    public class MediaFile
    {
        public string FilePath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public long FileSize { get; set; }
        public System.DateTime FileDate { get; set; }
        public string Format { get; set; } = string.Empty;
        public MediaType MediaType { get; set; }

        // Image specific
        public int ImageWidth { get; set; }
        public int ImageHeight { get; set; }
        public int ColorDepth { get; set; }
        public string ColorSpace { get; set; } = string.Empty;
        public double ResolutionX { get; set; }
        public double ResolutionY { get; set; }

        // Audio/Video common
        public System.TimeSpan Duration { get; set; }
        public int Bitrate { get; set; }

        // Audio specific
        public int AudioChannels { get; set; }
        public int SampleRate { get; set; }
        public string AudioCodec { get; set; } = string.Empty;

        // Video specific
        public int VideoWidth { get; set; }
        public int VideoHeight { get; set; }
        public string VideoCodec { get; set; } = string.Empty;
        public double FrameRate { get; set; }
        public string VideoAudioCodec { get; set; } = string.Empty;
        public int VideoAudioChannels { get; set; }
        public int VideoSampleRate { get; set; }

        // Editable tags (Audio/Video via TagLib)
        public string Title { get; set; } = string.Empty;
        public string Artist { get; set; } = string.Empty;
        public string Album { get; set; } = string.Empty;
        public string AlbumArtist { get; set; } = string.Empty;
        public uint Year { get; set; }
        public uint Track { get; set; }
        public uint Disc { get; set; }
        public string Genre { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
        public string Composer { get; set; } = string.Empty;
        public string Copyright { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        // EXIF (read-only from MetadataExtractor, some editable via TagLib for JPEG)
        public Dictionary<string, string> ExifData { get; set; } = new();

        // IPTC
        public Dictionary<string, string> IptcData { get; set; } = new();

        // XMP
        public Dictionary<string, string> XmpData { get; set; } = new();

        // Artwork
        public byte[]? ArtworkData { get; set; }
        public string ArtworkMimeType { get; set; } = string.Empty;

        // GPS
        public double? GpsLatitude { get; set; }
        public double? GpsLongitude { get; set; }
        public double? GpsAltitude { get; set; }
    }
}
