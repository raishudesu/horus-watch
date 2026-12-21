using Horus.ProcessApi.Features.Investigations;
using Horus.ProcessApi.Features.Investigations.CreateInvestigation;
using Microsoft.Extensions.Logging.Abstractions;

namespace Horus.ProcessApi.Tests;

public class IndicatorExtractorTests
{
    [Fact]
    public void Extracts_urls_domains_emails_and_ph_mobiles()
    {
        var found = IndicatorExtractor.Extract(
            "BDO: account suspended. Verify at https://bdo-secure.xyz/login. Or bit.ly/abc123. " +
            "Reply to help@bdo-support.com or call 0917 123 4567 / +639181234567.");

        Assert.Contains(found, i => i is { Type: IndicatorType.Url, Value: "https://bdo-secure.xyz/login" });
        Assert.Contains(found, i => i is { Type: IndicatorType.Domain, Normalized: "bdo-secure.xyz" });
        Assert.Contains(found, i => i is { Type: IndicatorType.Url, Value: "bit.ly/abc123" });
        Assert.Contains(found, i => i is { Type: IndicatorType.Email, Normalized: "help@bdo-support.com" });
        Assert.Contains(found, i => i is { Type: IndicatorType.Phone, Normalized: "+639171234567" });
        Assert.Contains(found, i => i is { Type: IndicatorType.Phone, Normalized: "+639181234567" });
        // The email's domain must not be reported as a URL.
        Assert.DoesNotContain(found, i => i.Type == IndicatorType.Url && i.Value.Contains("bdo-support.com"));
    }

    [Fact]
    public void Plain_text_yields_nothing() =>
        Assert.Empty(IndicatorExtractor.Extract("See you at lunch tomorrow, around 12."));
}

public class RiskRulesTests
{
    [Theory]
    [InlineData("Login at http://192.168.1.10/bank", "url.ip_host")]
    [InlineData("Visit https://xn--gcsh-0ra.com now", "url.punycode")]
    [InlineData("Claim here: bit.ly/prize", "url.shortener")]
    [InlineData("Ibigay ang OTP para ma-verify", "text.credential_request")]
    [InlineData("Magpadala ng 500 sa GCash para sa processing", "text.payment_request")]
    [InlineData("Transfer 500 to GCash 09171234567 now", "text.payment_request")]
    [InlineData("Your account will be suspended immediately", "text.urgency")]
    public void Flags_known_signals(string content, string code)
    {
        var findings = RiskRules.Evaluate(content, IndicatorExtractor.Extract(content));
        Assert.Contains(findings, f => f.Code == code && !string.IsNullOrEmpty(f.Evidence));
    }

    [Fact]
    public void Benign_text_has_no_findings() =>
        Assert.Empty(RiskRules.Evaluate("Happy birthday! See you on Sunday.", []));

    [Fact]
    public void Bank_receipt_with_field_labels_is_not_a_payment_request()
    {
        // Shape of a real incoming-transfer notification (names and numbers replaced).
        const string receipt = """
            You have received a fund transfer to your account.
            Transfer from: MariBank - 6076
            Transfer to: JUAN DELA CRUZ - 2508
            Transfer amount: PHP150.00
            Reference No: BC550000044542464787
            """;

        Assert.Empty(RiskRules.Evaluate(receipt, IndicatorExtractor.Extract(receipt)));
    }
}

public class AnalyzerTests
{
    private static Task<Analysis> Analyze(FakeInferenceProvider fake, string content) =>
        Analyzer.AnalyzeAsync(fake, NullLogger.Instance, Channel.Sms, content, CancellationToken.None);

    [Fact]
    public async Task Risk_is_max_of_rules_and_model()
    {
        var result = await Analyze(new FakeInferenceProvider { Risk = RiskLevel.Low }, "Login at http://10.0.0.1/gcash");

        Assert.Equal(RiskLevel.High, result.RiskLevel); // rule url.ip_host outranks model "Low"
        Assert.NotNull(result.Model);
        Assert.Null(result.ModelError);
    }

    [Fact]
    public async Task Model_failure_degrades_to_rules_only()
    {
        var result = await Analyze(new FakeInferenceProvider { Fail = true }, "Claim here: bit.ly/prize");

        Assert.Null(result.Model);
        Assert.Equal(Analyzer.ModelUnavailable, result.ModelError);
        Assert.Equal(RiskLevel.Medium, result.RiskLevel);
    }

    [Fact]
    public async Task No_signals_is_undetermined_not_safe()
    {
        var result = await Analyze(new FakeInferenceProvider { Risk = RiskLevel.Undetermined }, "See you at lunch.");
        Assert.Equal(RiskLevel.Undetermined, result.RiskLevel);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validator_rejects_empty_content(string? content) =>
        Assert.False(new Validator().Validate(new Command(Channel.Sms, content!)).IsValid);

    [Fact]
    public void Validator_rejects_oversized_content() =>
        Assert.False(new Validator().Validate(new Command(Channel.Email, new string('a', Validator.MaxContentLength + 1))).IsValid);
}
