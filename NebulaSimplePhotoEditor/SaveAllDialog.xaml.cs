using Microsoft.Win32;
using NebulaSimplePhotoEditor.Localization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NebulaSimplePhotoEditor
{
    /// <summary>Tümünü kaydet seçenekleri: konum, ad eki, biçim ve üzerine yazma.</summary>
    public partial class SaveAllDialog : Window
    {
        private readonly Func<SaveAllOptions, IReadOnlyList<SaveJob>> plan;
        private readonly bool ready;
        private string? folder;

        /// <param name="plan">Seçeneklere göre yazılacak dosyaları verir (örnek ad göstermek için).</param>
        internal SaveAllDialog(int count, SaveAllOptions initial, Func<SaveAllOptions, IReadOnlyList<SaveJob>> plan)
        {
            InitializeComponent();
            this.plan = plan;
            titleText.Text = Loc.F("SaveAll_Heading", count);
            folder = initial.Folder;
            suffixBox.Text = initial.Suffix;
            (folder == null ? sameFolder : otherFolder).IsChecked = true;
            foreach (RadioButton radio in formatPanel.Children.OfType<RadioButton>())
                radio.IsChecked = (string)radio.Tag == initial.Format.ToString();
            ready = true;
            Refresh();
        }

        internal SaveAllOptions Options => new(
            sameFolder.IsChecked == true ? null : folder,
            BatchSaver.CleanName(suffixBox.Text.TrimEnd()),
            Enum.Parse<SaveFormat>((string)formatPanel.Children.OfType<RadioButton>().First(r => r.IsChecked == true).Tag),
            overwriteToggle.IsChecked == true);

        private void Refresh()
        {
            if (!ready)
                return;
            SaveAllOptions options = Options;
            newFileOptions.IsEnabled = !options.Overwrite;
            newFileOptions.Opacity = options.Overwrite ? 0.4 : 1;
            folderText.Text = options.Folder ?? "";
            folderText.Visibility = options.Folder == null ? Visibility.Collapsed : Visibility.Visible;

            IReadOnlyList<SaveJob> jobs = plan(options);
            int keptOriginals = options.Overwrite ? jobs.Count(j => !j.ReplacesOriginal) : 0;
            exampleText.Text = !options.Overwrite ? Loc.F("SaveAll_Example", Path.GetFileName(jobs[0].Path))
                : keptOriginals == 0 ? Loc.T("SaveAll_OverwriteNote")
                : Loc.T("SaveAll_OverwriteNote") + "\n" + Loc.F("SaveAll_OverwriteKept", keptOriginals);
        }

        private void Option_Changed(object sender, RoutedEventArgs e) => Refresh();

        private void ChooseFolder_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFolderDialog { InitialDirectory = folder ?? "" };
            if (dialog.ShowDialog(this) == true)
                folder = dialog.FolderName;
            else if (folder == null)
                sameFolder.IsChecked = true;
            Refresh();
        }

        private void Save_Click(object sender, RoutedEventArgs e) => DialogResult = true;

        private void Panel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        }
    }
}
