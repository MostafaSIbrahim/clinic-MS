using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace SafyaClinic.Tests.Web;

/// <summary>F6: colours come from the design tokens; the app's tokens file is the approved specification.</summary>
public class DesignTokensTests
{
    private static string Here([CallerFilePath] string source = "") => Path.GetDirectoryName(source)!;

    private static string WebRoot => Path.GetFullPath(Path.Combine(Here(), "..", "..", "..", "SafyaClinic.Web", "wwwroot"));
    private static string RepoRoot => Path.GetFullPath(Path.Combine(Here(), "..", "..", "..", ".."));

    private static string Read(string path) => File.ReadAllText(path).Replace("\r\n", "\n");

    [Fact]
    public void App_tokens_match_the_design_specification()
    {
        Assert.Equal(
            Read(Path.Combine(RepoRoot, "Docs", "design", "tokens.css")),
            Read(Path.Combine(WebRoot, "css", "tokens.css")));
    }

    [Theory]
    [InlineData("css/site.css")]
    [InlineData("css/branding.css")]
    [InlineData("css/bootstrap-bridge.css")]
    [InlineData("css/print.css")]
    [InlineData("css/home.css")]
    public void Shared_styles_use_tokens_not_colour_values(string file)
    {
        var css = Read(Path.Combine(WebRoot, file));
        var colours = Regex.Matches(css, @"#[0-9a-fA-F]{3,8}\b|rgba?\(").Select(m => m.Value).ToList();

        Assert.Empty(colours);
    }

    [Fact]
    public void Layout_loads_tokens_then_bootstrap_bridge_then_app_styles()
    {
        var layout = Read(Path.GetFullPath(Path.Combine(WebRoot, "..", "Views", "Shared", "_Layout.cshtml")));
        int At(string asset) => layout.IndexOf(asset, StringComparison.Ordinal);

        Assert.True(At("bootstrap.min.css") >= 0 && At("css/tokens.css") > 0 && At("bootstrap-bridge.css") > 0);
        Assert.True(At("bootstrap.min.css") < At("bootstrap-bridge.css"));
        Assert.True(At("css/tokens.css") < At("css/site.css"));
        Assert.True(At("bootstrap-bridge.css") < At("css/site.css"));
    }

    // M6a: printed documents use the shared print layout and print.css: no styles or colour values of their own.
    [Theory]
    [InlineData("MedicalRecords/PrintPrescription.cshtml")]
    [InlineData("Analysis/PrintRequestSlip.cshtml")]
    [InlineData("Reservations/VisitHistory.cshtml")]
    [InlineData("Payments/PrintHistory.cshtml")]
    [InlineData("Payments/Receipt.cshtml")]
    public void Printed_documents_use_the_print_layout_and_tokens(string view)
    {
        var page = Read(Path.GetFullPath(Path.Combine(WebRoot, "..", "Views", view)));

        Assert.Contains("Layout = \"_PrintLayout\"", page);
        Assert.DoesNotContain("<style", page);
        Assert.DoesNotContain("style=\"", page);
        Assert.Empty(Regex.Matches(page, @"#[0-9a-fA-F]{6}\b|#[0-9a-fA-F]{3}\b(?![\w-])|rgba?\(").Select(m => m.Value));
    }

    [Fact]
    public void Print_layout_loads_tokens_before_print_styles()
    {
        var layout = Read(Path.GetFullPath(Path.Combine(WebRoot, "..", "Views", "Shared", "_PrintLayout.cshtml")));
        Assert.True(layout.IndexOf("css/tokens.css", StringComparison.Ordinal) < layout.IndexOf("css/print.css", StringComparison.Ordinal));
        Assert.Contains("@@page", layout);
    }

    // M8a: no inline styles or colour values left in the screens or scripts. Styles live in the style sheets,
    // colours in the tokens. The print layout keeps its <style> block for the paper size chosen, and the
    // component samples page is a staff tool, not a clinic screen.
    private static string ViewsRoot => Path.GetFullPath(Path.Combine(WebRoot, "..", "Views"));

    private static readonly Regex ColourValue = new(@"#[0-9a-fA-F]{6}\b|#[0-9a-fA-F]{3}\b(?![\w-])|rgba?\(", RegexOptions.Compiled);

    private static IEnumerable<string> AppViews() =>
        Directory.GetFiles(ViewsRoot, "*.cshtml", SearchOption.AllDirectories)
            .Where(f => !Rel(ViewsRoot, f).Equals("Components/Index.cshtml", StringComparison.Ordinal));

    private static IEnumerable<string> AppScripts() =>
        Directory.GetFiles(Path.Combine(WebRoot, "js"), "*.js", SearchOption.AllDirectories);

    private static string Rel(string root, string file) => Path.GetRelativePath(root, file).Replace('\\', '/');

    [Fact]
    public void Views_have_no_inline_styles()
    {
        var found = AppViews()
            .SelectMany(f =>
            {
                var page = Read(f);
                var name = Rel(ViewsRoot, f);
                var problems = new List<string>();
                if (page.Contains("style=\"", StringComparison.OrdinalIgnoreCase)) problems.Add($"{name}: style=\"\"");
                if (page.Contains("<style", StringComparison.OrdinalIgnoreCase) && name != "Shared/_PrintLayout.cshtml")
                    problems.Add($"{name}: <style>");
                return problems;
            })
            .ToList();

        Assert.Empty(found);
    }

    [Fact]
    public void Views_and_scripts_have_no_colour_values()
    {
        var found = AppViews().Select(f => (Root: ViewsRoot, File: f))
            .Concat(AppScripts().Select(f => (Root: Path.Combine(WebRoot, "js"), File: f)))
            .SelectMany(x => ColourValue.Matches(Read(x.File)).Select(m => $"{Rel(x.Root, x.File)}: {m.Value}"))
            .ToList();

        Assert.Empty(found);
    }

    [Fact]
    public void Scripts_set_classes_not_styles()
    {
        // Showing and hiding with style.display is allowed; anything else is a class in the style sheets.
        var found = AppScripts()
            .SelectMany(f => Regex.Matches(Read(f), @"\.style\.(\w+)|cssText|style=")
                .Where(m => m.Groups[1].Value != "display")
                .Select(m => $"{Rel(Path.Combine(WebRoot, "js"), f)}: {m.Value}"))
            .ToList();

        Assert.Empty(found);
    }

    [Fact]
    public void Public_pages_load_their_styles_after_the_tokens()
    {
        // Look for the links themselves (the page comments mention the file names too).
        var home = Read(Path.Combine(ViewsRoot, "Home", "Index.cshtml"));
        Assert.True(home.IndexOf("~/css/tokens.css", StringComparison.Ordinal) is var t && t >= 0 && t < home.IndexOf("~/css/home.css", StringComparison.Ordinal));

        var popup = Read(Path.Combine(ViewsRoot, "Patients", "CreateSuccessPopup.cshtml"));
        Assert.True(popup.IndexOf("~/css/tokens.css", StringComparison.Ordinal) is var p && p >= 0 && p < popup.IndexOf("~/css/site.css", StringComparison.Ordinal));
    }
}
