using System.IO;
using System.Windows.Media.Imaging;

namespace NebulaSimplePhotoEditor
{
    internal enum SaveFormat { Same, Jpeg, Png }

    /// <param name="Folder">null: her resmin kendi klasörü.</param>
    /// <param name="Overwrite">Özgün dosyaların üzerine yaz; diğer seçenekler yalnızca buna uygun olmayan resimlerde kullanılır.</param>
    internal sealed record SaveAllOptions(string? Folder, string Suffix, SaveFormat Format, bool Overwrite = false);

    /// <summary>Tek dosyalık iş. Pikseller ve ayarlar planlama anında sabitlenir.</summary>
    internal sealed record SaveJob(ImageDocument Document, PixelSource Pixels, EditRecipe Recipe, string Path, bool ReplacesOriginal);

    internal sealed record SaveSummary(IReadOnlyList<SaveJob> Saved, IReadOnlyList<(SaveJob Job, string Error)> Failed, bool Cancelled);

    /// <summary>Açık resimleri toplu kaydeder: dosya adlarını belirler, sonuçları sınırlı paralellikle üretip yazar.</summary>
    internal static class BatchSaver
    {
        private const int MaxParallel = 2;      // resim işleme zaten çok çekirdekli; bellek de sınırlı kalsın

        /// <summary>Dosya adlarını belirler. Var olan dosyaların üzerine yazılmaz (Overwrite ya da kendi önceki çıktısı dışında).</summary>
        public static List<SaveJob> Plan(IEnumerable<ImageDocument> documents, SaveAllOptions options, IEnumerable<ImageDocument> allOpen)
        {
            var taken = new HashSet<string>(allOpen.Select(d => d.FilePath).OfType<string>(), StringComparer.OrdinalIgnoreCase);
            var jobs = new List<SaveJob>();
            foreach (ImageDocument doc in documents)
            {
                string? source = doc.FilePath;
                if (options.Overwrite && source != null && CanOverwrite(source))
                {
                    jobs.Add(new(doc, doc.Pixels, doc.Recipe, source, ReplacesOriginal: true));
                    continue;
                }

                // Aynı seçeneklerle yeniden kaydederken önceki çıktı güncellenir, yanına (2) eklenmez
                if (doc.LastExport is { } last && last.Options == options && !taken.Contains(last.Path))
                {
                    taken.Add(last.Path);
                    jobs.Add(new(doc, doc.Pixels, doc.Recipe, last.Path, ReplacesOriginal: false));
                    continue;
                }

                string folder = options.Folder ?? Path.GetDirectoryName(source)
                    ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                string name = source != null ? Path.GetFileNameWithoutExtension(source) + options.Suffix : doc.DisplayName;
                name = CleanName(name);
                string extension = ExtensionFor(source, options.Format);
                string path = Path.Combine(folder, name + extension);
                for (int n = 2; taken.Contains(path) || File.Exists(path); n++)
                    path = Path.Combine(folder, $"{name} ({n}){extension}");
                taken.Add(path);
                jobs.Add(new(doc, doc.Pixels, doc.Recipe, path, ReplacesOriginal: false));
            }
            return jobs;
        }

        /// <summary>İşleri çalıştırır. Bir dosyadaki hata diğerlerini durdurmaz; iptalde başlamış olanlar tamamlanır.</summary>
        public static async Task<SaveSummary> RunAsync(IReadOnlyList<SaveJob> jobs, IProgress<int>? progress, CancellationToken cancel)
        {
            var errors = new string?[jobs.Count];
            var saved = new bool[jobs.Count];
            int done = 0;
            try
            {
                await Parallel.ForAsync(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = MaxParallel, CancellationToken = cancel },
                    (i, _) =>
                    {
                        SaveJob job = jobs[i];
                        try
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(job.Path)!);
                            BitmapSource pixels = job.Pixels.Get();
                            ImageProcessor.Save(job.Recipe.IsEmpty ? pixels : RecipeRenderer.Render(pixels, job.Recipe), job.Path);
                            saved[i] = true;
                        }
                        catch (Exception ex)
                        {
                            errors[i] = ex.Message;
                        }
                        int finished = Interlocked.Increment(ref done);
                        progress?.Report(finished);
                        return ValueTask.CompletedTask;
                    });
            }
            catch (OperationCanceledException)
            {
                // Başlamamış işler kaydedilmemiş kalır.
            }
            return new(
                jobs.Where((_, i) => saved[i]).ToList(),
                jobs.Select((job, i) => (job, errors[i])).Where(x => x.Item2 != null).Select(x => (x.job, x.Item2!)).ToList(),
                Cancelled: done < jobs.Count);
        }

        /// <summary>
        /// Yazılamayan biçimler (webp, ico) ve yalnızca ilk karesi açılan çok sayfalı dosyalar korunur:
        /// üzerine yazmak diğer sayfaları silerdi.
        /// </summary>
        public static bool CanOverwrite(string path)
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (ExtensionFor(path, SaveFormat.Same) != extension)
                return false;
            if (extension is not (".gif" or ".tif" or ".tiff"))
                return true;
            try
            {
                using FileStream stream = File.OpenRead(path);
                return BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames.Count == 1;
            }
            catch (Exception)
            {
                return false;       // sayfa sayısı bilinmiyorsa dokunma
            }
        }

        private static string ExtensionFor(string? source, SaveFormat format) => format switch
        {
            SaveFormat.Jpeg => ".jpg",
            SaveFormat.Png => ".png",
            _ => Path.GetExtension(source)?.ToLowerInvariant() is
                ".jpg" or ".jpeg" or ".jfif" or ".bmp" or ".tif" or ".tiff" or ".gif"
                ? Path.GetExtension(source)!.ToLowerInvariant()
                : ".png"
        };

        public static string CleanName(string name) =>
            string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
    }
}
