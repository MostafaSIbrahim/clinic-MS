using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Html;
using Microsoft.Extensions.Localization;

namespace SafyaClinic.Web.Components;

/// <summary>
/// M6a: text for printed documents, which are bilingual whatever the language of the person printing:
/// the English, with the Arabic translation from the resource file beside it.
/// </summary>
public sealed class Bilingual
{
    private static readonly CultureInfo Arabic = new("ar");
    private readonly IStringLocalizer _t;

    public Bilingual(IStringLocalizer t) => _t = t;

    /// <summary>The English text, with any {0} placeholders filled in.</summary>
    public string En(string english, params object?[] args) =>
        args.Length == 0 ? english : string.Format(CultureInfo.InvariantCulture, english, args);

    /// <summary>The Arabic translation, whatever the current language.</summary>
    public string Ar(string english, params object?[] args)
    {
        var current = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = Arabic;
        try { return _t[english, args!].Value; }
        finally { CultureInfo.CurrentUICulture = current; }
    }

    /// <summary>"English / العربية" as plain text, for short values such as a gender or a status.</summary>
    public string Pair(string english, params object?[] args)
    {
        var en = En(english, args);
        var ar = Ar(english, args);
        return en == ar ? en : $"{en} / {ar}";
    }

    /// <summary>
    /// The English and the Arabic facing each other: English at the left edge, Arabic at the right edge
    /// (wrapping under it, still at the right, when there isn't room). For headings and table headings.
    /// </summary>
    public IHtmlContent Html(string english, params object?[] args) =>
        new HtmlString(
            "<span class=\"print-bi\">" +
            $"<span class=\"print-bi__en\" lang=\"en\">{Enc(En(english, args))}</span>" +
            $"<span class=\"print-bi__ar\" lang=\"ar\" dir=\"rtl\">{Enc(Ar(english, args))}</span>" +
            "</span>");

    /// <summary>
    /// A labelled value: the English label at the left, the value in the middle, the Arabic label at the right,
    /// e.g. "Patient: Mostafa Safwat ... المريض:". A string value is encoded and its direction follows its text;
    /// pass an <see cref="IHtmlContent"/> for a value that already has markup.
    /// </summary>
    public IHtmlContent Row(string english, object? value)
    {
        var shown = value switch
        {
            null => "—",
            IHtmlContent html => Render(html),
            _ => string.IsNullOrWhiteSpace(value.ToString()) ? "—" : Enc(value.ToString()!),
        };
        return new HtmlString(
            "<div class=\"print-row\">" +
            $"<span class=\"print-row__en\" lang=\"en\">{Enc(En(english))}:</span>" +
            $"<span class=\"print-row__value\" dir=\"auto\">{shown}</span>" +
            $"<span class=\"print-row__ar\" lang=\"ar\" dir=\"rtl\">{Enc(Ar(english))}:</span>" +
            "</div>");
    }

    private static string Enc(string text) => WebUtility.HtmlEncode(text);

    private static string Render(IHtmlContent html)
    {
        using var writer = new StringWriter();
        html.WriteTo(writer, System.Text.Encodings.Web.HtmlEncoder.Default);
        return writer.ToString();
    }
}
