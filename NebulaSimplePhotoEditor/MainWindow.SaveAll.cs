using NebulaSimplePhotoEditor.Localization;
using System.IO;
using System.Windows;

namespace NebulaSimplePhotoEditor
{
    /// <summary>Tümünü kaydet: seçenekler, köşe kontrolü uyarısı, ilerleme ve özet.</summary>
    public partial class MainWindow
    {
        private CancellationTokenSource? busyCancel;

        /// <summary>Kaydedilecek belgeler: değişmiş olanlar; hiçbiri değişmemişse (ör. başka klasöre kopya) hepsi.</summary>
        private ImageDocument[] DocumentsToSave()
        {
            ImageDocument[] dirty = documents.Where(d => d.IsDirty).ToArray();
            return dirty.Length > 0 ? dirty : [.. documents];
        }

        private async Task SaveAllAsync()
        {
            if (isBusy || document == null)
                return;
            if (!HasTabs)
            {
                SaveAs();
                return;
            }
            LeaveMode();
            CancelDrag();

            ImageDocument[] targets = DocumentsToSave();
            int toCheck = targets.Count(d => d.NeedsReview);
            if (toCheck > 0)
            {
                switch (MessageDialog.Ask(this, Loc.F("Msg_CornersUnchecked", toCheck), "Dialog_Check", "Dialog_SaveAnyway"))
                {
                    case MessageBoxResult.Cancel:
                        return;
                    case MessageBoxResult.Yes:
                        if (previewOn)
                            SetPreview(false);
                        Activate(targets.First(d => d.NeedsReview));
                        return;
                }
            }

            string? folder = Directory.Exists(settings.SaveAllFolder) ? settings.SaveAllFolder : null;
            var initial = new SaveAllOptions(folder, settings.SaveAllSuffix ?? Loc.T("File_EditedSuffix"), settings.SaveAllFormat);
            var dialog = new SaveAllDialog(targets.Length, initial, o => BatchSaver.Plan(targets, o, documents)) { Owner = this };
            if (dialog.ShowDialog() != true)
                return;

            SaveAllOptions options = dialog.Options;
            settings.SaveAllFolder = options.Folder;
            settings.SaveAllSuffix = options.Suffix == Loc.T("File_EditedSuffix") ? null : options.Suffix;    // varsayılan, dili izlesin
            settings.SaveAllFormat = options.Format;
            settings.Save();
            await SaveAllAsync(targets, options);
        }

        private async Task SaveAllAsync(ImageDocument[] targets, SaveAllOptions options)
        {
            List<SaveJob> jobs = BatchSaver.Plan(targets, options, documents);
            int replaced = jobs.Count(j => j.ReplacesOriginal);
            if (replaced > 0 && !MessageDialog.Confirm(this, Loc.F("Msg_ConfirmOverwrite", replaced), "Dialog_Overwrite"))
                return;

            using var cancel = new CancellationTokenSource();
            SaveSummary summary;
            BeginBusy(Loc.F("Busy_SaveAll", 0, jobs.Count));
            busyCancel = cancel;
            busyCancelButton.Visibility = Visibility.Visible;
            busyCancelButton.IsEnabled = true;
            busyProgress.IsIndeterminate = false;
            busyProgress.Maximum = jobs.Count;
            busyProgress.Value = 0;
            try
            {
                var progress = new Progress<int>(n =>
                {
                    busyProgress.Value = Math.Max(busyProgress.Value, n);
                    if (!cancel.IsCancellationRequested)
                        busyText.Text = Loc.F("Busy_SaveAll", busyProgress.Value, jobs.Count);
                });
                summary = await Task.Run(() => BatchSaver.RunAsync(jobs, progress, cancel.Token));
                foreach (SaveJob job in summary.Saved)
                    job.Document.MarkExported(job.Path, options, job.ReplacesOriginal);
            }
            finally
            {
                busyCancel = null;
                busyCancelButton.Visibility = Visibility.Collapsed;
                busyProgress.IsIndeterminate = true;
                EndBusy();
                PixelCache.Collect();
            }

            if (summary.Failed.Count > 0)
            {
                const int maxListed = 8;
                string list = string.Join("\n", summary.Failed.Take(maxListed).Select(f => $"{Path.GetFileName(f.Job.Path)}: {f.Error}"))
                    + (summary.Failed.Count > maxListed ? "\n…" : "");
                MessageDialog.Show(this, Loc.F("Msg_SaveAllFailed", summary.Saved.Count, jobs.Count, list), Loc.T("SaveAll_Title"), MessageBoxImage.Warning);
            }
            else
            {
                ShowToast(Loc.F(summary.Cancelled ? "Toast_SaveAllCancelled" : "Toast_SaveAllDone", summary.Saved.Count, jobs.Count), extraMs: 1000);
            }
        }

        private void CancelBusy()
        {
            if (busyCancel is not { IsCancellationRequested: false } cancel)
                return;
            cancel.Cancel();
            busyCancelButton.IsEnabled = false;
            busyText.Text = Loc.T("Busy_Cancelling");
        }

        private async void SaveAll_Click(object sender, RoutedEventArgs e) => await SaveAllAsync();
        private void BusyCancel_Click(object sender, RoutedEventArgs e) => CancelBusy();
    }
}
