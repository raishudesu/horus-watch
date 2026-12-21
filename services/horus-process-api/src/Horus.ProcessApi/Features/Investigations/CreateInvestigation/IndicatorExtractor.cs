using System.Text.RegularExpressions;

namespace Horus.ProcessApi.Features.Investigations.CreateInvestigation;

/// <summary>Deterministic extraction of URLs, domains, emails and Philippine mobile numbers.</summary>
public static partial class IndicatorExtractor
{
    public static IReadOnlyList<Indicator> Extract(string content)
    {
        var found = new List<Indicator>();

        foreach (Match m in EmailRegex().Matches(content))
            found.Add(new Indicator(IndicatorType.Email, m.Value, m.Value.ToLowerInvariant()));

        // Mask emails so their domains are not re-read as bare URLs.
        var text = EmailRegex().Replace(content, m => new string(' ', m.Length));

        foreach (Match m in UrlRegex().Matches(text))
        {
            var value = m.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')', ']', '\'', '"');
            var withScheme = value.Contains("://") ? value : "http://" + value;
            if (!Uri.TryCreate(withScheme, UriKind.Absolute, out var uri)) continue;

            found.Add(new Indicator(IndicatorType.Url, value, withScheme));
            var host = uri.IdnHost.ToLowerInvariant();
            found.Add(new Indicator(IndicatorType.Domain, host, host.StartsWith("www.") ? host[4..] : host));
        }

        foreach (Match m in PhoneRegex().Matches(text))
        {
            var digits = new string(m.Value.Where(char.IsDigit).ToArray());
            found.Add(new Indicator(IndicatorType.Phone, m.Value, "+63" + digits[^10..]));
        }

        return found.DistinctBy(i => (i.Type, i.Normalized)).ToList();
    }

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,}")]
    private static partial Regex EmailRegex();

    // Scheme or www-prefixed URLs, plus bare hosts on common TLDs.
    // shortcut: bare-host TLD list is hand-picked, upgrade to the public suffix list when false negatives show up.
    [GeneratedRegex(@"\b(?:https?://[^\s<>""']+|www\.[^\s<>""']+|(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+(?:com|net|org|ph|info|xyz|top|online|site|shop|link|ly|io|co|me|app|click|gd|id|cc|vip|live)\b(?:/[^\s<>""']*)?)", RegexOptions.IgnoreCase)]
    private static partial Regex UrlRegex();

    // PH mobile: 09XXXXXXXXX, +639XXXXXXXXX, 639XXXXXXXXX, with optional space/dash grouping.
    [GeneratedRegex(@"(?<![\d+])(?:\+?63|0)[\s-]?9\d{2}[\s-]?\d{3}[\s-]?\d{4}(?!\d)")]
    private static partial Regex PhoneRegex();
}
