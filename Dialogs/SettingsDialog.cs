using MediaInfo.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MediaInfo.Dialogs
{
    public class SettingsDialog : Window
    {
        private readonly TextBox _tmdbKeyBox;

        public SettingsDialog()
        {
            Title  = "Settings / Impostazioni";
            Width  = 480;
            Height = 240;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;

            // Apply current theme brushes
            Background = new SolidColorBrush(ThemeService.Background);
            Foreground = new SolidColorBrush(ThemeService.Foreground);

            var panel = new StackPanel { Margin = new Thickness(20) };

            // ── TMDb ─────────────────────────────────────────────────────────
            panel.Children.Add(new TextBlock
            {
                Text       = "TMDb API Key",
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ThemeService.Accent),
                Margin     = new Thickness(0, 0, 0, 4)
            });

            panel.Children.Add(new TextBlock
            {
                Text       = "Get a free key at: https://www.themoviedb.org/settings/api",
                FontSize   = 11,
                Foreground = new SolidColorBrush(ThemeService.SecondaryText),
                Margin     = new Thickness(0, 0, 0, 6)
            });

            _tmdbKeyBox = new TextBox
            {
                Text             = SettingsService.Current.TmdbApiKey,
                Background       = new SolidColorBrush(ThemeService.Surface),
                Foreground       = new SolidColorBrush(ThemeService.Foreground),
                BorderBrush      = new SolidColorBrush(ThemeService.Border),
                BorderThickness  = new Thickness(1),
                Padding          = new Thickness(6, 4, 6, 4),
                FontSize         = 12,
                Margin           = new Thickness(0, 0, 0, 16)
            };
            panel.Children.Add(_tmdbKeyBox);

            // ── Buttons ───────────────────────────────────────────────────────
            var btnPanel = new StackPanel
            {
                Orientation         = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var btnOk = MakeButton("OK", true);
            btnOk.Click += (_, _) =>
            {
                SettingsService.Current.TmdbApiKey = _tmdbKeyBox.Text.Trim();
                SettingsService.Save();
                DialogResult = true;
            };

            var btnCancel = MakeButton("Cancel", false);
            btnCancel.Click += (_, _) => DialogResult = false;

            btnPanel.Children.Add(btnOk);
            btnPanel.Children.Add(btnCancel);
            panel.Children.Add(btnPanel);

            Content = panel;
        }

        private Button MakeButton(string text, bool isDefault)
        {
            var btn = new Button
            {
                Content          = text,
                Width            = 80,
                Height           = 28,
                Margin           = new Thickness(6, 0, 0, 0),
                Background       = new SolidColorBrush(ThemeService.ButtonBg),
                Foreground       = new SolidColorBrush(ThemeService.Foreground),
                BorderBrush      = new SolidColorBrush(ThemeService.Border),
                BorderThickness  = new Thickness(1),
                IsDefault        = isDefault
            };
            return btn;
        }
    }
}
