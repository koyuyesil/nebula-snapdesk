using NebulaSnapDesk.Localization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NebulaSnapDesk
{
    /// <summary>
    /// Sistem, Açık ve Koyu arasında kayan düğme (docs/DESIGN.md). Yalnız simgeli hâlinde başparmak
    /// 24x24 piksellik tam daire olur.
    /// </summary>
    internal sealed class ThemeSwitch : Border
    {
        private const double Frame = 8; // iki yandaki kenarlık (1) ve boşluk (3)
        private static readonly string[] Glyphs = ["\uE770", "\uE706", "\uE708"]; // sıra AppTheme ile aynıdır
        private static readonly string[] Names = ["Settings_ThemeSystem", "Settings_ThemeLight", "Settings_ThemeDark"];

        private readonly TextBlock[] icons = new TextBlock[3];
        private readonly TextBlock[] labels = new TextBlock[3];
        private readonly RadioButton[] options = new RadioButton[3];
        private readonly TranslateTransform offset = new();
        private readonly Border thumb;
        private AppTheme value;
        private bool loading;

        /// <summary>Kullanıcı seçimi değiştirdi.</summary>
        public event Action<AppTheme>? Selected;

        public ThemeSwitch() : this(false) { }

        /// <param name="showLabels">Simgenin yanında yazı da göster (tepsi menüsü); klavyeyle de seçilebilir.</param>
        public ThemeSwitch(bool showLabels)
        {
            Height = showLabels ? 40 : 32;
            if (!showLabels)
                Width = 3 * (Height - Frame) + Frame;
            // Tepsi menüsünde köşeler kart (7) ve satırlarla (6) aynıdır; pencerede tam yuvarlaktır.
            CornerRadius = new CornerRadius(showLabels ? 7 : Height / 2);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(3);
            SetResourceReference(BackgroundProperty, "InputBackground");
            SetResourceReference(BorderBrushProperty, "ChromeBorder");

            var grid = new Grid();
            for (int i = 0; i < 3; i++)
                grid.ColumnDefinitions.Add(new ColumnDefinition());
            thumb = new Border { CornerRadius = new CornerRadius(showLabels ? 6 : (Height - Frame) / 2), RenderTransform = offset };
            thumb.SetResourceReference(BackgroundProperty, "AccentBrush");
            grid.Children.Add(thumb);

            var template = new ControlTemplate(typeof(RadioButton));
            var root = new FrameworkElementFactory(typeof(Border));
            root.SetValue(BackgroundProperty, Brushes.Transparent);
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            root.AppendChild(presenter);
            template.VisualTree = root;

            string group = Guid.NewGuid().ToString(); // pencere ve tepsi birbirinin seçimini bozmasın
            for (int i = 0; i < 3; i++)
            {
                var theme = (AppTheme)i;
                icons[i] = new TextBlock { Text = Glyphs[i], FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
                icons[i].SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
                labels[i] = new TextBlock { FontSize = 12, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                    Visibility = showLabels ? Visibility.Visible : Visibility.Collapsed };
                var content = new StackPanel { Orientation = Orientation.Horizontal, Children = { icons[i], labels[i] } };
                options[i] = new RadioButton { Template = template, Content = content, GroupName = group, Focusable = showLabels, Cursor = Cursors.Hand };
                options[i].Checked += (_, _) => Choose(theme);
                Grid.SetColumn(options[i], i);
                grid.Children.Add(options[i]);
            }
            Child = grid;
            thumb.SizeChanged += (_, _) => Place(false);
            Loaded += (_, _) => { Loc.LanguageChanged += Translate; Translate(); };
            Unloaded += (_, _) => Loc.LanguageChanged -= Translate;
            Translate();
            Show(AppTheme.System);
        }

        /// <summary>Selected olayını tetiklemeden gösterir.</summary>
        public void Show(AppTheme theme)
        {
            loading = true;
            options[(int)theme].IsChecked = true;
            Choose(theme);
            loading = false;
        }

        private void Translate()
        {
            for (int i = 0; i < 3; i++)
            {
                string name = labels[i].Text = Loc.T(Names[i]);
                AutomationProperties.SetName(options[i], $"{Loc.T("Settings_Theme")}: {name}");
                options[i].ToolTip = i == 0 ? $"{name}: {Loc.T("Settings_ThemeSystemTip")}" : name;
            }
        }

        private void Choose(AppTheme theme)
        {
            bool changed = value != theme;
            value = theme;
            for (int i = 0; i < 3; i++)
                options[i].SetResourceReference(Control.ForegroundProperty, i == (int)theme ? "OnAccentBrush" : "ChromeForeground");
            Place(changed && !loading);
            if (changed && !loading)
                Selected?.Invoke(theme);
        }

        private void Place(bool animate)
        {
            double to = thumb.ActualWidth * (int)value;
            if (animate && SystemParameters.ClientAreaAnimation)
                offset.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(180))
                    { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            else
            {
                offset.BeginAnimation(TranslateTransform.XProperty, null);
                offset.X = to;
            }
        }
    }
}
