using NebulaSnapDesk.Localization;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace NebulaSnapDesk
{
    /// <summary>Hakkında penceresi: ad, sürüm, bağlantılar ve açık kaynak lisansları (düzen: docs/DESIGN.md).</summary>
    internal sealed class AboutDialog : Window
    {
        private const string Repository = "https://github.com/koyuyesil/nebula-snapdesk";

        public AboutDialog(Window owner)
        {
            Owner = owner;
            Title = Loc.T("About_Title");
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            UseLayoutRounding = true;
            FontFamily = new FontFamily("Segoe UI");

            var names = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            names.Children.Add(Text(BuildInfo.Product, 20, FontWeights.SemiBold));
            names.Children.Add(Text($"{BuildInfo.Company} · {BuildInfo.Website}", 12, secondary: true));
            names.Children.Add(Text(BuildInfo.Build, 12, secondary: true));
            var header = new DockPanel { Margin = new Thickness(0, 12, 0, 12) };
            header.Children.Add(new Image { Source = AppIcon.CreateImageSource(96), Width = 48, Height = 48 });
            header.Children.Add(names);

            var links = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-10, 8, 0, 8) };
            links.Children.Add(Link("About_Source", Repository));
            links.Children.Add(Link("About_Report", Repository + "/issues"));
            links.Children.Add(Link("About_Website", "https://" + BuildInfo.Website));

            var close = new Button
            {
                Content = Loc.T("Dialog_Close"), MinWidth = 96, IsCancel = true, IsDefault = true, Focusable = true,
                HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0), Style = (Style)FindResource("TextButton")
            };
            close.SetResourceReference(BackgroundProperty, "AccentBrush");
            close.SetResourceReference(ForegroundProperty, "OnAccentBrush");
            close.Click += (_, _) => Close();

            var content = new StackPanel();
            content.Children.Add(Text(Title, 14, FontWeights.SemiBold));
            content.Children.Add(header);
            content.Children.Add(Text(Loc.T("About_Description"), 13));
            content.Children.Add(links);
            content.Children.Add(Text(Loc.T("About_Licenses"), 13, FontWeights.SemiBold));
            content.Children.Add(License(".NET · MIT", "About_DotNet", "DotNet.txt"));
            content.Children.Add(close);

            var panel = new Border
            {
                Style = (Style)FindResource("FloatingPanel"), Padding = new Thickness(24, 20, 24, 18), Margin = new Thickness(20), Width = 460, Child = content
            };
            panel.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                    DragMove();
            };
            Content = panel;
        }

        private static TextBlock Text(string text, double size, FontWeight? weight = null, bool secondary = false)
        {
            var block = new TextBlock { Text = text, FontSize = size, FontWeight = weight ?? FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
            block.SetResourceReference(TextBlock.ForegroundProperty, secondary ? "ChromeSecondary" : "ChromeForeground");
            return block;
        }

        private Button Link(string key, string address)
        {
            var button = new Button { Content = Loc.T(key), Style = (Style)FindResource("TextButton"), Focusable = true, ToolTip = address };
            button.Click += (_, _) => Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
            return button;
        }

        /// <summary>Lisans metni yalnızca satır açılınca okunur.</summary>
        private StackPanel License(string name, string purposeKey, string file)
        {
            var text = Text("", 12, secondary: true);
            var scroll = new ScrollViewer { Content = text, MaxHeight = 200, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(10, 4, 0, 0), Visibility = Visibility.Collapsed };
            var row = new Button { Content = $"{name}  ·  {Loc.T(purposeKey)}", Style = (Style)FindResource("MenuButton"), Focusable = true, Margin = new Thickness(-10, 4, 0, 0) };
            row.Click += (_, _) =>
            {
                if (text.Text.Length == 0)
                {
                    using Stream stream = Application.GetResourceStream(new Uri("licenses/" + file, UriKind.Relative)).Stream;
                    using var reader = new StreamReader(stream);
                    text.Text = reader.ReadToEnd();
                }
                scroll.Visibility = scroll.IsVisible ? Visibility.Collapsed : Visibility.Visible;
            };
            return new StackPanel { Children = { row, scroll } };
        }
    }
}
