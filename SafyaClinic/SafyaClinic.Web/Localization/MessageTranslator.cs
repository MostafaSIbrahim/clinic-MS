using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Localization;

namespace SafyaClinic.Web.Localization;

/// <summary>
/// M7c: shows a message from a screen or service (a toast, a form error) in the person's language.
/// <para>
/// Messages are written in English. A fixed message is a translation key as it is ("Patient source created.").
/// A message with a value in it ("Payment of 500.00 EGP collected.") is matched against the translation keys that
/// have placeholders ("Payment of {0} collected."), and the value is put into the Arabic. A value that is itself a
/// translation key, such as a day name, is translated too. A message with no translation is shown in English.
/// </para>
/// </summary>
public static class MessageTranslator
{
    private sealed record Template(Regex Pattern, string Key);

    // The keys with placeholders, as patterns, per resource file and language. Longest first, so the most
    // specific key wins when two could match.
    private static readonly ConcurrentDictionary<string, IReadOnlyList<Template>> Templates = new();

    public static string Translate(this IStringLocalizer t, string? message) => Translate(t, message, depth: 0);

    private static string Translate(IStringLocalizer t, string? message, int depth)
    {
        if (string.IsNullOrWhiteSpace(message)) return message ?? string.Empty;
        // Messages are written in English, so there is nothing to do in English.
        if (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == AppCultures.English) return message;
        var direct = t[message];
        if (!direct.ResourceNotFound) return direct.Value;

        foreach (var template in TemplatesFor(t))
        {
            var match = template.Pattern.Match(message);
            if (!match.Success) continue;
            var count = match.Groups.Cast<Group>().Count(g => g.Name.StartsWith('p') && g.Success);
            var args = Enumerable.Range(0, count)
                .Select(i => (object)TranslateValue(t, match.Groups[$"p{i}"].Value, depth))
                .ToArray();
            var translated = t[template.Key, args];
            return translated.ResourceNotFound ? message : translated.Value;
        }
        return message;
    }

    // A value inside a message can be a key ("Saturday") or a message of its own (" Free times that day: …").
    private static string TranslateValue(IStringLocalizer t, string value, int depth)
    {
        if (depth >= 2 || string.IsNullOrWhiteSpace(value)) return value;
        var trimmed = value.Trim();
        var translated = Translate(t, trimmed, depth + 1);
        return translated == trimmed ? value : translated;
    }

    private static IReadOnlyList<Template> TemplatesFor(IStringLocalizer t)
    {
        var language = CultureInfo.CurrentUICulture.Name;
        return Templates.GetOrAdd($"{t.GetType().FullName}|{language}", _ =>
            AllKeys(t)
                .Where(k => Regex.IsMatch(k, @"\{\d+\}"))
                .OrderByDescending(k => k.Length)
                .Select(k => new Template(Pattern(k), k))
                .ToList());
    }

    private static IEnumerable<string> AllKeys(IStringLocalizer t)
    {
        try { return t.GetAllStrings(includeParentCultures: true).Select(s => s.Name).ToList(); }
        catch (System.Resources.MissingManifestResourceException) { return Array.Empty<string>(); }
    }

    /// <summary>"Payment of {0} collected." → ^Payment of (.+?) collected\.$</summary>
    public static Regex Pattern(string key)
    {
        var parts = Regex.Split(key, @"\{\d+(?::[^}]*)?\}");
        var placeholders = Regex.Matches(key, @"\{(\d+)(?::[^}]*)?\}").Select(m => int.Parse(m.Groups[1].Value)).ToList();
        // Named groups in placeholder order, so {1} before {0} still fills the right value.
        var pattern = "^" + string.Concat(parts.Select((part, i) =>
            Regex.Escape(part) + (i < placeholders.Count ? $"(?<p{placeholders[i]}>.+?)" : ""))) + "$";
        return new Regex(pattern, RegexOptions.Singleline | RegexOptions.CultureInvariant);
    }
}
