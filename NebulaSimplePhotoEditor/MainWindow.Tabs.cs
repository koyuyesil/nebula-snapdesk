using NebulaSimplePhotoEditor.Localization;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NebulaSimplePhotoEditor
{
    /// <summary>
    /// Açık belgeler ve sekme şeridi. Şerit yalnızca iki veya daha çok resim açıkken görünür; bu sırada pencere
    /// boyutu sabit kalır (yoksa sekme değiştikçe pencere sıçrar, sekmeler imlecin altından kaçar).
    /// </summary>
    public partial class MainWindow
    {
        private const double TabStripHeight = 44;
        private const double MinTabbedStageWidth = 640;
        private const double MinTabbedStageHeight = 400;

        private readonly ObservableCollection<ImageDocument> documents = [];
        private Size tabbedStage;               // birden çok sekmede sabit sahne boyutu
        private DateTime tabListClosedAt;

        private bool HasTabs => documents.Count >= 2;

        /// <summary>Sahnenin üstünde kalan şeritlerin toplam yüksekliği.</summary>
        private double TopInset => TopBarHeight + (HasTabs ? TabStripHeight : 0);

        private void InitializeTabs()
        {
            tabItems.ItemsSource = documents;
            tabListItems.ItemsSource = documents;
            tabListPopup.Closed += (_, _) => tabListClosedAt = DateTime.UtcNow;
        }

        #region Açma

        /// <summary>Dosyaları yeni sekmelerde açar; zaten açık olanların sekmesine geçer. Açılamayanlar sonda bildirilir.</summary>
        private async Task OpenFilesAsync(IEnumerable<string> paths)
        {
            if (isBusy)
                return;
            string[] files = paths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            ImageDocument? alreadyOpen = documents.FirstOrDefault(d => files.Contains(d.FilePath, StringComparer.OrdinalIgnoreCase));
            files = files.Where(f => !documents.Any(d => string.Equals(d.FilePath, f, StringComparison.OrdinalIgnoreCase))).ToArray();

            var opened = new List<ImageDocument>();
            var failed = new List<string>();
            if (files.Length > 0)
            {
                LeaveMode();
                BeginBusy("");
                EditRecipe defaults = HasTabs ? batchDefaults : EditRecipe.Empty;
                try
                {
                    for (int i = 0; i < files.Length; i++)
                    {
                        string file = files[i];
                        busyText.Text = Loc.F("Busy_Open", i + 1, files.Length);
                        try
                        {
                            opened.Add(await Task.Run(() =>
                            {
                                ImageDocument doc = ImageDocument.Open(file);
                                _ = doc.Thumbnail;      // küçük resmi de arka planda hazırla
                                if (!defaults.IsEmpty)
                                    doc.SetRecipe(doc.WithDetectedCorners(defaults));   // sekmelere verilmiş ortak ayarlar
                                return doc;
                            }));
                        }
                        catch (Exception ex)
                        {
                            failed.Add($"{Path.GetFileName(file)}: {ex.Message}");
                        }
                    }
                }
                finally
                {
                    EndBusy();
                }
            }

            if (opened.Count > 0)
                AddDocuments(opened);
            else if (alreadyOpen != null)
                Activate(alreadyOpen);

            if (failed.Count > 0)
            {
                const int maxListed = 8;
                string list = string.Join("\n", failed.Take(maxListed)) + (failed.Count > maxListed ? "\n…" : "");
                MessageDialog.Show(this, Loc.F("Msg_LoadFailed", list), Loc.T("Msg_Error"), MessageBoxImage.Error);
            }
        }

        /// <summary>Belgeleri sona ekler ve ilkini etkinleştirir.</summary>
        private void AddDocuments(IReadOnlyList<ImageDocument> added)
        {
            bool first = documents.Count == 0;
            LeaveMode();
            RememberView();
            foreach (ImageDocument doc in added)
                documents.Add(doc);
            UpdateTabLayout();
            ShowDocument(added[0], keepCenter: !first);
        }

        #endregion

        #region Sekme değiştirme

        private void Activate(ImageDocument doc)
        {
            if (isBusy || ReferenceEquals(doc, document))
                return;
            LeaveMode();
            RememberView();
            ShowDocument(doc, keepCenter: true);
        }

        private void ShowDocument(ImageDocument doc, bool keepCenter)
        {
            StopZoomAnimation();
            CancelDrag();
            ForgetPreview();
            document = doc;
            foreach (ImageDocument d in documents)
                d.IsActive = ReferenceEquals(d, doc);
            imageControl.Source = StageBitmap();
            LoadFolderIfNeeded();

            FitWindowToImage(keepCenter);
            if (HasTabs && doc.View is var (savedZoom, savedOffset))
            {
                zoom = targetZoom = savedZoom;
                viewOffset = savedOffset;
                ApplyView();
            }
            UpdateUi();
            PreloadNeighbours();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
                (tabItems.ItemContainerGenerator.ContainerFromItem(doc) as FrameworkElement)?.BringIntoView());
        }

        /// <summary>Bellekten bırakılmış komşu sekmeleri arka planda açar; sekme değiştirmek beklemesin.</summary>
        private void PreloadNeighbours()
        {
            if (!HasTabs || document == null)
                return;
            int index = documents.IndexOf(document), count = documents.Count;
            PixelSource[] neighbours = [documents[(index + 1) % count].Pixels, documents[(index + count - 1) % count].Pixels];
            if (document.Pixels.Bytes + neighbours.Sum(p => p.Bytes) > PixelCache.Budget)
                return;     // çok büyük resimler: birbirlerini bellekten atarlardı
            Task.Run(() =>
            {
                foreach (PixelSource pixels in neighbours)
                {
                    try
                    {
                        pixels.Get();
                    }
                    catch (Exception)
                    {
                        // Yalnızca ön hazırlık; hata, sekme açılınca görünür.
                    }
                }
            });
        }

        private void NextTab(int direction)
        {
            if (HasTabs && document != null)
                Activate(documents[(documents.IndexOf(document) + direction + documents.Count) % documents.Count]);
        }

        /// <summary>Açık düzenleme modundan çıkar; çizilmiş işaretler kaybolmasın diye önce resme işlenir (geri alınabilir).</summary>
        private void LeaveMode()
        {
            CancelDrag();
            if (mode == EditMode.Markup)
                ApplyMarkup();
            ExitMode();
        }

        /// <summary>Sekmeye dönünce aynı yer görünsün; sığdırılmış görünüm saklanmaz, yeniden sığdırılır.</summary>
        private void RememberView()
        {
            if (document == null)
                return;
            double current = zoomAnimating ? targetZoom : zoom;
            document.View = Math.Abs(current - FitZoom()) < 0.001 ? null : (current, viewOffset);
        }

        /// <summary>Klasörde gezinme yalnızca tek resim açıkken kullanılır.</summary>
        private void LoadFolderIfNeeded()
        {
            if (HasTabs || document is not { FilePath: not null, FolderFiles.Count: 0 })
                return;
            try
            {
                document.LoadFolder();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Klasör okunamıyorsa yalnızca gezinme kapalı kalır.
            }
        }

        #endregion

        #region Kapatma

        /// <summary>Sekmeyi kapatır; kaydedilmemiş değişiklik varsa sorar. Son resim kapanınca boş ekrana dönülür.</summary>
        private void CloseDocument(ImageDocument doc)
        {
            if (isBusy)
                return;
            if (ReferenceEquals(doc, document))
                LeaveMode();
            if (!ConfirmClose(doc))
                return;

            int index = documents.IndexOf(doc);
            bool wasActive = ReferenceEquals(doc, document);
            if (!wasActive)
                LeaveMode();
            documents.Remove(doc);
            UpdateTabLayout();
            if (documents.Count == 0)
                ShowPlaceholder();
            else if (wasActive)
                ShowDocument(documents[Math.Min(index, documents.Count - 1)], keepCenter: true);
            else if (!HasTabs)
                ShowDocument(documents[0], keepCenter: true);     // şerit kalktı: pencere yeniden resme uyar
            else
                UpdateUi();
        }

        /// <summary>Tüm resimleri kapatıp boş ekrana döner; kaydedilmemiş değişiklik varsa önce sorar.</summary>
        private void CloseAllDocuments()
        {
            if (isBusy || document == null || !ConfirmCloseAll())
                return;
            tabListPopup.IsOpen = false;
            documents.Clear();
            UpdateTabLayout();
            ShowPlaceholder();
        }

        private void CloseAll_Click(object sender, RoutedEventArgs e) => CloseAllDocuments();

        private void CloseImage_Click(object sender, RoutedEventArgs e)
        {
            if (document != null)
                CloseDocument(document);
        }

        /// <summary>Belge kaydedilmemişse gösterip sorar. Devam edilebilirse true döner.</summary>
        private bool ConfirmClose(ImageDocument doc)
        {
            if (!doc.IsDirty)
                return true;
            Activate(doc);      // sorulan resim görünsün
            return MessageDialog.AskToSave(this, Loc.F("Msg_Unsaved", doc.DisplayName)) switch
            {
                MessageBoxResult.Yes => SaveAs(),
                MessageBoxResult.No => true,
                _ => false
            };
        }

        /// <summary>Uygulamadan çıkarken: birden çok kaydedilmemiş resim varsa önce topluca sorar.</summary>
        private bool ConfirmCloseAll()
        {
            LeaveMode();
            ImageDocument[] dirty = documents.Where(d => d.IsDirty).ToArray();
            if (dirty.Length > 1)
            {
                switch (MessageDialog.Ask(this, Loc.F("Msg_UnsavedMany", dirty.Length), "Dialog_Review", "Dialog_DiscardAll"))
                {
                    case MessageBoxResult.No: return true;
                    case MessageBoxResult.Cancel: return false;
                }
            }
            return dirty.All(ConfirmClose);
        }

        #endregion

        #region Yerleşim ve olaylar

        /// <summary>Şeridi gösterir / gizler ve sabit sahne boyutunu belirler. Sahne büyür ama sekme değişince küçülmez.</summary>
        private void UpdateTabLayout()
        {
            tabRow.Height = new GridLength(HasTabs ? TabStripHeight : 0);
            tabStrip.Visibility = HasTabs ? Visibility.Visible : Visibility.Collapsed;
            if (!HasTabs)
            {
                tabbedStage = default;
                batchDefaults = EditRecipe.Empty;
                tabListPopup.IsOpen = false;
                return;
            }

            Size max = MaxStageSize;
            double w = Math.Max(tabbedStage.Width, MinTabbedStageWidth), h = Math.Max(tabbedStage.Height, MinTabbedStageHeight);
            foreach (ImageDocument doc in documents)
            {
                double fit = Math.Min(1, Math.Min(max.Width / doc.PixelWidth, max.Height / doc.PixelHeight));
                w = Math.Max(w, doc.PixelWidth * fit);
                h = Math.Max(h, doc.PixelHeight * fit);
            }
            tabbedStage = new Size(Math.Round(Math.Min(w, max.Width)), Math.Round(Math.Min(h, max.Height)));
        }

        private void Tab_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { DataContext: ImageDocument doc })
            {
                tabListPopup.IsOpen = false;
                Activate(doc);
            }
        }

        private void TabClose_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;       // sekmenin kendi tıklaması çalışmasın
            if (sender is FrameworkElement { DataContext: ImageDocument doc })
            {
                tabListPopup.IsOpen = false;
                CloseDocument(doc);
            }
        }

        private void Tab_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Middle || sender is not FrameworkElement { DataContext: ImageDocument doc })
                return;
            e.Handled = true;
            tabListPopup.IsOpen = false;
            CloseDocument(doc);
        }

        private void TabScroll_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            tabScroll.ScrollToHorizontalOffset(tabScroll.HorizontalOffset - e.Delta * 0.6);
            e.Handled = true;       // tekerlek resmi yakınlaştırmasın
        }

        private void TabList_Click(object sender, RoutedEventArgs e)
        {
            if ((DateTime.UtcNow - tabListClosedAt).TotalMilliseconds >= 250)
                tabListPopup.IsOpen = true;
        }

        #endregion
    }
}
