using MediaInfo.Models;
using MediaInfo.Services;
using MediaInfo.Services.Online;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;

namespace MediaInfo.Dialogs
{
    /// <summary>
    /// Dialog: search TMDb or MusicBrainz, pick a result, choose a cover, apply to MediaFile.
    /// </summary>
    public class OnlineSearchDialog : Window
    {
        // ── Input ────────────────────────────────────────────────────────────
        private readonly bool _isMusicFile;

        // ── Output ───────────────────────────────────────────────────────────
        public OnlineMetadata? SelectedMetadata { get; private set; }
        public byte[]?         SelectedCover    { get; private set; }
        public string          SelectedCoverMime { get; private set; } = "image/jpeg";

        // ── UI controls ──────────────────────────────────────────────────────
        private readonly TextBox     _searchBox;
        private readonly Button      _btnSearch;
        private readonly ListBox     _resultsList;
        private readonly TextBlock   _detailTitle;
        private readonly TextBlock   _detailYear;
        private readonly TextBlock   _detailOverview;
        private readonly TextBlock   _detailExtra;
        private readonly WrapPanel   _coverPanel;
        private readonly ScrollViewer _coverScroll;
        private readonly Button      _btnApply;
        private readonly TextBlock   _statusText;
        private readonly ProgressBar _progress;

        private List<OnlineSearchResult> _results = new();
        private OnlineMetadata?          _fetchedMeta;
        private string?                  _selectedCoverUrl;
        private readonly HttpClient      _httpForThumbs = new();

        public OnlineSearchDialog(bool isMusicFile, string suggestedQuery = "")
        {
            _isMusicFile = isMusicFile;
            Title  = isMusicFile ? "Search MusicBrainz" : "Search TMDb";
            Width  = 860;
            Height = 640;
            MinWidth  = 700;
            MinHeight = 500;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(ThemeService.Background);
            Foreground = new SolidColorBrush(ThemeService.Foreground);

            // ── Root grid ────────────────────────────────────────────────────
            var root = new Grid { Margin = new Thickness(12) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // search bar
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // progress
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // main
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // status
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // buttons

            // ── Search bar ───────────────────────────────────────────────────
            var searchRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            _searchBox = new TextBox
            {
                Text            = suggestedQuery,
                FontSize        = 13,
                Padding         = new Thickness(8, 5, 8, 5),
                Background      = new SolidColorBrush(ThemeService.Surface),
                Foreground      = new SolidColorBrush(ThemeService.Foreground),
                BorderBrush     = new SolidColorBrush(ThemeService.Border),
                BorderThickness = new Thickness(1),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _searchBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) DoSearch(); };

            _btnSearch = MakeButton(isMusicFile ? "🔍 Search MusicBrainz" : "🔍 Search TMDb", isAccent: true);
            _btnSearch.Width  = 180;
            _btnSearch.Margin = new Thickness(8, 0, 0, 0);
            _btnSearch.Click += (_, _) => DoSearch();

            DockPanel.SetDock(_btnSearch, Dock.Right);
            searchRow.Children.Add(_btnSearch);
            searchRow.Children.Add(_searchBox);
            Grid.SetRow(searchRow, 0);
            root.Children.Add(searchRow);

            // ── Progress ─────────────────────────────────────────────────────
            _progress = new ProgressBar
            {
                IsIndeterminate = true,
                Height          = 3,
                Margin          = new Thickness(0, 0, 0, 6),
                Visibility      = Visibility.Collapsed,
                Foreground      = new SolidColorBrush(ThemeService.Accent),
                Background      = new SolidColorBrush(ThemeService.Border)
            };
            Grid.SetRow(_progress, 1);
            root.Children.Add(_progress);

            // ── Main area: results | detail+covers ──────────────────────────
            var mainGrid = new Grid();
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(mainGrid, 2);
            root.Children.Add(mainGrid);

            // Results list
            _resultsList = new ListBox
            {
                Background      = new SolidColorBrush(ThemeService.Surface),
                Foreground      = new SolidColorBrush(ThemeService.Foreground),
                BorderBrush     = new SolidColorBrush(ThemeService.Border),
                BorderThickness = new Thickness(1),
                FontSize        = 12
            };
            _resultsList.SelectionChanged += ResultsList_SelectionChanged;
            Grid.SetColumn(_resultsList, 0);
            mainGrid.Children.Add(_resultsList);

            // Splitter
            var splitter = new GridSplitter
            {
                Width               = 8,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Background          = new SolidColorBrush(ThemeService.Border)
            };
            Grid.SetColumn(splitter, 1);
            mainGrid.Children.Add(splitter);

            // Right panel
            var rightPanel = new DockPanel();
            Grid.SetColumn(rightPanel, 2);
            mainGrid.Children.Add(rightPanel);

            // Detail text (top)
            var detailPanel = new StackPanel
            {
                Margin          = new Thickness(8, 0, 0, 0),
                MaxHeight       = 160
            };
            DockPanel.SetDock(detailPanel, Dock.Top);

            _detailTitle = new TextBlock
            {
                FontSize   = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ThemeService.Foreground),
                TextWrapping = TextWrapping.Wrap,
                Margin     = new Thickness(0, 0, 0, 2)
            };
            _detailYear = new TextBlock
            {
                FontSize   = 12,
                Foreground = new SolidColorBrush(ThemeService.SecondaryText),
                Margin     = new Thickness(0, 0, 0, 4)
            };
            _detailExtra = new TextBlock
            {
                FontSize     = 11,
                Foreground   = new SolidColorBrush(ThemeService.SecondaryText),
                TextWrapping = TextWrapping.Wrap,
                Margin       = new Thickness(0, 0, 0, 4)
            };
            _detailOverview = new TextBlock
            {
                FontSize     = 11,
                Foreground   = new SolidColorBrush(ThemeService.SecondaryText),
                TextWrapping = TextWrapping.Wrap,
                MaxHeight    = 60
            };

            detailPanel.Children.Add(_detailTitle);
            detailPanel.Children.Add(_detailYear);
            detailPanel.Children.Add(_detailExtra);
            detailPanel.Children.Add(_detailOverview);
            rightPanel.Children.Add(detailPanel);

            // Cover section label
            var coverLabel = new TextBlock
            {
                Text       = "🖼 Select Cover Art",
                FontSize   = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ThemeService.Accent),
                Margin     = new Thickness(8, 8, 0, 4)
            };
            DockPanel.SetDock(coverLabel, Dock.Top);
            rightPanel.Children.Add(coverLabel);

            // Cover grid (scrollable wrap panel)
            _coverPanel = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin      = new Thickness(4)
            };
            _coverScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility   = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin                        = new Thickness(8, 0, 0, 0),
                Content                       = _coverPanel
            };
            rightPanel.Children.Add(_coverScroll);

            // ── Status text ──────────────────────────────────────────────────
            _statusText = new TextBlock
            {
                FontSize   = 11,
                Foreground = new SolidColorBrush(ThemeService.SecondaryText),
                Margin     = new Thickness(0, 4, 0, 2),
                Text       = "Enter a search term and press Search."
            };
            Grid.SetRow(_statusText, 3);
            root.Children.Add(_statusText);

            // ── Bottom buttons ───────────────────────────────────────────────
            var btnRow = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            Grid.SetRow(btnRow, 4);

            _btnApply = MakeButton("✅ Apply to File", isAccent: true);
            _btnApply.IsEnabled = false;
            _btnApply.Margin    = new Thickness(0, 0, 8, 0);
            _btnApply.Click    += BtnApply_Click;

            var btnClose = MakeButton("Close", isAccent: false);
            btnClose.Click += (_, _) => Close();

            DockPanel.SetDock(_btnApply, Dock.Right);
            DockPanel.SetDock(btnClose, Dock.Right);
            btnRow.Children.Add(btnClose);
            btnRow.Children.Add(_btnApply);

            root.Children.Add(btnRow);

            Content = root;

            // Auto-search if query provided
            if (!string.IsNullOrWhiteSpace(suggestedQuery))
                Loaded += async (_, _) => await RunSearchAsync(suggestedQuery);
        }

        // ── Search ────────────────────────────────────────────────────────────

        private void DoSearch()
        {
            var q = _searchBox.Text.Trim();
            if (string.IsNullOrEmpty(q)) return;
            _ = RunSearchAsync(q);
        }

        private async Task RunSearchAsync(string query)
        {
            SetBusy(true, "Searching...");
            _resultsList.Items.Clear();
            _results.Clear();
            ClearDetail();

            try
            {
                _results = _isMusicFile
                    ? await MusicBrainzService.SearchAsync(query)
                    : await TmdbService.SearchAsync(query);

                foreach (var r in _results)
                {
                    var item = new ListBoxItem
                    {
                        Content    = BuildResultItem(r),
                        Tag        = r,
                        Background = Brushes.Transparent,
                        Foreground = new SolidColorBrush(ThemeService.Foreground)
                    };
                    _resultsList.Items.Add(item);
                }

                SetStatus(_results.Count == 0
                    ? "No results found."
                    : $"{_results.Count} results found. Click one to load details.");
            }
            catch (Exception ex)
            {
                SetStatus($"Search error: {ex.Message}");
            }
            finally { SetBusy(false); }
        }

        private UIElement BuildResultItem(OnlineSearchResult r)
        {
            var panel = new StackPanel { Margin = new Thickness(4, 3, 4, 3) };
            panel.Children.Add(new TextBlock
            {
                Text         = r.Title,
                FontWeight   = FontWeights.SemiBold,
                Foreground   = new SolidColorBrush(ThemeService.Foreground),
                TextWrapping = TextWrapping.Wrap,
                FontSize     = 12
            });
            var sub = _isMusicFile
                ? $"{r.Artist}{(string.IsNullOrEmpty(r.Year) ? "" : " · " + r.Year)}"
                : r.Year;
            if (!string.IsNullOrEmpty(sub))
                panel.Children.Add(new TextBlock
                {
                    Text       = sub,
                    FontSize   = 10,
                    Foreground = new SolidColorBrush(ThemeService.SecondaryText)
                });
            return panel;
        }

        // ── Result selected ───────────────────────────────────────────────────

        private void ResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_resultsList.SelectedItem is ListBoxItem li && li.Tag is OnlineSearchResult r)
                _ = LoadDetailAsync(r);
        }

        private async Task LoadDetailAsync(OnlineSearchResult result)
        {
            SetBusy(true, "Loading details...");
            ClearDetail();

            try
            {
                _fetchedMeta = _isMusicFile
                    ? await MusicBrainzService.FetchDetailsAsync(result.Id)
                    : await TmdbService.FetchDetailsAsync(result.Id);

                // Fill text detail
                _detailTitle.Text = _fetchedMeta.Title;
                _detailYear.Text  = _fetchedMeta.Year;

                if (_isMusicFile)
                {
                    _detailExtra.Text = string.IsNullOrEmpty(_fetchedMeta.Artist)
                        ? "" : $"Artist: {_fetchedMeta.Artist}";
                    if (!string.IsNullOrEmpty(_fetchedMeta.Copyright))
                        _detailExtra.Text += $"  |  {_fetchedMeta.Copyright}";
                }
                else
                {
                    var parts = new List<string>();
                    if (!string.IsNullOrEmpty(_fetchedMeta.Director)) parts.Add($"Dir: {_fetchedMeta.Director}");
                    if (!string.IsNullOrEmpty(_fetchedMeta.Genres))   parts.Add(_fetchedMeta.Genres);
                    _detailExtra.Text = string.Join("  |  ", parts);
                }

                _detailOverview.Text = _fetchedMeta.Overview;

                // Populate covers
                _coverPanel.Children.Clear();
                _selectedCoverUrl = null;

                if (_fetchedMeta.ImageUrls.Count == 0)
                {
                    _coverPanel.Children.Add(new TextBlock
                    {
                        Text       = "No cover art available for this release.",
                        FontSize   = 11,
                        Foreground = new SolidColorBrush(ThemeService.SecondaryText),
                        Margin     = new Thickness(4)
                    });
                }
                else
                {
                    SetStatus($"Loading {_fetchedMeta.ImageUrls.Count} covers...");
                    _ = LoadCoversAsync(_fetchedMeta.ImageUrls);
                }

                _btnApply.IsEnabled = true;
                SetStatus($"Loaded: {_fetchedMeta.Title}. Select a cover (optional) then click Apply.");
            }
            catch (Exception ex)
            {
                SetStatus($"Error loading details: {ex.Message}");
            }
            finally { SetBusy(false); }
        }

        private async Task LoadCoversAsync(List<string> urls)
        {
            foreach (var url in urls)
            {
                var u = url; // capture
                try
                {
                    var bytes = await _httpForThumbs.GetByteArrayAsync(u);
                    await Dispatcher.InvokeAsync(() => AddCoverTile(u, bytes));
                }
                catch { /* skip failed images */ }
            }
        }


        private void AddCoverTile(string url, byte[] bytes)
        {
            BitmapImage bmp;
            try
            {
                bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.StreamSource      = new MemoryStream(bytes);
                bmp.CacheOption       = BitmapCacheOption.OnLoad;
                bmp.DecodePixelHeight = 130;
                bmp.EndInit();
                bmp.Freeze();
            }
            catch { return; }

            var border = new Border
            {
                Width           = 100,
                Height          = 140,
                Margin          = new Thickness(4),
                BorderThickness = new Thickness(2),
                BorderBrush     = new SolidColorBrush(ThemeService.Border),
                CornerRadius    = new CornerRadius(4),
                Cursor          = Cursors.Hand,
                ToolTip         = url,
                Tag             = url
            };

            var img = new Image
            {
                Source  = bmp,
                Stretch = Stretch.UniformToFill,
                Width   = 96,
                Height  = 136
            };
            border.Child = img;

            border.MouseEnter += (_, _) =>
            {
                if ((string)border.Tag != _selectedCoverUrl)
                    border.BorderBrush = new SolidColorBrush(ThemeService.Accent);
            };
            border.MouseLeave += (_, _) =>
            {
                if ((string)border.Tag != _selectedCoverUrl)
                    border.BorderBrush = new SolidColorBrush(ThemeService.Border);
            };
            border.MouseLeftButtonUp += (_, _) => SelectCover(url, border);

            _coverPanel.Children.Add(border);
        }

        private void SelectCover(string url, Border clickedBorder)
        {
            // Reset all borders
            foreach (var child in _coverPanel.Children)
                if (child is Border b)
                    b.BorderBrush = new SolidColorBrush(ThemeService.Border);

            _selectedCoverUrl = url;
            clickedBorder.BorderBrush = new SolidColorBrush(Colors.LimeGreen);
            SetStatus($"Cover selected. Click Apply to apply metadata to file.");
        }

        // ── Apply ─────────────────────────────────────────────────────────────

        private async void BtnApply_Click(object sender, RoutedEventArgs e)
        {
            if (_fetchedMeta == null) return;

            SetBusy(true, "Downloading cover...");

            // Download selected cover
            if (!string.IsNullOrEmpty(_selectedCoverUrl))
            {
                try
                {
                    SelectedCover = _isMusicFile
                        ? await MusicBrainzService.DownloadImageAsync(_selectedCoverUrl)
                        : await TmdbService.DownloadImageAsync(_selectedCoverUrl);

                    SelectedCoverMime = _selectedCoverUrl.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                        ? "image/png" : "image/jpeg";
                }
                catch { SelectedCover = null; }
            }

            SelectedMetadata = _fetchedMeta;
            SetBusy(false);
            DialogResult = true;
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private void ClearDetail()
        {
            _detailTitle.Text    = "";
            _detailYear.Text     = "";
            _detailExtra.Text    = "";
            _detailOverview.Text = "";
            _coverPanel.Children.Clear();
            _btnApply.IsEnabled  = false;
            _fetchedMeta         = null;
            _selectedCoverUrl    = null;
        }

        private void SetBusy(bool busy, string? msg = null)
        {
            _progress.Visibility  = busy ? Visibility.Visible : Visibility.Collapsed;
            _btnSearch.IsEnabled  = !busy;
            if (msg != null) SetStatus(msg);
        }

        private void SetStatus(string msg) => _statusText.Text = msg;

        private Button MakeButton(string text, bool isAccent)
        {
            var btn = new Button
            {
                Content         = text,
                Height          = 30,
                Padding         = new Thickness(12, 0, 12, 0),
                Margin          = new Thickness(4, 0, 0, 0),
                Background      = new SolidColorBrush(isAccent ? ThemeService.Accent : ThemeService.ButtonBg),
                Foreground      = new SolidColorBrush(isAccent ? Colors.White : ThemeService.Foreground),
                BorderBrush     = new SolidColorBrush(ThemeService.Border),
                BorderThickness = new Thickness(1),
                Cursor          = Cursors.Hand,
                FontSize        = 12,

            };
            return btn;
        }


    }
}
