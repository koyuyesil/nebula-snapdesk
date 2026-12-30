using System.ComponentModel;
using System.Globalization;
using System.Resources;
using System.Windows.Data;
using System.Windows.Markup;

namespace NebulaSimplePhotoEditor.Localization
{
    /// <summary>
    /// Arayüz metinleri. İngilizce Strings.resx varsayılandır; çevirisi eksik anahtar kendiliğinden İngilizceye düşer.
    /// Yeni dil eklemek için Strings.xx.resx oluşturup <see cref="Languages"/> listesine ve ayar paneline eklemek yeterlidir.
    /// </summary>
    internal sealed class Loc : INotifyPropertyChanged
    {
        public const string DefaultLanguage = "en";
        public static readonly string[] Languages = ["en", "tr"];

        private static readonly ResourceManager Resources =
            new("NebulaSimplePhotoEditor.Localization.Strings", typeof(Loc).Assembly);
        private static CultureInfo culture = CultureInfo.GetCultureInfo(DefaultLanguage);

        /// <summary>XAML bağlamalarının kaynağı (<see cref="TExtension"/>).</summary>
        public static Loc Instance { get; } = new();

        /// <summary>Dil değişti: kodla atanan metinler yenilenmeli (XAML metinleri kendiliğinden yenilenir).</summary>
        public static event Action? LanguageChanged;

        public event PropertyChangedEventHandler? PropertyChanged;

        private Loc() { }

        public static string Language => culture.Name;

        public string this[string key] => T(key);

        /// <summary>Metni geçerli dilde döner; anahtar yoksa anahtarın kendisini.</summary>
        public static string T(string key) => Resources.GetString(key, culture) ?? key;

        /// <summary>Yer tutuculu ({0}) metni doldurur.</summary>
        public static string F(string key, params object?[] args) => string.Format(culture, T(key), args);

        /// <summary>Yüzde değeri dile göre: 50% / %50.</summary>
        public static string Percent(double value) => F("Format_Percent", Math.Round(value));

        /// <summary>Desteklenmeyen ya da boş dil kodunu varsayılana çevirir.</summary>
        public static string Normalize(string? language) =>
            Array.Find(Languages, l => string.Equals(l, language, StringComparison.OrdinalIgnoreCase)) ?? DefaultLanguage;

        public static void SetLanguage(string? language)
        {
            string normalized = Normalize(language);
            if (normalized == Language)
                return;
            culture = CultureInfo.GetCultureInfo(normalized);
            Instance.PropertyChanged?.Invoke(Instance, new PropertyChangedEventArgs(Binding.IndexerName));
            LanguageChanged?.Invoke();
        }
    }

    /// <summary>XAML'de çevrilmiş metin: <c>ToolTip="{l:T Tool_Open}"</c>. Dil değişince kendiliğinden yenilenir.</summary>
    [MarkupExtensionReturnType(typeof(object))]
    internal sealed class TExtension(string key) : MarkupExtension
    {
        [ConstructorArgument("key")]
        public string Key { get; set; } = key;

        public override object ProvideValue(IServiceProvider serviceProvider) =>
            new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
    }
}
