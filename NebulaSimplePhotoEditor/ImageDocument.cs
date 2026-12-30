using System.IO;
using System.Windows.Media.Imaging;

namespace NebulaSimplePhotoEditor
{
    /// <summary>
    /// Açık bir resim: pikseller, dosya bilgisi, geri alma geçmişi ve klasördeki komşuları.
    /// Arayüzden bağımsızdır; pencere yalnızca etkin belgeyi gösterir.
    /// </summary>
    internal sealed class ImageDocument
    {
        public const int MaxHistory = 30;

        private readonly List<BitmapSource> undoHistory = [];
        private readonly List<BitmapSource> redoHistory = [];
        private BitmapSource? savedVersion;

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

        public bool IsDirty => !ReferenceEquals(Current, savedVersion);
        public bool CanUndo => undoHistory.Count > 0;
        public bool CanRedo => redoHistory.Count > 0;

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
            return true;
        }

        public void MarkSaved(string path)
        {
            savedVersion = Current;
            FilePath = path;
            UntitledName = null;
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
