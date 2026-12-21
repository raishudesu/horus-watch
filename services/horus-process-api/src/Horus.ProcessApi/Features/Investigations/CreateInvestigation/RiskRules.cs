using System.Net;
using System.Text.RegularExpressions;

namespace Horus.ProcessApi.Features.Investigations.CreateInvestigation;

/// <summary>
/// Deterministic, explainable signals. Each finding cites the text that triggered it.
/// These are suspicious indicators, not proof of fraud.
/// </summary>
public static partial class RiskRules
{
    private static readonly HashSet<string> Shorteners =
        ["bit.ly", "tinyurl.com", "t.co", "is.gd", "cutt.ly", "s.id", "rb.gy", "shorturl.at", "tiny.cc", "ow.ly", "goo.gl", "t.ly"];

    public static IEnumerable<Finding> Evaluate(string content, IReadOnlyList<Indicator> indicators)
    {
        foreach (var url in indicators.Where(i => i.Type == IndicatorType.Url))
        {
            if (!Uri.TryCreate(url.Normalized, UriKind.Absolute, out var uri)) continue;
            var host = uri.IdnHost.ToLowerInvariant();

            if (IPAddress.TryParse(host.Trim('[', ']'), out _))
                yield return new("url.ip_host", RiskLevel.High, "Link points to a raw IP address instead of a domain name.", url.Value);
            if (host.Split('.').Any(label => label.StartsWith("xn--")))
                yield return new("url.punycode", RiskLevel.High, "Domain uses punycode, a common technique for lookalike domains.", url.Value);
            if (Shorteners.Contains(host.StartsWith("www.") ? host[4..] : host))
                yield return new("url.shortener", RiskLevel.Medium, "Link uses a URL shortener that hides the real destination.", url.Value);
            if (url.Value.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                yield return new("url.insecure", RiskLevel.Low, "Link does not use HTTPS.", url.Value);
        }

        if (CredentialRegex().Match(content) is { Success: true } cred)
            yield return new("text.credential_request", RiskLevel.Medium, "Mentions OTPs, PINs, passwords or account verification.", cred.Value);
        if (PaymentRegex().Match(content) is { Success: true } pay)
            yield return new("text.payment_request", RiskLevel.Medium, "Asks for a payment, transfer or fee.", pay.Value);
        if (UrgencyRegex().Match(content) is { Success: true } urgent)
            yield return new("text.urgency", RiskLevel.Low, "Uses urgency or threats of account loss.", urgent.Value);
    }

    // English + common Filipino/Taglish phrasing.
    [GeneratedRegex(@"\b(?:otp|one[- ]time[- ]pin|mpin|pin code|password|cvv|verify your (?:account|identity)|i-?verify|account verification)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CredentialRegex();

    // The lookahead skips field labels ("Transfer amount: PHP150", "Transfer to: ...") found in legitimate receipts.
    [GeneratedRegex(@"\b(?:send|transfer|pay|deposit|magpadala|ipadala|padala|bayad|magbayad)\b(?!\s*(?:\w+\s*)?:)[^.\n]{0,40}\b(?:gcash|maya|paymaya|bank|fee|php|₱|pesos?)|(?:processing|release|clearance|registration) fee\b", RegexOptions.IgnoreCase)]
    private static partial Regex PaymentRegex();

    [GeneratedRegex(@"\b(?:urgent|immediately|within 24 hours|today only|suspended|will be (?:blocked|deactivated|closed|suspended)|final notice|agad|ngayon din|huling abiso)\b", RegexOptions.IgnoreCase)]
    private static partial Regex UrgencyRegex();
}
