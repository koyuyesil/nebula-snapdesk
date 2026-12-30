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

        private readonly List<BitmapSource> undoHistory = [];
        private readonly List<BitmapSource> redoHistory = [];
        private BitmapSource? savedVersion;
        private BitmapSource? thumbnail, thumbnailSource;

        public event PropertyChangedEventHandler? PropertyChanged;

        private ImageDocument(BitmapSource bitmap) => Current = bitmap;

        /// <summary>Dosyadan açılan, henüz değiştirilmemiş resim.</summary>
        public static ImageDocument FromFile(BitmapSource bitmap, string path) =>
            new(bitmap) { savedVersion = bitmap, FilePath = path };

        /// <summary>Henüz dosyası olmayan resim (ekran alıntısı, panodan yapıştırma); kaydedilmemiş sayılır.</summary>
        public static ImageDocument Untitled(BitmapSource bitmap, string name) =>
            new(bitmap) { UntitledName = name };

        public BitmapSource Current { get; private set; }
        public string? FilePath { get; private set; }
        public string? UntitledName { get; private set; }
        public string DisplayName => FilePath != null ? Path.GetFileName(FilePath) : UntitledName ?? "";

        /// <summary>Sekmenin ipucu: tam yol, dosyası yoksa ad.</summary>
        public string TabToolTip => FilePath ?? DisplayName;

        public bool IsDirty => !ReferenceEquals(Current, savedVersion);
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

        public void Apply(BitmapSource result)
        {
            undoHistory.Add(Current);
            if (undoHistory.Count > MaxHistory)
                undoHistory.RemoveAt(0);
            redoHistory.Clear();
            Current = result;
            ContentChanged();
        }

        /// <summary>Pikseller ya da dosya bilgisi değişti: sekmedeki tüm bilgiler yenilenir.</summary>
        private void ContentChanged()
        {
            View = null;
            PropertyChanged?.Invoke(this, new(null));
        }

        public bool Undo() => Step(undoHistory, redoHistory);
        public bool Redo() => Step(redoHistory, undoHistory);

        private bool Step(List<BitmapSource> from, List<BitmapSource> to)
        {
            if (from.Count == 0)
                return false;
            to.Add(Current);
            Current = from[^1];
            from.RemoveAt(from.Count - 1);
            ContentChanged();
            return true;
        }

        public void MarkSaved(string path)
        {
            savedVersion = Current;
            FilePath = path;
            UntitledName = null;
            ContentChanged();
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
