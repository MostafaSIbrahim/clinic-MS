using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SafyaClinic.Web;
using SafyaClinic.Web.Localization;
using Xunit;

namespace SafyaClinic.Tests.Web;

/// <summary>
/// M7c: messages after an action (toasts and form errors) are shown in the person's language. Every message the
/// services and screens write has an Arabic translation; a message with a value in it ($"Payment of {x} collected.")
/// has a translation key with placeholders in the same words ("Payment of {0} collected.").
/// </summary>
public class MessagesTests
{
    private static string Root([CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "..", ".."));

    private static HashSet<string> ArabicKeys() =>
        XDocument.Load(Path.Combine(Root(), "SafyaClinic.Web", "Resources", "SharedResource.ar.resx"))
            .Root!.Elements("data").Select(d => (string)d.Attribute("name")!).ToHashSet();

    private static IEnumerable<string> SourceFiles()
    {
        var application = Directory.GetFiles(Path.Combine(Root(), "SafyaClinic.Application"), "*.cs", SearchOption.AllDirectories);
        var controllers = Directory.GetFiles(Path.Combine(Root(), "SafyaClinic.Web", "Controllers"), "*.cs");
        var readiness = new[] { Path.Combine(Root(), "SafyaClinic.Web", "Startup", "Readiness.cs") };
        return application.Concat(controllers).Concat(readiness)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => !f.EndsWith("BaseController.cs") && !f.EndsWith("ComponentsController.cs"));   // helpers; the samples page
    }

    // Where a message starts: a ServiceResult or toast call, a form error, a check's problem, a readiness detail.
    private static readonly Regex MessageStart = new(
        @"(?:\b(?:Failure|Success|Error|Warning|RedirectWithSuccess|AddModelError|Errors\.Add|errors\.Add)\s*\(\s*(?:string\.Empty\s*,\s*|""""\s*,\s*|nameof\([^)]*\)\s*,\s*)?|\bproblems\[[^\]]*\]\s*=\s*|ReadinessLevel\.\w+\s*,\s*)(?=\$?@?"")",
        RegexOptions.Singleline);

    /// <summary>The messages written in a source file, as translation keys: values in $"..." become {0}, {1}, …</summary>
    public static IEnumerable<string> Messages(string source)
    {
        foreach (Match m in MessageStart.Matches(source))
        {
            var i = m.Index + m.Length;
            var text = new StringBuilder();
            var placeholders = 0;
            while (true)
            {
                (var part, i, var count) = ReadString(source, i, placeholders);
                text.Append(part);
                placeholders += count;
                var j = i;
                while (j < source.Length && char.IsWhiteSpace(source[j])) j++;
                if (j < source.Length && source[j] == '+')
                {
                    j++;
                    while (j < source.Length && char.IsWhiteSpace(source[j])) j++;
                    if (j < source.Length && source[j] is '$' or '@' or '"') { i = j; continue; }
                }
                break;
            }
            var message = text.ToString();
            if (Regex.IsMatch(message, "[A-Za-z]{2,}")) yield return message;
        }
    }

    // One C# string literal at i ("...", @"...", $"..."); holes in $"..." become {n}, starting at firstPlaceholder.
    private static (string Text, int Next, int Placeholders) ReadString(string s, int i, int firstPlaceholder)
    {
        bool interpolated = false, verbatim = false;
        if (s[i] == '$') { interpolated = true; i++; }
        if (s[i] == '@') { verbatim = true; i++; }
        i++;   // the opening quote
        var text = new StringBuilder();
        var n = 0;
        while (true)
        {
            var c = s[i];
            if (verbatim && c == '"' && i + 1 < s.Length && s[i + 1] == '"') { text.Append('"'); i += 2; continue; }
            if (!verbatim && c == '\\') { text.Append(s[i + 1] switch { 'n' => '\n', 't' => '\t', var x => x }); i += 2; continue; }
            if (c == '"') return (text.ToString(), i + 1, n);
            if (interpolated && c == '{')
            {
                if (s[i + 1] == '{') { text.Append('{'); i += 2; continue; }
                var depth = 1;
                i++;
                while (depth > 0)
                {
                    if (s[i] == '"')
                    {
                        i++;
                        while (s[i] != '"') { if (s[i] == '\\') i++; i++; }
                    }
                    else if (s[i] == '{') depth++;
                    else if (s[i] == '}') depth--;
                    i++;
                }
                text.Append('{').Append(firstPlaceholder + n).Append('}');
                n++;
                continue;
            }
            if (interpolated && c == '}' && s[i + 1] == '}') { text.Append('}'); i += 2; continue; }
            text.Append(c);
            i++;
        }
    }

    [Fact]
    public void Every_message_from_the_services_and_screens_has_an_Arabic_translation()
    {
        var keys = ArabicKeys();
        var missing = SourceFiles()
            .SelectMany(f => Messages(File.ReadAllText(f)).Select(m => $"{Path.GetFileName(f)}: {m}"))
            .Where(entry => !keys.Contains(entry[(entry.IndexOf(": ", StringComparison.Ordinal) + 2)..]))
            .Distinct()
            .ToList();

        Assert.True(missing.Count == 0, "Messages without an Arabic translation:\n" + string.Join("\n", missing));
    }

    // Sentences kept in constants or chosen in a ternary ("Enrollment resumed.") are messages too. Two are not
    // shown to people: the paging guard's exceptions and a note stored with automatic zero payments.
    private static readonly string[] NotMessages = { "Auto-recorded: this treatment type carries no charge." };

    [Fact]
    public void Every_sentence_in_the_services_and_screens_has_an_Arabic_translation()
    {
        var keys = ArabicKeys();
        var missing = new List<string>();
        foreach (var file in SourceFiles().Where(f => !f.EndsWith("PagedResult.cs")))
        {
            var source = Regex.Replace(File.ReadAllText(file), @"//[^\n]*", "");
            source = Regex.Replace(source, @"(?<!\\)""\s*\+\s*""", "");   // "first part " + "second part."
            foreach (Match m in Regex.Matches(source, @"(?<![$@\w""])""([A-Z][^""\\{}\n]*\s[^""\\{}\n]*[.!?])"""))
            {
                var lineStart = source.LastIndexOf('\n', m.Index) + 1;
                var lineEnd = source.IndexOf('\n', m.Index);
                var line = source[lineStart..(lineEnd < 0 ? source.Length : lineEnd)];
                if (Regex.IsMatch(line, @"Log(Warning|Error|Information|Debug|Critical)|throw new|Description\s*=")) continue;
                var sentence = m.Groups[1].Value;
                if (!keys.Contains(sentence) && !NotMessages.Contains(sentence))
                    missing.Add($"{Path.GetFileName(file)}: {sentence}");
            }
        }
        Assert.True(missing.Count == 0, "Sentences without an Arabic translation:\n" + string.Join("\n", missing.Distinct()));
    }

    [Fact]
    public void The_reader_finds_plain_joined_and_interpolated_messages()
    {
        const string source = """
            return ServiceResult.Failure("Patient not found.");
            Success($"Booked {form.Time:hh\\:mm} on {form.Date:dd MMM yyyy}.");
            errors.Add($"Choose a step of {string.Join(", ", Steps)} minutes.");
            Error("First part " + "second part.");
            var name = $"payments-{from}.csv";
            """;
        Assert.Equal(
            new[] { "Patient not found.", "Booked {0} on {1}.", "Choose a step of {0} minutes.", "First part second part." },
            Messages(source));
    }

    // ── Showing them ────────────────────────────────────────────

    private static IStringLocalizer Localizer() =>
        new ResourceManagerStringLocalizerFactory(
            Options.Create(new LocalizationOptions { ResourcesPath = "Resources" }), NullLoggerFactory.Instance)
            .Create(typeof(SharedResource));

    private static T InArabic<T>(Func<T> read)
    {
        var original = CultureInfo.CurrentUICulture;
        try { CultureInfo.CurrentUICulture = new CultureInfo("ar"); return read(); }
        finally { CultureInfo.CurrentUICulture = original; }
    }

    [Fact]
    public void A_fixed_message_is_translated_as_it_is()
    {
        var t = Localizer();
        Assert.Equal("المريض غير موجود.", InArabic(() => t.Translate("Patient not found.")));
    }

    [Fact]
    public void A_message_with_a_value_keeps_the_value_in_the_translation()
    {
        var t = Localizer();
        Assert.Equal("تم تحصيل دفعة بقيمة 500.00 EGP.", InArabic(() => t.Translate("Payment of 500.00 EGP collected.")));
        Assert.Equal(
            "تم تحصيل دفعة بقيمة 500.00 EGP. تم تطبيق خصم مصدر الزيارة الأولى بقيمة 50.00 EGP (10%).",
            InArabic(() => t.Translate("Payment of 500.00 EGP collected. First-visit source deduction of 50.00 EGP (10%) applied.")));
    }

    [Fact]
    public void A_message_inside_a_message_is_translated_too()
    {
        var t = Localizer();
        var arabic = InArabic(() => t.Translate("10:00 is outside the doctor's hours in this clinic on Sat 14 Nov 2026. There are no free times that day."));
        Assert.Equal("10:00 خارج مواعيد الطبيب في هذه العيادة يوم Sat 14 Nov 2026. لا توجد أوقات متاحة في ذلك اليوم.", arabic);
    }

    [Fact]
    public void An_unknown_message_and_English_are_left_as_they_are()
    {
        var t = Localizer();
        Assert.Equal("Something nobody translated.", InArabic(() => t.Translate("Something nobody translated.")));
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("en");
            Assert.Equal("Patient not found.", t.Translate("Patient not found."));
        }
        finally { CultureInfo.CurrentUICulture = original; }
    }
}
