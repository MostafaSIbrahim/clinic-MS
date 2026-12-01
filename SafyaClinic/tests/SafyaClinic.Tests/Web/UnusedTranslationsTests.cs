using System.Net;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SafyaClinic.Application.Common;
using SafyaClinic.Domain.Enums;
using Xunit;

namespace SafyaClinic.Tests.Web;

/// <summary>
/// M8b: every Arabic translation is for text the app still shows. A key counts as used when its English text is
/// in the code, views or scripts (sentences split over "..." + "..." are joined), when it is the readable label of
/// a code value (WriteOff → "Write Off"), or, for a key with values in it ("Payment of {0} collected."), when the
/// words around each value are in the code.
/// </summary>
public class UnusedTranslationsTests
{
    private static string Root([CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "..", ".."));

    private static bool Skipped(string file)
    {
        var sep = Path.DirectorySeparatorChar;
        return file.Contains($"{sep}obj{sep}") || file.Contains($"{sep}bin{sep}") || file.Contains($"{sep}Migrations{sep}");
    }

    private static string AllSource()
    {
        var root = Root();
        var code = new[] { "SafyaClinic.Web", "SafyaClinic.Application", "SafyaClinic.Domain", "SafyaClinic.Infrastructure" }
            .SelectMany(p => Directory.GetFiles(Path.Combine(root, p), "*.cs", SearchOption.AllDirectories))
            .Where(f => !Skipped(f))
            .Select(File.ReadAllText);
        var views = Directory.GetFiles(Path.Combine(root, "SafyaClinic.Web", "Views"), "*.cshtml", SearchOption.AllDirectories)
            .Select(f => WebUtility.HtmlDecode(File.ReadAllText(f)));
        var scripts = Directory.GetFiles(Path.Combine(root, "SafyaClinic.Web", "wwwroot", "js"), "*.js", SearchOption.AllDirectories)
            .Select(File.ReadAllText);

        var source = string.Join("\n", code.Concat(views).Concat(scripts));
        source = Regex.Replace(source, @"(?<!\\)""\s*\+\s*\$?@?""", "");   // "first part " + "second part."
        return source.Replace("\\\"", "\"");
    }

    private static HashSet<string> CodeValueLabels() =>
        typeof(Gender).Assembly.GetTypes()
            .Where(t => t.IsEnum && t.Namespace == typeof(Gender).Namespace)
            .SelectMany(Enum.GetNames)
            .Select(Labels.Humanize)
            .ToHashSet(StringComparer.Ordinal);

    private static readonly Regex Placeholder = new(@"\{\d+(?::[^}]*)?\}", RegexOptions.Compiled);

    [Fact]
    public void Every_Arabic_translation_is_for_text_the_app_still_shows()
    {
        var source = AllSource();
        var labels = CodeValueLabels();
        var keys = XDocument.Load(Path.Combine(Root(), "SafyaClinic.Web", "Resources", "SharedResource.ar.resx"))
            .Root!.Elements("data").Select(d => (string)d.Attribute("name")!);

        var unused = keys
            .Where(key => !labels.Contains(key) && !source.Contains(key, StringComparison.Ordinal))
            .Where(key =>
            {
                if (!Placeholder.IsMatch(key)) return true;
                var words = Placeholder.Split(key).Where(part => part.Trim().Length >= 3).ToList();
                return words.Count == 0 || !words.All(part => source.Contains(part, StringComparison.Ordinal));
            })
            .ToList();

        Assert.True(unused.Count == 0, "Translations for text the app no longer shows:\n" + string.Join("\n", unused));
    }
}
