using NebulaSnapDesk.Localization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace NebulaSnapDesk
{
    /// <summary>
    /// Temaya ve seçilen dile uyan ileti kutusu. (MessageBox düğmeleri her zaman Windows'un dilinde görünür.)
    /// </summary>
    internal sealed class MessageDialog : Window
    {
        private MessageBoxResult result = MessageBoxResult.Cancel;

        /// <summary>Tek düğmeli bilgi / uyarı / hata iletisi.</summary>
        public static void Show(Window? owner, string message, string title, MessageBoxImage image) =>
            new MessageDialog(owner, message, title, image,
                (Loc.T("Dialog_OK"), MessageBoxResult.OK)).ShowDialog();

        /// <summary>Kaydet (Yes) / Kaydetme (No) / İptal (Cancel). Esc iptal sayılır.</summary>
        public static MessageBoxResult AskToSave(Window? owner, string message) =>
            Ask(owner, message, "Dialog_Save", "Dialog_DontSave");

        /// <summary>İki seçenek (Yes / No) ve İptal; düğme metinleri kaynak anahtarıyla verilir.</summary>
        public static MessageBoxResult Ask(Window? owner, string message, string yesKey, string noKey)
        {
            var dialog = new MessageDialog(owner, message, BuildInfo.Product, MessageBoxImage.Question,
                (Loc.T(yesKey), MessageBoxResult.Yes),
                (Loc.T(noKey), MessageBoxResult.No),
                (Loc.T("Dialog_Cancel"), MessageBoxResult.Cancel));
            dialog.ShowDialog();
            return dialog.result;
        }

        /// <summary>Geri dönüşü olmayan işlem için onay.</summary>
        public static bool Confirm(Window? owner, string message, string yesKey)
        {
            var dialog = new MessageDialog(owner, message, BuildInfo.Product, MessageBoxImage.Warning,
                (Loc.T(yesKey), MessageBoxResult.Yes),
                (Loc.T("Dialog_Cancel"), MessageBoxResult.Cancel));
            dialog.ShowDialog();
            return dialog.result == MessageBoxResult.Yes;
        }

        internal MessageDialog(Window? owner, string message, string title, MessageBoxImage image,
            params (string Text, MessageBoxResult Result)[] buttons)
        {
            Title = title;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            UseLayoutRounding = true;
            ShowInTaskbar = false;
            FontFamily = new FontFamily("Segoe UI");
            if (owner is { IsVisible: true })
            {
                Owner = owner;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                Topmost = true;
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            var icon = new TextBlock
            {
                Text = image switch
                {
                    MessageBoxImage.Error => "\uEA39",
                    MessageBoxImage.Warning => "\uE7BA",
                    MessageBoxImage.Question => "\uE9CE",
                    _ => "\uE946"
                },
                FontFamily = (FontFamily)FindResource("IconFont"),
                FontSize = 22,
                Margin = new Thickness(0, 2, 14, 0)
            };
            icon.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            DockPanel.SetDock(icon, Dock.Left);

            var body = new StackPanel();
            body.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold });
            body.Children.Add(new TextBlock
            {
                Text = message, FontSize = 13, TextWrapping = TextWrapping.Wrap, MaxWidth = 360, Margin = new Thickness(0, 6, 0, 0)
            });

            var buttonRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0)
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                var (text, value) = buttons[i];
                var button = new Button
                {
                    Content = text,
                    MinWidth = 76,
                    Margin = new Thickness(6, 0, 0, 0),
                    Style = (Style)FindResource("TextButton"),
                    Focusable = true,
                    IsDefault = i == 0,
                    IsCancel = i == buttons.Length - 1
                };
                if (i == 0)
                {
                    button.SetResourceReference(BackgroundProperty, "AccentBrush");
                    button.SetResourceReference(ForegroundProperty, "OnAccentBrush");
                }
                button.Click += (_, _) => { result = value; Close(); };
                buttonRow.Children.Add(button);
            }

            var top = new DockPanel();
            top.Children.Add(icon);
            top.Children.Add(body);
            var content = new StackPanel();
            content.Children.Add(top);
            content.Children.Add(buttonRow);

            var panel = new Border
            {
                Style = (Style)FindResource("FloatingPanel"),
                Padding = new Thickness(20, 16, 16, 14),
                Margin = new Thickness(20),
                MinWidth = 300,
                Child = content
            };
            panel.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                    DragMove();
            };
            Content = panel;
        }
    }
}
