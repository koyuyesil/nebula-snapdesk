using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NebulaSimplePhotoEditor
{
    /// <summary>
    /// Açık bir resim: pikseller, dosya bilgisi, geri alma geçmişi ve klasördeki komşuları.
    /// Arayüzden bağımsızdır; pencere yalnızca etkin belgeyi gösterir.
    /// </summary>
    internal sealed class ImageDocument : INotifyPropertyChanged
    {
        public const int MaxHistory = 30;

        /// <summary>Geri alınabilen durum: pikseller ve henüz işlenmemiş ayarlar.</summary>
        private readonly record struct State(BitmapSource Pixels, EditRecipe Recipe);

        private readonly List<State> undoHistory = [];
        private readonly List<State> redoHistory = [];
        private State state;
        private State? saved;
        private (BitmapSource Pixels, Quad? Corners, bool Certain)? detection;
        private BitmapSource? thumbnail, thumbnailSource;

        public event PropertyChangedEventHandler? PropertyChanged;

        private ImageDocument(BitmapSource bitmap) => state = new(bitmap, EditRecipe.Empty);

        /// <summary>Dosyadan açılan, henüz değiştirilmemiş resim.</summary>
        public static ImageDocument FromFile(BitmapSource bitmap, string path) =>
            new(bitmap) { saved = new(bitmap, EditRecipe.Empty), FilePath = path };

        /// <summary>Henüz dosyası olmayan resim (ekran alıntısı, panodan yapıştırma); kaydedilmemiş sayılır.</summary>
        public static ImageDocument Untitled(BitmapSource bitmap, string name) =>
            new(bitmap) { UntitledName = name };

        /// <summary>Ayarlar (<see cref="Recipe"/>) uygulanmamış pikseller.</summary>
        public BitmapSource Current => state.Pixels;
        public EditRecipe Recipe => state.Recipe;
        public bool NeedsReview => Recipe.NeedsReview;

        public string? FilePath { get; private set; }
        public string? UntitledName { get; private set; }
        public string DisplayName => FilePath != null ? Path.GetFileName(FilePath) : UntitledName ?? "";

        /// <summary>Sekmenin ipucu: tam yol, dosyası yoksa ad.</summary>
        public string TabToolTip => FilePath ?? DisplayName;

        public bool IsDirty => saved is not { } s || !ReferenceEquals(s.Pixels, Current) ||
            (s.Recipe != Recipe && !(s.Recipe.IsEmpty && Recipe.IsEmpty));
        public bool CanUndo => undoHistory.Count > 0;
        public bool CanRedo => redoHistory.Count > 0;

        /// <summary>Sekmede seçili görünen belge.</summary>
        public bool IsActive
        {
            get;
            set
            {
                if (field == value)
                    return;
                field = value;
                PropertyChanged?.Invoke(this, new(nameof(IsActive)));
            }
        }

        /// <summary>Sekmeden ayrılırken görünen yer; null: resmi sığdır.</summary>
        public (double Zoom, Point Offset)? View { get; set; }

        /// <summary>Sekmedeki küçük resim; pikseller değişince yeniden üretilir.</summary>
        public BitmapSource Thumbnail
        {
            get
            {
                if (thumbnail == null || !ReferenceEquals(thumbnailSource, Current))
                {
                    const double size = 64;
                    double scale = Math.Min(1, size / Math.Max(Current.PixelWidth, Current.PixelHeight));
                    // CachedBitmap pikselleri kopyalar: küçük resim, tam boyutlu kaynağı bellekte tutmaz
                    var copy = new CachedBitmap(new TransformedBitmap(Current, new ScaleTransform(scale, scale)),
                        BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    copy.Freeze();
                    thumbnail = copy;
                    thumbnailSource = Current;
                }
                return thumbnail;
            }
        }

        /// <summary>Klasördeki resimler (sol/sağ ok ile gezinme) ve bu resmin sırası (-1: listede yok).</summary>
        public IReadOnlyList<string> FolderFiles { get; private set; } = [];
        public int FolderIndex { get; private set; } = -1;

        /// <summary>Yeni pikseller. Ayarlar resme işlendiyse <paramref name="recipe"/> boş kalır.</summary>
        public void Apply(BitmapSource result, EditRecipe? recipe = null) => Push(new(result, recipe ?? EditRecipe.Empty));

        /// <summary>Ayarları değiştirir (geri alınabilir). Değişiklik yoksa geçmişe adım eklenmez.</summary>
        public void SetRecipe(EditRecipe recipe)
        {
            if (recipe != Recipe)
                Push(new(Current, recipe));
        }

        private void Push(State next)
        {
            undoHistory.Add(state);
            if (undoHistory.Count > MaxHistory)
                undoHistory.RemoveAt(0);
            redoHistory.Clear();
            state = next;
            ContentChanged();
        }

        /// <summary>
        /// Perspektif açıksa köşeleri otomatik bulup tarife ekler; kullanıcının yerleştirdiği köşelere dokunmaz.
        /// Algılama yavaş olabilir (arka planda çağrılmalı); sonuç aynı pikseller için saklanır.
        /// </summary>
        public EditRecipe WithDetectedCorners(EditRecipe recipe)
        {
            if (recipe.CornerSource == CornerSource.User)
                return recipe;
            if (!recipe.Perspective)
                return recipe with { Corners = null, CornerSource = CornerSource.None, Confirmed = false };
            BitmapSource pixels = Current;
            if (detection is not { } d || !ReferenceEquals(d.Pixels, pixels))
            {
                var found = ImageProcessor.DetectDocumentCorners(pixels);
                d = (pixels, found is { } f ? Quad.From(f.Corners) : null, found?.Certain == true);
                detection = d;
            }
            return recipe with
            {
                Corners = d.Corners,
                CornerSource = d.Corners == null ? CornerSource.None : d.Certain ? CornerSource.Detected : CornerSource.Uncertain
            };
        }

        /// <summary>Kaydedilecek / kopyalanacak sonuç: pikseller ve ayarlar birlikte.</summary>
        public BitmapSource Render() => Recipe.IsEmpty ? Current : RecipeRenderer.Render(Current, Recipe);

        /// <summary>Pikseller ya da dosya bilgisi değişti: sekmedeki tüm bilgiler yenilenir.</summary>
        private void ContentChanged()
        {
            View = null;
            PropertyChanged?.Invoke(this, new(null));
        }

        public bool Undo() => Step(undoHistory, redoHistory);
        public bool Redo() => Step(redoHistory, undoHistory);

        private bool Step(List<State> from, List<State> to)
        {
            if (from.Count == 0)
                return false;
            to.Add(state);
            state = from[^1];
            from.RemoveAt(from.Count - 1);
            ContentChanged();
            return true;
        }

        /// <summary>
        /// Kaydedildi olarak işaretler. İşlenmemiş ayar varsa dosyadaki sonuç <see cref="Current"/> ile aynı değildir;
        /// belge kaynağına bağlı kalır, böylece ayarlar değiştirilip yeniden kaydedilebilir.
        /// </summary>
        public void MarkSaved(string path)
        {
            saved = state;
            if (Recipe.IsEmpty)
            {
                FilePath = path;
                UntitledName = null;
            }
            ContentChanged();
        }

        /// <summary>Son toplu kayıt: aynı seçeneklerle yeniden kaydedilince aynı dosya güncellenir.</summary>
        public (string Path, SaveAllOptions Options)? LastExport { get; private set; }

        /// <summary>Toplu kaydedildi. Belge kaynağına bağlı kalır, ayarları değiştirilip yeniden kaydedilebilir.</summary>
        public void MarkExported(string path, SaveAllOptions options, bool replacedOriginal)
        {
            saved = state;
            if (!replacedOriginal)
                LastExport = (path, options);
            PropertyChanged?.Invoke(this, new(null));
        }

        /// <summary>Klasör listesini diskten yeniler.</summary>
        public void LoadFolder()
        {
            if (Path.GetDirectoryName(FilePath) is not { } folder)
                return;
            List<string> files = Directory.EnumerateFiles(folder)
                .Where(ImageProcessor.IsSupported)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
            FolderFiles = files;
            FolderIndex = files.FindIndex(f => string.Equals(f, FilePath, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Klasörde gezinirken listeyi yeniden okumadan önceki belgeden devralır.</summary>
        public void ShareFolder(ImageDocument other)
        {
            FolderFiles = other.FolderFiles;
            FolderIndex = other.FolderIndex;
        }

        /// <summary>Sırayı döngüsel ilerletip yeni dosyanın yolunu döner. Dosya açılamasa da sıra ilerler, böylece atlanabilir.</summary>
        public string MoveInFolder(int direction)
        {
            FolderIndex = (FolderIndex + direction + FolderFiles.Count) % FolderFiles.Count;
            return FolderFiles[FolderIndex];
        }
    }
}
