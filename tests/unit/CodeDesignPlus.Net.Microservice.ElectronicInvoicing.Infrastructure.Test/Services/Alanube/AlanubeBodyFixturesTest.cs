using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Infrastructure.Services.Alanube;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Infrastructure.Test.Services.Alanube;

/// <summary>
/// The bodies sent to Alanube are the ones the service sent before it moved from System.Text.Json to Newtonsoft.
/// </summary>
/// <remarks>
/// <para>
/// The fixtures in <c>Fixtures/main</c> are what <see cref="AlanubeBodyScenarios"/> sent with the code of <c>main</c> at
/// 3896bea, the last version on System.Text.Json: each body as it was sent, and in <c>index.tsv</c> its method, its path,
/// its idempotency key and, last, the fingerprint of the webhooks. To make them again, extract that commit with
/// <c>git archive</c>, add to its test project <see cref="AlanubeBodyScenarios"/> and a test that writes what
/// <see cref="AlanubeBodyScenarios.RunAsync"/> returns, and run it.
/// </para>
/// <para>
/// Each body must mean the same (the same fields with the same values) and be written with the same bytes, because the
/// idempotency key and the fingerprint of the webhooks come from the bytes.
/// </para>
/// </remarks>
public class AlanubeBodyFixturesTest
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Services", "Alanube", "Fixtures", "main");

    private static readonly string[] Index = System.IO.File.ReadAllLines(Path.Combine(Folder, "index.tsv")).Where(x => x.Length > 0).ToArray();

    public static TheoryData<string> Scenarios() => [.. AlanubeBodyScenarios.All.Keys.OrderBy(x => x, StringComparer.Ordinal)];

    [Fact]
    public void Fixtures_EveryScenario_HasItsBodies()
    {
        // Act
        var named = Index.Select(x => x.Split('\t')[0]).Where(x => x != "webhooks-fingerprint").Distinct().OrderBy(x => x, StringComparer.Ordinal);

        // Assert
        Assert.Equal(AlanubeBodyScenarios.All.Keys.OrderBy(x => x, StringComparer.Ordinal), named);
    }

    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task Body_EachScenario_MeansTheSameAsInMain(string scenario)
    {
        // Arrange
        var expected = Expected(scenario);

        // Act
        var sent = await AlanubeBodyScenarios.RunAsync(scenario);

        // Assert
        Assert.Equal(expected.Count, sent.Count);

        foreach (var (before, now) in expected.Zip(sent))
        {
            Assert.Equal((before.Method, before.Path), (now.Method, now.Path));
            Assert.True(JToken.DeepEquals(AlanubeJson.Parse(before.Body), AlanubeJson.Parse(now.Body)), $"{scenario} {now.Method} {now.Path} does not mean the same.\nmain: {before.Body}\nnow:  {now.Body}");
        }
    }

    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task Body_EachScenario_IsWrittenAsInMainAndKeepsItsIdempotencyKey(string scenario)
    {
        // Arrange
        var expected = Expected(scenario);

        // Act
        var sent = await AlanubeBodyScenarios.RunAsync(scenario);

        // Assert
        Assert.Equal(expected.Select(x => (x.Body, x.IdempotencyKey)), sent.Select(x => (x.Body, x.IdempotencyKey)));
    }

    [Fact]
    public void WebhooksFingerprint_SameWebhooks_IsTheOneOfMain()
    {
        // Arrange
        var expected = Index.Single(x => x.StartsWith("webhooks-fingerprint\t", StringComparison.Ordinal)).Split('\t')[1];

        // Act
        var fingerprint = AlanubeBodyScenarios.WebhooksFingerprint();

        // Assert
        Assert.Equal(expected, fingerprint);
    }

    [Theory]
    [InlineData("1500")]
    [InlineData("0")]
    [InlineData("1.5")]
    [InlineData("19.00")]
    public void Write_Decimal_GoesAsItIs(string expected)
    {
        // Arrange
        var value = decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var written = AlanubeJson.Write(new JObject { ["amount"] = value });

        // Assert
        Assert.Equal($$"""{"amount":{{expected}}}""", written);
    }

    [Fact]
    public void Write_Text_EscapesOutsidePrintableAsciiAndTheSensitiveCharacters()
    {
        // Act
        var written = AlanubeJson.Write(new JObject { ["text"] = "Peña «a» & <b> \"c\" 'd' +e `f` \\ g\nh\ti\u007f" });

        // Assert
        Assert.Equal("""{"text":"Pe\u00F1a \u00ABa\u00BB \u0026 \u003Cb\u003E \u0022c\u0022 \u0027d\u0027 \u002Be \u0060f\u0060 \\ g\nh\ti\u007F"}""", written);
    }

    private static List<AlanubeBodyScenarios.SentBody> Expected(string scenario) => Index
        .Select(x => x.Split('\t'))
        .Where(x => x[0] == scenario)
        .OrderBy(x => int.Parse(x[1], System.Globalization.CultureInfo.InvariantCulture))
        .Select(x => new AlanubeBodyScenarios.SentBody(x[2], x[3], System.IO.File.ReadAllText(Path.Combine(Folder, $"{scenario}.{x[1]}.json")), x[4] == "-" ? null : x[4]))
        .ToList();
}
