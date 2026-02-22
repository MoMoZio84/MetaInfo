using MediaInfo.Dialogs;
using MediaInfo.Localization;
using MediaInfo.Models;
using MediaInfo.Services;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MediaInfo
{
    public partial class MainWindow : Window
    {
        private MediaFile? _currentMedia;
        private bool _isDirty = false;

        // Dynamic field references for image editing
        private readonly Dictionary<string, TextBox> _imageEditFields = new();
        // Dynamic field references for audio/video editing
        private readonly Dictionary<string, TextBox> _avEditFields = new();
        private Button? _btnOnlineSearch;

        public MainWindow()
        {
            InitializeComponent();
            SettingsService.Load();
            ApplyTheme();
            UpdateThemeMenuChecks();
            BuildLanguageMenu();
            ApplyLocalization();
            SetupKeyboardShortcuts();
        }

        #region Theme

        private void ApplyTheme()
        {
            // Update App-level resources so ALL windows (dialogs etc.) pick up the theme
            var res = Application.Current.Resources;
            res["BackgroundBrush"]    = new SolidColorBrush(ThemeService.Background);
            res["SurfaceBrush"]       = new SolidColorBrush(ThemeService.Surface);
            res["SurfaceAltBrush"]    = new SolidColorBrush(ThemeService.SurfaceAlt);
            res["ForegroundBrush"]    = new SolidColorBrush(ThemeService.Foreground);
            res["SecondaryTextBrush"] = new SolidColorBrush(ThemeService.SecondaryText);
            res["AccentBrush"]        = new SolidColorBrush(ThemeService.Accent);
            res["BorderBrush"]        = new SolidColorBrush(ThemeService.Border);
            res["ReadOnlyBrush"]      = new SolidColorBrush(ThemeService.ReadOnly);
            res["MenuBgBrush"]        = new SolidColorBrush(ThemeService.MenuBg);
            res["MenuHighlightBrush"] = new SolidColorBrush(ThemeService.MenuHighlight);
            res["TabSelectedBrush"]   = new SolidColorBrush(ThemeService.TabSelected);
            res["TabUnselectedBrush"] = new SolidColorBrush(ThemeService.TabUnselected);
            res["ButtonBgBrush"]      = new SolidColorBrush(ThemeService.ButtonBg);
            res["ButtonHoverBrush"]   = new SolidColorBrush(ThemeService.ButtonHover);
            res["StatusBgBrush"]      = new SolidColorBrush(ThemeService.StatusBg);
            Background = new SolidColorBrush(ThemeService.Background);
        }

        private void UpdateThemeMenuChecks()
        {
            MenuThemeSystem.IsChecked = ThemeService.CurrentMode == ThemeMode.System;
            MenuThemeLight.IsChecked  = ThemeService.CurrentMode == ThemeMode.Light;
            MenuThemeDark.IsChecked   = ThemeService.CurrentMode == ThemeMode.Dark;
        }

        private void MenuTheme_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem mi && mi.Tag is string tag)
            {
                ThemeService.SetMode(tag switch
                {
                    "Light" => ThemeMode.Light,
                    "Dark"  => ThemeMode.Dark,
                    _       => ThemeMode.System
                });
                ApplyTheme();
                UpdateThemeMenuChecks();
                RefreshTabHeaders();
                if (_currentMedia != null) PopulateUI(_currentMedia);
            }
        }

        #endregion

        #region Localization

        private void BuildLanguageMenu()
        {
            MenuLanguage.Items.Clear();
            foreach (var lang in Strings.GetAvailableLanguages())
            {
                var item = new MenuItem
                {
                    Header = Strings.LanguageNames.TryGetValue(lang, out var name) ? name : lang,
                    Tag = lang
                };
                item.Click += LangMenuItem_Click;
                MenuLanguage.Items.Add(item);
            }
        }

        private void LangMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem mi && mi.Tag is string code)
            {
                Strings.SetLanguage(code);
                ApplyLocalization();
                if (_currentMedia != null) PopulateUI(_currentMedia);
            }
        }

        private void ApplyLocalization()
        {
            Title = Strings.Get("AppTitle");
            MenuFile.Header = Strings.Get("MenuFile");
            MenuOpen.Header = Strings.Get("MenuOpen");
            MenuSave.Header = Strings.Get("MenuSave");
            MenuExit.Header = Strings.Get("MenuExit");
            MenuLanguage.Header = Strings.Get("MenuLanguage");
            MenuHelp.Header = Strings.Get("MenuHelp");
            MenuAbout.Header = Strings.Get("MenuAbout");
            DropZoneText.Text = Strings.Get("DropHere");
            BtnSaveText.Text = Strings.Get("MenuSave");
            MenuView.Header = Strings.Get("MenuView");
            MenuSettings.Header = Strings.Get("MenuSettings");
            MenuThemeSystem.Header = Strings.Get("ThemeSystem");
            MenuThemeLight.Header  = Strings.Get("ThemeLight");
            MenuThemeDark.Header   = Strings.Get("ThemeDark");
            MenuView.Header = Strings.Get("MenuView");
            MenuThemeSystem.Header = Strings.Get("ThemeSystem");
            MenuThemeLight.Header  = Strings.Get("ThemeLight");
            MenuThemeDark.Header   = Strings.Get("ThemeDark");
            LblFileNameLabel.Text = Strings.Get("FileName") + ":";
            LblFileSizeLabel.Text = Strings.Get("FileSize") + ":";
            LblFileDateLabel.Text = Strings.Get("FileDate") + ":";
            LblFileFormatLabel.Text = Strings.Get("FileFormat") + ":";
            LblFileName.Text = _currentMedia?.FileName ?? Strings.Get("AppTitle");
        }

        #endregion

        #region Keyboard shortcuts

        private void SetupKeyboardShortcuts()
        {
            var openCmd = new RoutedCommand();
            openCmd.InputGestures.Add(new KeyGesture(Key.O, ModifierKeys.Control));
            CommandBindings.Add(new CommandBinding(openCmd, (_, _) => OpenFile()));

            var saveCmd = new RoutedCommand();
            saveCmd.InputGestures.Add(new KeyGesture(Key.S, ModifierKeys.Control));
            CommandBindings.Add(new CommandBinding(saveCmd, (_, _) => SaveMetadata()));
        }

        #endregion

        #region File Open / Drag-Drop

        private void MenuOpen_Click(object sender, RoutedEventArgs e) => OpenFile();

        private void OpenFile()
        {
            var dlg = new OpenFileDialog
            {
                Title = Strings.Get("OpenDialogTitle"),
                Filter = Strings.Get("FilterMedia")
            };
            if (dlg.ShowDialog() == true)
                LoadFile(dlg.FileName);
        }

        private void Window_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
                ? DragDropEffects.Copy
                : DragDropEffects.None;
            e.Handled = true;
        }

        private void Window_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files.Length > 0)
                    LoadFile(files[0]);
            }
        }

        private void LoadFile(string path)
        {
            try
            {
                var mediaType = MediaService.GetMediaType(path);
                if (mediaType == MediaType.Unknown)
                {
                    MessageBox.Show(Strings.Get("UnsupportedFile"), Strings.Get("AppTitle"),
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                _currentMedia = MediaService.Load(path);
                _isDirty = false;
                PopulateUI(_currentMedia);
                DropZone.Visibility = Visibility.Collapsed;
                MediaContent.Visibility = Visibility.Visible;
                MenuSave.IsEnabled = true;
                BtnSave.IsEnabled = true;
                StatusText.Text = path;
                LblFileName.Text = _currentMedia.FileName;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"{Strings.Get("UnsupportedFile")}\n{ex.Message}",
                    Strings.Get("AppTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region UI Population

        private void PopulateUI(MediaFile media)
        {
            // Show/hide online search button based on media type
            UpdateOnlineSearchButton(media.MediaType);

            // General left panel
            TxtFileName.Text = media.FileName;
            TxtFileSize.Text = FormatSize(media.FileSize);
            TxtFileDate.Text = media.FileDate.ToString("g");
            TxtFileFormat.Text = media.Format;

            // Show the right preview and build appropriate tabs
            switch (media.MediaType)
            {
                case MediaType.Image: PopulateImageUI(media); break;
                case MediaType.Audio: PopulateAudioUI(media); break;
                case MediaType.Video: PopulateVideoUI(media); break;
            }
        }

        private void UpdateOnlineSearchButton(MediaType type)
        {
            // Remove old button if present
            if (_btnOnlineSearch != null && BtnToolbarPanel.Children.Contains(_btnOnlineSearch))
                BtnToolbarPanel.Children.Remove(_btnOnlineSearch);

            if (type == MediaType.Image) return; // No online search for images

            bool isMusic = type == MediaType.Audio;
            _btnOnlineSearch = new Button
            {
                Style   = (Style)Resources["ToolbarButton"],
                Margin  = new Thickness(8, 0, 0, 0),
                ToolTip = isMusic ? "Search iTunes for metadata" : "Search TMDb for metadata"
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = isMusic ? "🎵 " : "🎬 ", FontSize = 13 });
            sp.Children.Add(new TextBlock { Text = isMusic ? "iTunes..." : "TMDb..." });
            _btnOnlineSearch.Content = sp;
            _btnOnlineSearch.Click  += BtnOnlineSearch_Click;
            BtnToolbarPanel.Children.Add(_btnOnlineSearch);
        }

        private void PopulateImageUI(MediaFile media)
        {
            // Preview
            ImagePreview.Visibility = Visibility.Visible;
            AudioPreview.Visibility = Visibility.Collapsed;
            VideoPreview.Visibility = Visibility.Collapsed;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(media.FilePath);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 400;
                bmp.EndInit();
                ImagePreview.Source = bmp;
            }
            catch { ImagePreview.Source = null; }

            // Quick info
            TxtQuickInfo.Text = $"{media.ImageWidth} × {media.ImageHeight} px";
            if (media.ResolutionX > 0)
                TxtQuickInfo.Text += $"\n{media.ResolutionX:0} DPI";

            // Build tabs
            _imageEditFields.Clear();
            TabsMedia.Items.Clear();

            // Tab: General image properties
            TabsMedia.Items.Add(CreateTab(Strings.Get("TabImage"), BuildImageGeneralTab(media)));

            // Tab: EXIF
            if (media.ExifData.Count > 0)
                TabsMedia.Items.Add(CreateTab(Strings.Get("TabExif"), BuildReadOnlyDictTab(media.ExifData)));

            // Tab: IPTC
            TabsMedia.Items.Add(CreateTab(Strings.Get("TabIPTC"), BuildIptcTab(media)));

            // Tab: XMP
            if (media.XmpData.Count > 0)
                TabsMedia.Items.Add(CreateTab(Strings.Get("TabXMP"), BuildReadOnlyDictTab(media.XmpData)));
        }

        private void PopulateAudioUI(MediaFile media)
        {
            ImagePreview.Visibility = Visibility.Collapsed;
            AudioPreview.Visibility = Visibility.Visible;
            VideoPreview.Visibility = Visibility.Collapsed;

            // Artwork in preview
            if (media.ArtworkData != null && media.ArtworkData.Length > 0)
            {
                ArtworkPreview.Source = LoadImageFromBytes(media.ArtworkData);
                ArtworkPreview.Visibility = Visibility.Visible;
            }
            else
            {
                ArtworkPreview.Source = null;
                ArtworkPreview.Visibility = Visibility.Collapsed;
            }

            // Quick info
            TxtQuickInfo.Text = FormatDuration(media.Duration);
            if (media.Bitrate > 0) TxtQuickInfo.Text += $" · {media.Bitrate} kbps";
            if (!string.IsNullOrEmpty(media.AudioCodec)) TxtQuickInfo.Text += $"\n{media.AudioCodec}";
            if (media.SampleRate > 0) TxtQuickInfo.Text += $" · {media.SampleRate / 1000.0:0.#} kHz";
            if (media.AudioChannels > 0) TxtQuickInfo.Text += $" · {media.AudioChannels}ch";

            // Build tabs
            _avEditFields.Clear();
            TabsMedia.Items.Clear();
            TabsMedia.Items.Add(CreateTab(Strings.Get("TabID3"), BuildAudioTagsTab(media)));
            TabsMedia.Items.Add(CreateTab(Strings.Get("TabAudio"), BuildAudioTechTab(media)));
            TabsMedia.Items.Add(CreateTab(Strings.Get("TabArtwork"), BuildArtworkTab(media)));
        }

        private void PopulateVideoUI(MediaFile media)
        {
            ImagePreview.Visibility = Visibility.Collapsed;
            AudioPreview.Visibility = Visibility.Collapsed;
            VideoPreview.Visibility = Visibility.Visible;

            // Artwork in preview
            if (media.ArtworkData != null && media.ArtworkData.Length > 0)
            {
                VideoArtworkPreview.Source = LoadImageFromBytes(media.ArtworkData);
                VideoArtworkPreview.Visibility = Visibility.Visible;
            }
            else
            {
                VideoArtworkPreview.Source = null;
                VideoArtworkPreview.Visibility = Visibility.Collapsed;
            }

            TxtQuickInfo.Text = $"{media.VideoWidth} × {media.VideoHeight}\n{FormatDuration(media.Duration)}";
            if (media.FrameRate > 0) TxtQuickInfo.Text += $" · {media.FrameRate:0.##} fps";
            if (!string.IsNullOrEmpty(media.VideoCodec)) TxtQuickInfo.Text += $"\n{media.VideoCodec}";

            _avEditFields.Clear();
            TabsMedia.Items.Clear();
            TabsMedia.Items.Add(CreateTab(Strings.Get("TabID3"), BuildAudioTagsTab(media)));
            TabsMedia.Items.Add(CreateTab(Strings.Get("TabVideo"), BuildVideoTechTab(media)));
            TabsMedia.Items.Add(CreateTab(Strings.Get("TabArtwork"), BuildArtworkTab(media)));
        }

        #endregion

        #region Tab Builders

        private TabItem CreateTab(string header, UIElement content)
        {
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(12),
                Content = content
            };
            // Use TextBlock as Header so Foreground is always respected,
            // regardless of whether the tab is selected or not
            var headerBlock = new TextBlock
            {
                Text       = header,
                Foreground = (SolidColorBrush)Application.Current.Resources["ForegroundBrush"]
            };
            return new TabItem
            {
                Header  = headerBlock,
                Content = scroll
            };
        }

        private void RefreshTabHeaders()
        {
            var fg = (SolidColorBrush)Application.Current.Resources["ForegroundBrush"];
            foreach (TabItem tab in TabsMedia.Items)
                if (tab.Header is TextBlock tb) tb.Foreground = fg;
        }

        private UIElement BuildImageGeneralTab(MediaFile media)
        {
            var panel = new StackPanel();
            AddSectionHeader(panel, Strings.Get("TabImage"));
            AddReadOnlyRow(panel, Strings.Get("Width"), media.ImageWidth > 0 ? $"{media.ImageWidth} px" : "");
            AddReadOnlyRow(panel, Strings.Get("Height"), media.ImageHeight > 0 ? $"{media.ImageHeight} px" : "");
            if (media.ResolutionX > 0) AddReadOnlyRow(panel, Strings.Get("Resolution"), $"{media.ResolutionX:0} × {media.ResolutionY:0}");
            if (!string.IsNullOrEmpty(media.ColorSpace)) AddReadOnlyRow(panel, Strings.Get("ColorSpace"), media.ColorSpace);
            if (media.ColorDepth > 0) AddReadOnlyRow(panel, Strings.Get("ColorDepth"), $"{media.ColorDepth} bit");

            if (media.GpsLatitude.HasValue)
            {
                AddSectionHeader(panel, "GPS");
                AddReadOnlyRow(panel, Strings.Get("Latitude"), $"{media.GpsLatitude:F6}°");
                AddReadOnlyRow(panel, Strings.Get("Longitude"), $"{media.GpsLongitude:F6}°");
                if (media.GpsAltitude.HasValue)
                    AddReadOnlyRow(panel, Strings.Get("Altitude"), $"{media.GpsAltitude:F1} m");
            }

            return panel;
        }

        private UIElement BuildReadOnlyDictTab(Dictionary<string, string> data)
        {
            var panel = new StackPanel();
            foreach (var kv in data.OrderBy(x => x.Key))
            {
                // Split key into category.name
                var parts = kv.Key.Split('.', 2);
                AddReadOnlyRow(panel, parts.Length > 1 ? parts[1] : kv.Key, kv.Value);
            }
            return panel;
        }

        private UIElement BuildIptcTab(MediaFile media)
        {
            var panel = new StackPanel();

            // Editable IPTC fields mapped to image tags (stored in XMP/IPTC via TagLib for JPEG)
            // For images, we expose the fields from the already-read IPTC dict as read-only
            // since full IPTC write requires libjpeg-specific handling
            var fields = new[]
            {
                ("Headline", "IPTCHeadline"),
                ("Caption", "IPTCCaption"),
                ("Byline", "IPTCByline"),
                ("Credit", "IPTCCredit"),
                ("Source", "IPTCSource"),
                ("City", "IPTCCity"),
                ("Country", "IPTCCountry"),
                ("Category", "IPTCCategory"),
                ("Keywords", "Keywords"),
                ("Copyright", "Copyright"),
            };

            foreach (var (key, labelKey) in fields)
            {
                media.IptcData.TryGetValue(key, out var val);
                // Also check full IPTC key
                if (string.IsNullOrEmpty(val))
                    val = media.IptcData.TryGetValue($"IPTC.{key}", out var val2) ? val2 : "";
                AddReadOnlyRow(panel, Strings.Get(labelKey), val ?? "");
            }

            // Show remaining IPTC data
            foreach (var kv in media.IptcData.OrderBy(x => x.Key))
            {
                if (!fields.Any(f => f.Item1 == kv.Key || $"IPTC.{f.Item1}" == kv.Key))
                    AddReadOnlyRow(panel, kv.Key, kv.Value);
            }

            return panel;
        }

        private UIElement BuildAudioTagsTab(MediaFile media)
        {
            var panel = new StackPanel();
            AddSectionHeader(panel, Strings.Get("TabID3"));
            AddEditableRow(panel, Strings.Get("Title"), media.Title, "Title", _avEditFields);
            AddEditableRow(panel, Strings.Get("Artist"), media.Artist, "Artist", _avEditFields);
            AddEditableRow(panel, Strings.Get("Album"), media.Album, "Album", _avEditFields);
            AddEditableRow(panel, Strings.Get("AlbumArtist"), media.AlbumArtist, "AlbumArtist", _avEditFields);
            AddEditableRow(panel, Strings.Get("Year"), media.Year > 0 ? media.Year.ToString() : "", "Year", _avEditFields);
            AddEditableRow(panel, Strings.Get("Track"), media.Track > 0 ? media.Track.ToString() : "", "Track", _avEditFields);
            AddEditableRow(panel, Strings.Get("Disc"), media.Disc > 0 ? media.Disc.ToString() : "", "Disc", _avEditFields);
            AddEditableRow(panel, Strings.Get("Genre"), media.Genre, "Genre", _avEditFields);
            AddEditableRow(panel, Strings.Get("Comment"), media.Comment, "Comment", _avEditFields);
            AddEditableRow(panel, Strings.Get("Composer"), media.Composer, "Composer", _avEditFields);
            AddEditableRow(panel, Strings.Get("Copyright"), media.Copyright, "Copyright", _avEditFields);
            AddEditableRow(panel, Strings.Get("Description"), media.Description, "Description", _avEditFields);
            return panel;
        }

        private UIElement BuildAudioTechTab(MediaFile media)
        {
            var panel = new StackPanel();
            AddSectionHeader(panel, Strings.Get("TabAudio"));
            AddReadOnlyRow(panel, Strings.Get("Duration"), FormatDuration(media.Duration));
            if (media.Bitrate > 0) AddReadOnlyRow(panel, Strings.Get("Bitrate"), $"{media.Bitrate} kbps");
            if (!string.IsNullOrEmpty(media.AudioCodec)) AddReadOnlyRow(panel, Strings.Get("AudioCodec"), media.AudioCodec);
            if (media.AudioChannels > 0) AddReadOnlyRow(panel, Strings.Get("Channels"), media.AudioChannels.ToString());
            if (media.SampleRate > 0) AddReadOnlyRow(panel, Strings.Get("SampleRate"), $"{media.SampleRate} Hz");
            return panel;
        }

        private UIElement BuildVideoTechTab(MediaFile media)
        {
            var panel = new StackPanel();
            AddSectionHeader(panel, Strings.Get("TabVideo"));
            AddReadOnlyRow(panel, Strings.Get("Width"), media.VideoWidth > 0 ? $"{media.VideoWidth} px" : "");
            AddReadOnlyRow(panel, Strings.Get("Height"), media.VideoHeight > 0 ? $"{media.VideoHeight} px" : "");
            AddReadOnlyRow(panel, Strings.Get("Duration"), FormatDuration(media.Duration));
            if (media.FrameRate > 0) AddReadOnlyRow(panel, Strings.Get("FrameRate"), $"{media.FrameRate:0.##} fps");
            if (media.Bitrate > 0) AddReadOnlyRow(panel, Strings.Get("Bitrate"), $"{media.Bitrate} kbps");
            if (!string.IsNullOrEmpty(media.VideoCodec)) AddReadOnlyRow(panel, Strings.Get("VideoCodec"), media.VideoCodec);
            if (!string.IsNullOrEmpty(media.VideoAudioCodec)) AddReadOnlyRow(panel, Strings.Get("AudioCodec"), media.VideoAudioCodec);
            if (media.VideoAudioChannels > 0) AddReadOnlyRow(panel, Strings.Get("Channels"), media.VideoAudioChannels.ToString());
            if (media.VideoSampleRate > 0) AddReadOnlyRow(panel, Strings.Get("SampleRate"), $"{media.VideoSampleRate} Hz");
            return panel;
        }

        private UIElement BuildArtworkTab(MediaFile media)
        {
            var panel = new StackPanel { Margin = new Thickness(0) };

            // Artwork display
            var imgBorder = new Border
            {
                Height = 220,
                Margin = new Thickness(0, 0, 0, 12),
                Background = (SolidColorBrush)Resources["BackgroundBrush"],
                BorderBrush = (SolidColorBrush)Resources["BorderBrush"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4)
            };

            var artImg = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(4), Name = "ArtworkTabImage" };
            if (media.ArtworkData != null && media.ArtworkData.Length > 0)
                artImg.Source = LoadImageFromBytes(media.ArtworkData);
            else
            {
                var noArt = new TextBlock
                {
                    Text = Strings.Get("NoArtwork"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (SolidColorBrush)Resources["SecondaryTextBrush"]
                };
                imgBorder.Child = noArt;
                panel.Children.Add(imgBorder);
                goto addButtons;
            }
            imgBorder.Child = artImg;
            panel.Children.Add(imgBorder);

            addButtons:
            // Buttons
            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal };

            var btnImport = new Button { Style = (Style)Resources["ToolbarButton"], Margin = new Thickness(0, 0, 8, 0) };
            btnImport.Content = new TextBlock { Text = "📁 " + Strings.Get("ArtworkImport") };
            btnImport.Click += (_, _) => ImportArtwork(media, artImg, imgBorder);

            var btnExport = new Button { Style = (Style)Resources["ToolbarButton"], Margin = new Thickness(0, 0, 8, 0) };
            btnExport.Content = new TextBlock { Text = "💾 " + Strings.Get("ArtworkExport") };
            btnExport.IsEnabled = media.ArtworkData != null;
            btnExport.Click += (_, _) => ExportArtwork(media);

            var btnRemove = new Button { Style = (Style)Resources["ToolbarButton"] };
            btnRemove.Content = new TextBlock { Text = "🗑 " + Strings.Get("ArtworkRemove") };
            btnRemove.IsEnabled = media.ArtworkData != null;
            btnRemove.Click += (_, _) => RemoveArtwork(media, artImg, imgBorder, btnExport, btnRemove);

            btnPanel.Children.Add(btnImport);
            btnPanel.Children.Add(btnExport);
            btnPanel.Children.Add(btnRemove);
            panel.Children.Add(btnPanel);

            // Info
            if (media.ArtworkData != null)
            {
                var info = new TextBlock
                {
                    Text = $"{media.ArtworkMimeType} · {FormatSize(media.ArtworkData.Length)}",
                    Foreground = (SolidColorBrush)Resources["SecondaryTextBrush"],
                    FontSize = 11,
                    Margin = new Thickness(0, 8, 0, 0)
                };
                panel.Children.Add(info);
            }

            return panel;
        }

        #endregion

        #region Row helpers

        private void AddSectionHeader(StackPanel panel, string text)
        {
            panel.Children.Add(new TextBlock
            {
                Text = text,
                Style = (Style)Resources["SectionHeader"]
            });
        }

        private void AddReadOnlyRow(StackPanel panel, string label, string value)
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var lbl = new TextBlock { Text = label, Style = (Style)Resources["LabelStyle"] };
            var txt = new TextBox
            {
                Text = value,
                Style = (Style)Resources["ReadOnlyValueStyle"],
                TextWrapping = TextWrapping.Wrap
            };

            Grid.SetColumn(lbl, 0);
            Grid.SetColumn(txt, 1);
            row.Children.Add(lbl);
            row.Children.Add(txt);
            panel.Children.Add(row);
        }

        private void AddEditableRow(StackPanel panel, string label, string value,
            string fieldKey, Dictionary<string, TextBox> fields)
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var lbl = new TextBlock { Text = label, Style = (Style)Resources["LabelStyle"] };
            var txt = new TextBox
            {
                Text = value,
                Style = (Style)Resources["ValueStyle"],
                IsReadOnly = false
            };
            txt.TextChanged += (_, _) => { _isDirty = true; };

            fields[fieldKey] = txt;

            Grid.SetColumn(lbl, 0);
            Grid.SetColumn(txt, 1);
            row.Children.Add(lbl);
            row.Children.Add(txt);
            panel.Children.Add(row);
        }

        #endregion

        #region Artwork management

        private void ImportArtwork(MediaFile media, Image artImg, Border border)
        {
            var dlg = new OpenFileDialog
            {
                Title = Strings.Get("ArtworkImport"),
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.gif"
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                media.ArtworkData = File.ReadAllBytes(dlg.FileName);
                media.ArtworkMimeType = Path.GetExtension(dlg.FileName).ToLower() switch
                {
                    ".png" => "image/png",
                    ".gif" => "image/gif",
                    ".bmp" => "image/bmp",
                    _ => "image/jpeg"
                };
                var bmp = LoadImageFromBytes(media.ArtworkData);
                artImg.Source = bmp;
                border.Child = artImg;

                // Update small preview
                if (media.MediaType == MediaType.Audio) { ArtworkPreview.Source = bmp; ArtworkPreview.Visibility = Visibility.Visible; }
                else if (media.MediaType == MediaType.Video) { VideoArtworkPreview.Source = bmp; VideoArtworkPreview.Visibility = Visibility.Visible; }

                _isDirty = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Strings.Get("AppTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ExportArtwork(MediaFile media)
        {
            if (media.ArtworkData == null) return;
            var ext = media.ArtworkMimeType.Contains("png") ? ".png" : ".jpg";
            var dlg = new SaveFileDialog
            {
                Title = Strings.Get("ArtworkExport"),
                FileName = $"artwork{ext}",
                Filter = ext == ".png" ? "PNG Image|*.png" : "JPEG Image|*.jpg"
            };
            if (dlg.ShowDialog() == true)
                File.WriteAllBytes(dlg.FileName, media.ArtworkData);
        }

        private void RemoveArtwork(MediaFile media, Image artImg, Border border, Button btnExport, Button btnRemove)
        {
            media.ArtworkData = null;
            media.ArtworkMimeType = string.Empty;
            artImg.Source = null;
            border.Child = new TextBlock
            {
                Text = Strings.Get("NoArtwork"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (SolidColorBrush)Resources["SecondaryTextBrush"]
            };
            btnExport.IsEnabled = false;
            btnRemove.IsEnabled = false;
            if (media.MediaType == MediaType.Audio) ArtworkPreview.Visibility = Visibility.Collapsed;
            else if (media.MediaType == MediaType.Video) VideoArtworkPreview.Visibility = Visibility.Collapsed;
            _isDirty = true;
        }

        #endregion

        #region Save

        private void MenuSave_Click(object sender, RoutedEventArgs e) => SaveMetadata();

        private void SaveMetadata()
        {
            if (_currentMedia == null) return;

            // Read back editable fields
            if (_currentMedia.MediaType is MediaType.Audio or MediaType.Video)
            {
                if (_avEditFields.TryGetValue("Title", out var f)) _currentMedia.Title = f.Text;
                if (_avEditFields.TryGetValue("Artist", out f)) _currentMedia.Artist = f.Text;
                if (_avEditFields.TryGetValue("Album", out f)) _currentMedia.Album = f.Text;
                if (_avEditFields.TryGetValue("AlbumArtist", out f)) _currentMedia.AlbumArtist = f.Text;
                if (_avEditFields.TryGetValue("Year", out f)) { if (uint.TryParse(f.Text, out var y)) _currentMedia.Year = y; }
                if (_avEditFields.TryGetValue("Track", out f)) { if (uint.TryParse(f.Text, out var t)) _currentMedia.Track = t; }
                if (_avEditFields.TryGetValue("Disc", out f)) { if (uint.TryParse(f.Text, out var d)) _currentMedia.Disc = d; }
                if (_avEditFields.TryGetValue("Genre", out f)) _currentMedia.Genre = f.Text;
                if (_avEditFields.TryGetValue("Comment", out f)) _currentMedia.Comment = f.Text;
                if (_avEditFields.TryGetValue("Composer", out f)) _currentMedia.Composer = f.Text;
                if (_avEditFields.TryGetValue("Copyright", out f)) _currentMedia.Copyright = f.Text;
                if (_avEditFields.TryGetValue("Description", out f)) _currentMedia.Description = f.Text;
            }

            try
            {
                MediaService.Save(_currentMedia);
                _isDirty = false;
                StatusText.Text = Strings.Get("SaveSuccess");
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(Strings.Get("SaveError"), ex.Message),
                    Strings.Get("AppTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region Helpers

        private static BitmapImage LoadImageFromBytes(byte[] data)
        {
            var bmp = new BitmapImage();
            using var ms = new MemoryStream(data);
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.#} KB";
            if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):0.##} MB";
            return $"{bytes / (1024.0 * 1024 * 1024):0.##} GB";
        }

        private static string FormatDuration(TimeSpan ts)
        {
            if (ts.TotalHours >= 1)
                return $"{(int)ts.TotalHours}:{ts.Minutes:D2}:{ts.Seconds:D2}";
            return $"{ts.Minutes}:{ts.Seconds:D2}";
        }

        #endregion

        #region Menu handlers

        private void MenuExit_Click(object sender, RoutedEventArgs e)
        {
            if (_isDirty)
            {
                var r = MessageBox.Show("Save changes before exiting?", Strings.Get("AppTitle"),
                    MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (r == MessageBoxResult.Yes) SaveMetadata();
                else if (r == MessageBoxResult.Cancel) return;
            }
            Application.Current.Shutdown();
        }

        private void MenuAbout_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(Strings.Get("About"), Strings.Get("AppTitle"),
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MenuSettings_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SettingsDialog { Owner = this };
            dlg.ShowDialog();
        }

        private void BtnOnlineSearch_Click(object sender, RoutedEventArgs e)
        {
            if (_currentMedia == null) return;
            bool isMusic = _currentMedia.MediaType == MediaType.Audio;
            bool isVideo = _currentMedia.MediaType == MediaType.Video;

            // Check TMDb key for video
            if (isVideo && !Services.Online.TmdbService.HasApiKey)
            {
                var r = MessageBox.Show(
                    "TMDb API key not set. Open Settings now?",
                    Strings.Get("AppTitle"), MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (r == MessageBoxResult.Yes)
                {
                    new SettingsDialog { Owner = this }.ShowDialog();
                    if (!Services.Online.TmdbService.HasApiKey) return;
                }
                else return;
            }

            // Suggest query from current metadata
            var suggest = !string.IsNullOrEmpty(_currentMedia.Title)
                ? _currentMedia.Title
                : System.IO.Path.GetFileNameWithoutExtension(_currentMedia.FileName);

            OnlineSearchDialog dlg;
            try
            {
                dlg = new OnlineSearchDialog(isMusic, suggest) { Owner = this };
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error opening search dialog:\n{ex.GetType().Name}: {ex.Message}\n\n{ex.StackTrace}",
                    "Debug Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            if (dlg.ShowDialog() != true) return;

            var meta = dlg.SelectedMetadata;
            if (meta == null) return;

            // Apply metadata to current media
            if (!string.IsNullOrEmpty(meta.Title))
            {
                _currentMedia.Title = meta.Title;
                if (_avEditFields.TryGetValue("Title", out var f)) f.Text = meta.Title;
            }
            if (!string.IsNullOrEmpty(meta.Year) && uint.TryParse(meta.Year, out var yr))
            {
                _currentMedia.Year = yr;
                if (_avEditFields.TryGetValue("Year", out var f)) f.Text = yr.ToString();
            }
            if (!string.IsNullOrEmpty(meta.Genres))
            {
                _currentMedia.Genre = meta.Genres;
                if (_avEditFields.TryGetValue("Genre", out var f)) f.Text = meta.Genres;
            }
            if (!string.IsNullOrEmpty(meta.Overview))
            {
                _currentMedia.Description = meta.Overview;
                if (_avEditFields.TryGetValue("Description", out var f)) f.Text = meta.Overview;
            }
            if (!string.IsNullOrEmpty(meta.Artist))
            {
                _currentMedia.Artist = meta.Artist;
                if (_avEditFields.TryGetValue("Artist", out var f)) f.Text = meta.Artist;
            }
            if (!string.IsNullOrEmpty(meta.Album))
            {
                _currentMedia.Album = meta.Album;
                if (_avEditFields.TryGetValue("Album", out var f)) f.Text = meta.Album;
            }
            if (!string.IsNullOrEmpty(meta.AlbumArtist))
            {
                _currentMedia.AlbumArtist = meta.AlbumArtist;
                if (_avEditFields.TryGetValue("AlbumArtist", out var f)) f.Text = meta.AlbumArtist;
            }
            if (!string.IsNullOrEmpty(meta.Composer))
            {
                _currentMedia.Composer = meta.Composer;
                if (_avEditFields.TryGetValue("Composer", out var f)) f.Text = meta.Composer;
            }
            if (!string.IsNullOrEmpty(meta.Copyright))
            {
                _currentMedia.Copyright = meta.Copyright;
                if (_avEditFields.TryGetValue("Copyright", out var f)) f.Text = meta.Copyright;
            }
            if (!string.IsNullOrEmpty(meta.Director))
            {
                // Store director in Comment field for video
                _currentMedia.Comment = meta.Director;
                if (_avEditFields.TryGetValue("Comment", out var f)) f.Text = meta.Director;
            }

            // Apply cover art
            if (dlg.SelectedCover != null && dlg.SelectedCover.Length > 0)
            {
                _currentMedia.ArtworkData     = dlg.SelectedCover;
                _currentMedia.ArtworkMimeType = dlg.SelectedCoverMime;

                // Update artwork preview
                var bmp = LoadImageFromBytes(dlg.SelectedCover);
                if (_currentMedia.MediaType == MediaType.Audio)
                {
                    ArtworkPreview.Source     = bmp;
                    ArtworkPreview.Visibility = Visibility.Visible;
                }
                else if (_currentMedia.MediaType == MediaType.Video)
                {
                    VideoArtworkPreview.Source     = bmp;
                    VideoArtworkPreview.Visibility = Visibility.Visible;
                }

                // Refresh artwork tab
                PopulateUI(_currentMedia);
            }

            _isDirty = true;
            StatusText.Text = $"Metadata from {(isMusic ? "iTunes" : "TMDb")} applied. Save to write to file.";
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (_isDirty)
            {
                var r = MessageBox.Show("Save changes before exiting?", Strings.Get("AppTitle"),
                    MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (r == MessageBoxResult.Yes) SaveMetadata();
                else if (r == MessageBoxResult.Cancel) { e.Cancel = true; return; }
            }
            base.OnClosing(e);
        }

        #endregion

        private void MenuFile_Click(object sender, RoutedEventArgs e)
        {

        }
    }
}
