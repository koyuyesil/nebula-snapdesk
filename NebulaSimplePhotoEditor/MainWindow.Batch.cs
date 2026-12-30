using NebulaSimplePhotoEditor.Localization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace NebulaSimplePhotoEditor
{
    /// <summary>
    /// Toplu işlem çubuğu: oran, perspektif ve beyazlatma tüm sekmelere (ya da yalnızca etkin sekmeye) uygulanır.
    /// Ayarlar resme işlenmez, belgenin tarifinde (<see cref="EditRecipe"/>) tutulur; köşeler ve kırpma alanı
    /// sahnede sürüklenerek düzeltilir.
    /// </summary>
    public partial class MainWindow
    {
        private bool batchScopeAll = true;
        private bool previewOn;
        private bool syncingBatchUi;
        private DateTime ratioClosedAt;

        /// <summary>Tüm sekmelere verilen son ayarlar; sonradan açılan dosyalar da bunlarla başlar.</summary>
        private EditRecipe batchDefaults = EditRecipe.Empty;

        // Etkin belgenin uygulanmış hali: yalnızca bir tane saklanır
        private (PixelSource Pixels, EditRecipe Recipe)? renderedKey, renderingKey;
        private BitmapSource? renderedResult;

        private EditRecipe Recipe => document?.Recipe ?? EditRecipe.Empty;
        private bool BatchBarVisible => mode == EditMode.None && document != null && (HasTabs || !Recipe.IsEmpty);

        /// <summary>Sahnede kaynak yerine sonuç mu gösteriliyor? Köşe / kırpma alanı yoksa gösterilecek tutamaç da yoktur, hep sonuç.</summary>
        private bool ShowsResult => mode == EditMode.None && !Recipe.IsEmpty && (previewOn || !Recipe.HasGeometry);

        private bool ReviewingCorners => mode == EditMode.None && Recipe.Perspective && !ShowsResult;
        private bool ReviewingCrop => mode == EditMode.None && !Recipe.Perspective && Recipe.Aspect != Aspect.Free && !ShowsResult;
        private bool QuadVisible => mode == EditMode.Perspective || ReviewingCorners;
        private bool CropVisible => mode == EditMode.Crop || ReviewingCrop;

        private void InitializeBatch() => ratioPopup.Closed += (_, _) => ratioClosedAt = DateTime.UtcNow;

        #region Ayarları uygulama

        /// <summary>Ayar değişikliğini kapsamdaki belgelere uygular; gerekiyorsa önce köşeleri arka planda bulur.</summary>
        private async Task ApplyBatchAsync(Func<EditRecipe, EditRecipe> change)
        {
            if (document == null || isBusy)
                return;
            CancelDrag();
            ImageDocument[] targets = batchScopeAll ? [.. documents] : [document];
            if (batchScopeAll)
                batchDefaults = change(batchDefaults);

            var recipes = new EditRecipe[targets.Length];
            BeginBusy(Loc.F("Busy_Detect", 0, targets.Length), showNow: false);
            try
            {
                int done = 0;
                var progress = new Progress<int>(n => busyText.Text = Loc.F("Busy_Detect", n, targets.Length));
                Task work = Parallel.ForAsync(0, targets.Length, new ParallelOptions { MaxDegreeOfParallelism = 2 }, (i, _) =>
                {
                    recipes[i] = targets[i].WithDetectedCorners(change(targets[i].Recipe));
                    ((IProgress<int>)progress).Report(Interlocked.Increment(ref done));
                    return ValueTask.CompletedTask;
                });
                if (await Task.WhenAny(work, Task.Delay(200)) != work)
                    busyOverlay.Visibility = Visibility.Visible;
                await work;
                for (int i = 0; i < targets.Length; i++)
                    targets[i].SetRecipe(recipes[i]);
            }
            catch (Exception ex)
            {
                MessageDialog.Show(this, Loc.F("Msg_OperationFailed", ex.Message), Loc.T("Msg_Error"), MessageBoxImage.Error);
            }
            finally
            {
                EndBusy();
            }

            RefreshStage(refit: false);
            int toCheck = targets.Count(d => d.NeedsReview);
            if (toCheck > 0)
                ShowToast(Loc.F("Toast_CornersToCheck", toCheck), extraMs: 1500);
        }

        /// <summary>Enter: köşeleri onaylar ve kontrol bekleyen sonraki sekmeye geçer.</summary>
        private void ConfirmCorners()
        {
            if (document == null || isBusy || !Recipe.Perspective)
                return;
            if (Recipe.NeedsReview)
                document.SetRecipe(Recipe with { Confirmed = true });
            int start = documents.IndexOf(document);
            ImageDocument? next = Enumerable.Range(1, documents.Count)
                .Select(i => documents[(start + i) % documents.Count]).FirstOrDefault(d => d.NeedsReview);
            if (next != null)
            {
                Activate(next);
            }
            else
            {
                UpdateUi();
                ShowToast(Loc.T("Toast_CornersChecked"));
            }
        }

        /// <summary>
        /// Bekleyen ayarları resme işler (geri alınabilir). Kırpma, işaretleme gibi tekil araçlar sonucun üstünde
        /// çalışır; yoksa beyazlatma sonradan çizilen vurgulayıcıyı silebilirdi.
        /// </summary>
        private async Task<bool> BakeRecipeAsync()
        {
            if (document == null || isBusy)
                return false;
            if (Recipe.IsEmpty)
                return true;
            CancelDrag();
            EditRecipe recipe = Recipe;
            BitmapSource? ready = renderedKey == (document.Pixels, recipe) ? renderedResult : null;
            await RunBusyAsync(Loc.T("Busy_Render"), src => RecipeRenderer.Render(src, recipe), refit: true, ready);
            return Recipe.IsEmpty;
        }

        /// <summary>Tekil aracı açar; bekleyen ayar varsa önce resme işler.</summary>
        private async Task EnterToolAsync(EditMode tool)
        {
            if (tool == EditMode.Perspective && mode == EditMode.None && Recipe.Perspective)
            {
                if (previewOn)
                    SetPreview(false);
                ShowToast(Loc.T("Toast_CornersOnStage"));
                return;
            }
            if (mode != EditMode.None || await BakeRecipeAsync())
                EnterMode(tool);
        }

        #endregion

        #region Sahne ve önizleme

        /// <summary>Etkin belge için gösterilecek pikseller; sonuç hazır değilse kaynağı döner ve sonucu arka planda hazırlar.</summary>
        private BitmapSource? StageBitmap()
        {
            if (document == null || !ShowsResult)
                return current;
            if (renderedKey == (document.Pixels, document.Recipe))
                return renderedResult;
            _ = RenderPreviewAsync(document);
            return current;
        }

        private void RefreshStage(bool refit)
        {
            BitmapSource? before = Displayed, shown = StageBitmap();
            imageControl.Source = shown;
            if (shown != null && (refit || before == null || SizeDiffers(before, shown)))
                FitWindowToImage(keepCenter: true);
            UpdateUi();
        }

        private async Task RenderPreviewAsync(ImageDocument doc)
        {
            var key = (doc.Pixels, doc.Recipe);
            if (renderingKey == key)
                return;
            renderingKey = key;
            BitmapSource? result = null;
            try
            {
                Task<BitmapSource> work = Task.Run(() => RecipeRenderer.Render(key.Pixels.Get(), key.Recipe));
                if (await Task.WhenAny(work, Task.Delay(200)) != work && renderingKey == key && !isBusy)
                {
                    busyText.Text = Loc.T("Busy_Preview");
                    busyOverlay.Visibility = Visibility.Visible;
                }
                result = await work;
            }
            catch (Exception ex)
            {
                if (renderingKey == key)
                    ShowToast(Loc.F("Msg_OperationFailed", ex.Message));
            }

            if (renderingKey != key)
                return;     // bu sırada ayar ya da sekme değişti
            renderingKey = null;
            if (!isBusy)
                busyOverlay.Visibility = Visibility.Collapsed;
            if (result == null || !ReferenceEquals(document, doc) || (doc.Pixels, doc.Recipe) != key)
                return;
            renderedKey = key;
            renderedResult = result;
            if (ShowsResult)
                RefreshStage(refit: false);
        }

        /// <summary>Belge değişti: süren önizlemeyi yok say, eskisini bellekte tutma.</summary>
        private void ForgetPreview()
        {
            if (renderingKey != null && !isBusy)
                busyOverlay.Visibility = Visibility.Collapsed;
            renderingKey = renderedKey = null;
            renderedResult = null;
        }

        private void SetPreview(bool on)
        {
            previewOn = on;
            foreach (ImageDocument doc in documents)
                doc.View = null;        // kaynak ile sonucun boyutu farklı, eski konum anlamsız
            CancelDrag();
            RefreshStage(refit: true);
        }

        #endregion

        #region Köşe ve kırpma alanını sahnede düzeltme

        /// <summary>Tutamaçları tarife eşitler. Köşe bulunamadıysa çıktıya girecek alanın köşeleri gösterilir.</summary>
        private void SyncReview()
        {
            if (current == null || dragHandle != null || quadDragIndex >= 0)
                return;
            double w = current.PixelWidth, h = current.PixelHeight;
            if (ReviewingCorners)
            {
                SetQuad((Recipe.Corners ?? Quad.From(Recipe.CropFor(w, h))).ToArray());
            }
            else if (ReviewingCrop)
            {
                cropRatioBase = Recipe.RatioFor(w, h);
                cropRatioFlipped = false;
                cropPx = Recipe.CropFor(w, h);
                UpdateCropVisuals();
            }
        }

        private void CommitCorners()
        {
            if (document == null)
                return;
            Point[] corners = ImageProcessor.OrderCorners(quadPx);
            if (ImageProcessor.IsConvexQuad(corners))
                document.SetRecipe(Recipe with { Corners = Quad.From(corners), CornerSource = CornerSource.User });
            else
                ShowToast(Loc.T("Msg_InvalidQuad"));
            RefreshStage(refit: false);
        }

        private void CommitCrop()
        {
            if (document == null)
                return;
            if (cropPx != Recipe.CropFor(document.PixelWidth, document.PixelHeight))
                document.SetRecipe(Recipe with { Crop = cropPx });
            RefreshStage(refit: false);
        }

        /// <summary>Yarım kalan sürüklemeyi bırakır; tutamaçlar tarifteki yerine döner.</summary>
        private void CancelDrag()
        {
            dragHandle = null;
            quadDragIndex = -1;
            if (cropCanvas.IsMouseCaptured)
                cropCanvas.ReleaseMouseCapture();
            if (perspectiveCanvas.IsMouseCaptured)
                perspectiveCanvas.ReleaseMouseCapture();
        }

        #endregion

        #region Çubuk

        private void UpdateBatchUi()
        {
            syncingBatchUi = true;
            batchPanel.Visibility = BatchBarVisible ? Visibility.Visible : Visibility.Collapsed;
            stageInfo.Visibility = batchPanel.Visibility;
            scopePanel.Visibility = HasTabs ? Visibility.Visible : Visibility.Collapsed;
            scopeAll.IsChecked = batchScopeAll;
            scopeThis.IsChecked = !batchScopeAll;
            foreach (RadioButton radio in aspectPanel.Children.OfType<RadioButton>())
                radio.IsChecked = (string)radio.Tag == Recipe.Aspect.ToString();
            foreach (RadioButton radio in orientationPanel.Children.OfType<RadioButton>())
                radio.IsChecked = (string)radio.Tag == Recipe.Orientation.ToString();
            orientationPanel.IsEnabled = Recipe.Aspect is not (Aspect.Free or Aspect.Square);
            ratioText.Text = Recipe.Aspect switch
            {
                Aspect.Free => Loc.T("Crop_Free"),
                Aspect.Square => "1:1",
                Aspect.R4x3 => "4:3",
                Aspect.R3x2 => "3:2",
                Aspect.R16x9 => "16:9",
                _ => "A4"
            } + (Recipe.Scale == 1 ? "" : " · " + Loc.Percent(Recipe.Scale * 100));
            foreach (RadioButton radio in scalePanel.Children.OfType<RadioButton>())
            {
                double scale = ScaleOf(radio);
                radio.Content = Loc.Percent(scale * 100);
                radio.IsChecked = scale == Recipe.Scale;
            }
            batchPerspective.IsChecked = Recipe.Perspective;
            batchWhiten.IsChecked = Recipe.Whiten;
            batchPreview.IsChecked = previewOn;
            batchPreview.IsEnabled = Recipe.HasGeometry;
            saveAllPanel.Visibility = scopePanel.Visibility;
            btnSaveAll.Content = Loc.F("SaveAll_Button", DocumentsToSave().Length);
            if (!BatchBarVisible)
                ratioPopup.IsOpen = false;
            syncingBatchUi = false;
        }

        private void Scope_Checked(object sender, RoutedEventArgs e)
        {
            if (!syncingBatchUi)
                batchScopeAll = ReferenceEquals(sender, scopeAll);
        }

        private void Ratio_Click(object sender, RoutedEventArgs e)
        {
            if ((DateTime.UtcNow - ratioClosedAt).TotalMilliseconds >= 250)
                ratioPopup.IsOpen = true;
        }

        private async void Aspect_Checked(object sender, RoutedEventArgs e)
        {
            if (!syncingBatchUi && sender is RadioButton { Tag: string tag } && Enum.TryParse(tag, out Aspect aspect))
                await ApplyBatchAsync(r => r.WithAspect(aspect, r.Orientation));
        }

        private async void Orientation_Checked(object sender, RoutedEventArgs e)
        {
            if (!syncingBatchUi && sender is RadioButton { Tag: string tag } && Enum.TryParse(tag, out PageOrientation orientation))
                await ApplyBatchAsync(r => r.WithAspect(r.Aspect, orientation));
        }

        private static double ScaleOf(RadioButton radio) =>
            double.Parse((string)radio.Tag, System.Globalization.CultureInfo.InvariantCulture);

        private async void Scale_Checked(object sender, RoutedEventArgs e)
        {
            if (syncingBatchUi || sender is not RadioButton radio)
                return;
            double scale = ScaleOf(radio);
            await ApplyBatchAsync(r => r with { Scale = scale });
        }

        private async void BatchPerspective_Click(object sender, RoutedEventArgs e)
        {
            bool on = batchPerspective.IsChecked == true;
            await ApplyBatchAsync(r => r with { Perspective = on });
        }

        private async void BatchWhiten_Click(object sender, RoutedEventArgs e)
        {
            bool on = batchWhiten.IsChecked == true;
            await ApplyBatchAsync(r => r with { Whiten = on });
        }

        private void BatchPreview_Click(object sender, RoutedEventArgs e) => SetPreview(batchPreview.IsChecked == true);

        #endregion
    }
}
