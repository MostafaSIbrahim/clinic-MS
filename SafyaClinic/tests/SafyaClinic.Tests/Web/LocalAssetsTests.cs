using System.Runtime.CompilerServices;
using Xunit;

namespace SafyaClinic.Tests.Web;

/// <summary>F6: the app works without internet access: no CDN or web-font links, no Font Awesome.</summary>
public class LocalAssetsTests
{
    private static string WebProject([CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "..", "SafyaClinic.Web"));

    private static readonly string[] External =
    {
        "cdn.jsdelivr.net", "cdnjs.cloudflare.com", "unpkg.com", "fonts.googleapis.com", "fonts.gstatic.com", "font-awesome", "fa-solid", "fa-brands"
    };

    [Fact]
    public void Views_styles_and_scripts_use_no_external_assets()
    {
        var web = WebProject();
        var files = Directory.EnumerateFiles(Path.Combine(web, "Views"), "*.cshtml", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(web, "wwwroot", "css"), "*.css", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(Path.Combine(web, "wwwroot", "js"), "*.js", SearchOption.AllDirectories))
            .ToList();

        var offenders = files
            .SelectMany(file => External
                .Where(marker => File.ReadAllText(file).Contains(marker, StringComparison.OrdinalIgnoreCase))
                .Select(marker => $"{Path.GetRelativePath(web, file)}: {marker}"))
            .ToList();

        Assert.NotEmpty(files);
        Assert.Empty(offenders);
    }

    [Theory]
    [InlineData("lib/bootstrap/dist/css/bootstrap.min.css")]
    [InlineData("lib/bootstrap/dist/css/bootstrap.rtl.min.css")]
    [InlineData("lib/bootstrap/dist/js/bootstrap.bundle.min.js")]
    [InlineData("lib/bootstrap-icons/font/bootstrap-icons.min.css")]
    [InlineData("lib/bootstrap-icons/font/fonts/bootstrap-icons.woff2")]
    [InlineData("lib/jquery/dist/jquery.min.js")]
    [InlineData("lib/jquery-validation/dist/jquery.validate.min.js")]
    [InlineData("lib/jquery-validation-unobtrusive/jquery.validate.unobtrusive.min.js")]
    [InlineData("lib/fonts/inter/inter-latin-wght-normal.woff2")]
    [InlineData("lib/fonts/ibm-plex-sans-arabic/ibm-plex-sans-arabic-arabic-400-normal.woff2")]
    [InlineData("css/fonts.css")]
    public void Local_asset_exists(string path)
    {
        Assert.True(File.Exists(Path.Combine(WebProject(), "wwwroot", path)), path);
    }

    // M8b: only the third-party files the app loads are kept. Every script and style sheet under lib/ is loaded by
    // a page; licences, source maps and fonts are kept alongside them.
    [Fact]
    public void Every_third_party_script_and_style_sheet_is_loaded_by_a_page()
    {
        var web = WebProject();
        var pages = string.Join("\n", Directory.EnumerateFiles(Path.Combine(web, "Views"), "*.cshtml", SearchOption.AllDirectories)
            .Select(File.ReadAllText));
        var lib = Path.Combine(web, "wwwroot", "lib");

        var unused = Directory.EnumerateFiles(lib, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".js", StringComparison.Ordinal) || f.EndsWith(".css", StringComparison.Ordinal))
            .Select(f => "lib/" + Path.GetRelativePath(lib, f).Replace('\\', '/'))
            .Where(path => !pages.Contains(path, StringComparison.Ordinal))
            .ToList();

        Assert.Empty(unused);
    }
}
