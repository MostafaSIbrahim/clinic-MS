using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace SafyaClinic.Tests.Web;

/// <summary>
/// M7: screens show no English text that isn't translated. In the views listed below, every piece of visible text
/// and every placeholder, title, aria-label, alt and confirmation text must come from the translations
/// (<c>@T["..."]</c>), so it changes with the language. The list grows with each M7 slice until it covers every view.
/// </summary>
public class UntranslatedTextTests
{
    private static string Views([CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "..", "SafyaClinic.Web", "Views"));

    /// <summary>The views (folders or single files) checked so far.</summary>
    public static readonly string[] Covered =
    {
        "Reservations",                       // M7a
        "FollowUps",                          // M7a
        "Shared/_PaymentStatusToggle.cshtml", // M7a
    };

    private static readonly string[] Attributes =
        { "placeholder", "title", "aria-label", "alt", "data-confirm", "data-message", "data-on", "data-off" };

    /// <summary>The untranslated texts in a view: literal text between tags, and literal text in the attributes above.</summary>
    public static IEnumerable<string> Untranslated(string view)
    {
        var page = Regex.Replace(view, @"@\*.*?\*@", "", RegexOptions.Singleline);
        page = Regex.Replace(page, @"<script\b.*?</script>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        page = Regex.Replace(page, @"<style\b.*?</style>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);

        foreach (Match m in Regex.Matches(page, @">([^<>@{}]*[A-Za-z]{2,}[^<>@{}]*)<"))
        {
            var text = m.Groups[1].Value.Trim();
            if (LooksLikeCode(text)) continue;
            yield return text;
        }
        // Text that starts in English and then shows a value: "Doctor: @Model.DoctorName".
        foreach (Match m in Regex.Matches(page, @">([^<>{}]*@[^<>{}]*)<"))
        {
            var before = m.Groups[1].Value.Split('@')[0].Trim();
            if (Regex.IsMatch(before, "[A-Za-z]{2,}") && !LooksLikeCode(before))
                yield return m.Groups[1].Value.Trim();
        }
        foreach (Match m in Regex.Matches(page, $@"\b({string.Join("|", Attributes)})=""([^""]*)"""))
        {
            var value = m.Groups[2].Value;
            if (value.Contains('@') || !Regex.IsMatch(value, "[A-Za-z]{2,}")) continue;
            yield return $"{m.Groups[1].Value}=\"{value}\"";
        }
    }

    // Razor code between tags (C# statements, generic types, member access), not text a person reads.
    private static bool LooksLikeCode(string text) =>
        text.Contains(';') || text.Contains('=') || text.Contains("??") || text.Contains("&&")
        || Regex.IsMatch(text, @"[A-Za-z]\.[A-Z]");

    public static IEnumerable<object[]> CoveredViews() =>
        Covered.SelectMany(entry => entry.EndsWith(".cshtml")
                ? new[] { entry }
                : Directory.GetFiles(Path.Combine(Views(), entry), "*.cshtml")
                    .Select(f => Path.GetRelativePath(Views(), f).Replace('\\', '/')))
            .OrderBy(v => v, StringComparer.Ordinal)
            .Select(v => new object[] { v });

    [Theory]
    [MemberData(nameof(CoveredViews))]
    public void Covered_views_have_no_untranslated_text(string view)
    {
        var found = Untranslated(File.ReadAllText(Path.Combine(Views(), view))).ToList();
        Assert.True(found.Count == 0, $"{view} has untranslated text: {string.Join(" | ", found)}");
    }

    [Fact]
    public void The_check_finds_plain_text_and_attributes_but_not_translations_or_code()
    {
        const string sample = """
            <h1>Reservations</h1>
            <h2>@T["Reservations"]</h2>
            <input placeholder="Search by name" />
            <input placeholder="@T["Search by name"]" />
            @* a comment with words *@
            <div>
                var items = ViewBag.Items as IEnumerable<string> ?? Enumerable.Empty<string>();
            </div>
            <span>—</span>
            <div>Doctor: @Model.DoctorName</div>
            <div>@T["Doctor"]: @Model.DoctorName</div>
            """;
        var found = Untranslated(sample).ToList();
        Assert.Equal(new[] { "Reservations", "Doctor: @Model.DoctorName", "placeholder=\"Search by name\"" }, found);
    }
}
