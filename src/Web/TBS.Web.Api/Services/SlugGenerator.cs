using System.Globalization;
using System.Text;

namespace TBS.Web.Api.Services;

/// <summary>
/// Builds URL slugs for /book/{slug}-{id}.
///
/// The id, not the slug, identifies the book. The slug exists for readability
/// and keywords, and is allowed to change; lookups ignore it entirely. That is
/// what makes a title correction safe — the old URL still resolves and can be
/// 301'd to the new one, rather than becoming a 404 and discarding whatever
/// ranking the page had earned.
/// </summary>
public static class SlugGenerator
{
    private const int MaxSlugLength = 80;

    public static string Create(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return "book";

        // Decompose accents so "Æsop" and "Aesop" produce comparable slugs
        // rather than one of them collapsing to nothing.
        var normalized = title.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);

        foreach (var c in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark) continue;

            if (char.IsLetterOrDigit(c))
                sb.Append(char.ToLowerInvariant(c));
            else if (c is ' ' or '-' or '_' or '.' or ',' or ':' or '/')
                sb.Append('-');
        }

        var slug = sb.ToString();

        while (slug.Contains("--", StringComparison.Ordinal))
            slug = slug.Replace("--", "-", StringComparison.Ordinal);

        slug = slug.Trim('-');

        if (slug.Length > MaxSlugLength)
        {
            // Truncate on a word boundary so the slug does not end mid-word,
            // which looks broken when the URL is shown in search results.
            slug = slug[..MaxSlugLength];
            var lastDash = slug.LastIndexOf('-');
            if (lastDash > 20) slug = slug[..lastDash];
        }

        // A title of only punctuation or non-Latin script can reduce to
        // nothing; the id still makes the URL unique and resolvable.
        return slug.Length == 0 ? "book" : slug;
    }

    /// <summary>Canonical product path. The id is always the final segment.</summary>
    public static string ProductPath(string slug, int id) => $"/book/{slug}-{id}";
}
