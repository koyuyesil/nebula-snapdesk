using NebulaSimplePhotoEditor.Localization;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace NebulaSimplePhotoEditor
{
    /// <summary>Dil seçimi ve kodla atanan metinlerin yenilenmesi.</summary>
    public partial class MainWindow
    {
        private void InitializeLanguage()
        {
            Loc.SetLanguage(settings.Language);
            Loc.LanguageChanged += RefreshLanguage;
            Closed += (_, _) => Loc.LanguageChanged -= RefreshLanguage;
            RefreshLanguage();
        }

        private void RefreshLanguage()
        {
            BuildHelp();
            UpdateMaximizeToolTip();
            string[] corners = ["Corner_TopLeft", "Corner_TopRight", "Corner_BottomRight", "Corner_BottomLeft"];
            for (int i = 0; i < corners.Length; i++)
                quadHandles[i].ToolTip = Loc.T(corners[i]);
            foreach (Button button in resizePercentPanel.Children.OfType<Button>())
                button.Content = Loc.Percent(double.Parse((string)button.Tag, CultureInfo.InvariantCulture) * 100);
            tray?.RefreshLanguage();
            SyncSettingsUi();
            UpdateUi();
        }

        private void UpdateMaximizeToolTip() =>
            btnMaximize.ToolTip = Loc.T(isMaximized ? "Tool_Restore" : "Tool_Maximize");

        private void Language_Checked(object sender, RoutedEventArgs e)
        {
            if (syncingSettingsUi || sender is not RadioButton { Tag: string language })
                return;
            settings.Language = Loc.Normalize(language);
            Loc.SetLanguage(settings.Language);
            settings.Save();
        }
    }
}
