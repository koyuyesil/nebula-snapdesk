using NebulaSimplePhotoEditor.Localization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace NebulaSimplePhotoEditor.Tests;

public class LocalizationTests
{
    private static readonly string AppFolder = FindAppFolder();
    private static readonly Dictionary<string, string> English = Read("Strings.resx");

    public static TheoryData<string> Translations => new(Loc.Languages.Where(l => l != Loc.DefaultLanguage));

    [Theory, MemberData(nameof(Translations))]
    public void Translation_has_the_same_keys(string language) =>
        Assert.Equal(English.Keys.Order(), Read($"Strings.{language}.resx").Keys.Order());

    [Theory, MemberData(nameof(Translations))]
    public void Translation_has_the_same_placeholders(string language)
    {
        foreach (var (key, text) in Read($"Strings.{language}.resx"))
            Assert.True(Placeholders(English[key]).SequenceEqual(Placeholders(text)), key);
    }

    [Fact]
    public void Every_used_key_exists_and_every_key_is_used()
    {
        string source = string.Concat(SourceFiles("*.cs").Concat(SourceFiles("*.xaml")).Select(File.ReadAllText));
        var used = Regex.Matches(source, @"\{l:T (\w+)\}|\b[TF]\(""(\w+)""")
            .Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).ToHashSet();
        Assert.Empty(used.Except(English.Keys));
        // Dolaylı kullanılanlar (dizi, koşul) kaynakta tırnak içinde geçer
        Assert.DoesNotContain(English.Keys, k => !used.Contains(k) && !source.Contains($"\"{k}\""));
    }

    [Fact]
    public void Source_has_no_hard_coded_Turkish_text()
    {
        var offenders = SourceFiles("*.cs").Concat(SourceFiles("*.xaml"))
            .SelectMany(f => File.ReadLines(f).Select(line => (File: Path.GetFileName(f), Line: line.Trim())))
            .Where(x => !x.Line.StartsWith("//") && !x.Line.StartsWith("<!--"))
            .Where(x => Regex.IsMatch(Regex.Replace(x.Line, "//.*$", ""), "\"[^\"]*[çğıöşüÇĞİÖŞÜ][^\"]*\""))
            .Where(x => !x.Line.Contains("Content=\"Türkçe\""));     // dil adı bilerek çevrilmez
        Assert.Empty(offenders);
    }

    [Fact]
    public void Switching_language_changes_text_and_notifies_bindings()
    {
        string? notified = null;
        Loc.Instance.PropertyChanged += (_, e) => notified = e.PropertyName;
        try
        {
            Assert.Equal("50%", Loc.Percent(50));
            Loc.SetLanguage("tr");
            Assert.Equal("%50", Loc.Percent(50));
            Assert.Equal("Aç (Ctrl+O)", Loc.Instance["Tool_Open"]);
            Assert.Equal("Item[]", notified);
        }
        finally
        {
            Loc.SetLanguage(Loc.DefaultLanguage);
        }
    }

    [Theory]
    [InlineData(null, "en")]
    [InlineData("", "en")]
    [InlineData("de", "en")]
    [InlineData("TR", "tr")]
    public void Unknown_language_falls_back_to_English(string? language, string expected) =>
        Assert.Equal(expected, Loc.Normalize(language));

    private static IEnumerable<string> Placeholders(string text) =>
        Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).Order();

    private static IEnumerable<string> SourceFiles(string pattern) => 
        Directory.EnumerateFiles(AppFolder, pattern)
            .Concat(Directory.EnumerateFiles(Path.Combine(AppFolder, "Localization"), pattern));

    private static Dictionary<string, string> Read(string file) =>
        XDocument.Load(Path.Combine(AppFolder, "Localization", file)).Root!.Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string)d.Element("value")!);

    private static string FindAppFolder([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "NebulaSimplePhotoEditor"));
}
