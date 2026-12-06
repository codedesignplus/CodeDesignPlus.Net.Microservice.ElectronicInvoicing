using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Infrastructure.Services.Alanube;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Infrastructure.Test.Services.Alanube;

/// <summary>
/// Every kind of body this service sends to Alanube, built from fixed data so the same scenario always sends the same body.
/// </summary>
/// <remarks>
/// The scenarios do not read the JSON they send: they keep each body as text. That way the same file builds with any JSON
/// library, and the bodies of a former version of the service can be kept as fixtures and compared with the ones of today.
/// </remarks>
public static class AlanubeBodyScenarios
{
    /// <summary>
    /// A request with a body, as it reached Alanube.
    /// </summary>
    /// <param name="Method">The HTTP method.</param>
    /// <param name="Path">The path and query.</param>
    /// <param name="Body">The body, as it was sent.</param>
    /// <param name="IdempotencyKey">The idempotency key, when it carries one.</param>
    public sealed record SentBody(string Method, string Path, string Body, string? IdempotencyKey);

    private static readonly DocumentNumber Number = new("SETP", 990641077);

    private static readonly LocalDate IssueDate = new(2026, 11, 10);

    private static readonly Guid DocumentId = Guid.Parse("d7a3e5c1-2f4b-4e8a-9c6d-1b0f3e7a5c92");

    private static readonly IssuerContact Contact = new("Ana", "Prueba", "ana@example.com", "3000000002");

    private static ProviderIssuer Issuer(string? companyId = FakeAlanube.CompanyId) => ProviderIssuer.From(TestData.EnabledIssuer("Alanube")) with { ProviderIssuerId = companyId };

    private static ProviderNumberingRange Range() => new("technical-key-of-test", "SETP", "18760000001", 990000000, 995000000, new LocalDate(2026, 1, 1), new LocalDate(2027, 12, 31));

    private static ProviderDocument Document(ElectronicDocumentType type, DocumentContent? content = null) => new(DocumentId, type, Number, Range(), content ?? TestData.ContentOf(type), "key", IssueDate);

    private static AlanubeOptions WithWebhooks()
    {
        var options = FakeAlanube.Options();

        options.Webhooks = new AlanubeWebhooksOptions { Enabled = true, Url = new Uri("https://kappali.example.test/hooks"), Header = "x-api-key", Secret = "invented-secret" };

        return options;
    }

    /// <summary>
    /// A natural person who buys with accents, an eñe, an ampersand and quotes in the texts, a quantity with decimals, a
    /// withholding and two notes: what the other scenarios leave out.
    /// </summary>
    private static DocumentContent RichContent(ElectronicDocumentType type)
    {
        var buyer = TestData.Buyer("1032456789") with { PersonTypeCode = "2", IdentificationTypeCode = "13", CheckDigit = null, Name = "María José Peña Gómez", FirstName = "María José", LastName = "Peña Gómez", Email = "maria.pena@example.com" };
        var line = new DocumentLine("ADM-301", "Cuota de administración «noviembre» – Apto 301 & parqueadero <P-12> \"cubierto\"", 1.5m, "94", 1_000_000, 0, 1_500_000, [new LineTax("01", "IVA", 1900, 1_500_000, 285_000)], [new LineTax("06", "ReteRenta", 400, 1_500_000, 60_000)]);
        var content = TestData.ContentOf(type) with
        {
            Buyer = buyer,
            Lines = [line],
            Totals = new DocumentTotals("COP", 2, 1_500_000, 0, 285_000, 0, 0, 1_785_000),
            Notes = ["Pago en la portería del conjunto.", "Gracias por su puntualidad – Administración"]
        };

        return content;
    }

    /// <summary>
    /// The scenarios, by name.
    /// </summary>
    public static IReadOnlyDictionary<string, Func<FakeAlanube, Task>> All { get; } = new Dictionary<string, Func<FakeAlanube, Task>>
    {
        ["invoice"] = alanube => Submit(alanube, Document(ElectronicDocumentType.Invoice)),
        ["credit-note"] = alanube => Submit(alanube, Document(ElectronicDocumentType.CreditNote)),
        ["debit-note"] = alanube => Submit(alanube, Document(ElectronicDocumentType.DebitNote)),
        ["pos-ticket"] = alanube => Submit(alanube, Document(ElectronicDocumentType.PosTicket)),
        ["pos-adjustment-note"] = alanube => Submit(alanube, Document(ElectronicDocumentType.PosAdjustmentNote)),
        ["pos-adjustment-note-with-register"] = alanube => Submit(alanube, Document(ElectronicDocumentType.PosAdjustmentNote, TestData.NoteContent() with { PointOfSale = TestData.PointOfSale() })),
        ["pos-ticket-with-discount"] = alanube =>
        {
            var line = TestData.Line() with { DiscountAmount = 150_000, Amount = 1_850_000, Taxes = [new LineTax("01", "IVA", 1900, 1_850_000, 351_500)] };

            return Submit(alanube, Document(ElectronicDocumentType.PosTicket, TestData.PosTicketContent() with { Lines = [line], Totals = TestData.Totals() with { DiscountAmount = 150_000, TaxAmount = 351_500, PayableAmount = 2_201_500 } }));
        },
        ["invoice-with-prepayment"] = alanube => Submit(alanube, Document(ElectronicDocumentType.Invoice, TestData.InvoiceContent() with { Prepayments = [new Prepayment("ANT-1", 500_000, new LocalDate(2026, 11, 1))], Totals = TestData.Totals() with { PrepaymentAmount = 500_000, PayableAmount = 1_880_000 } })),
        ["invoice-line-with-discount"] = alanube =>
        {
            var line = new DocumentLine("SVC-1", "Servicio de prueba", 2, "94", 1_000_000, 500_000, 1_500_000, [new LineTax("01", "IVA", 1900, 1_500_000, 285_000)], []);

            return Submit(alanube, Document(ElectronicDocumentType.Invoice, TestData.InvoiceContent() with { Lines = [line], Totals = new DocumentTotals("COP", 2, 2_000_000, 500_000, 285_000, 0, 0, 1_785_000) }));
        },
        ["invoice-on-credit"] = alanube => Submit(alanube, Document(ElectronicDocumentType.Invoice, TestData.InvoiceContent() with { PaymentMeans = new PaymentMeans("2", "10"), DueDate = new LocalDate(2026, 11, 30) })),
        ["invoice-on-credit-due-before-sending"] = alanube => Submit(alanube, Document(ElectronicDocumentType.Invoice, TestData.InvoiceContent() with { PaymentMeans = new PaymentMeans("2", "10"), DueDate = new LocalDate(2026, 11, 9) })),
        ["invoice-rich"] = alanube => Submit(alanube, Document(ElectronicDocumentType.Invoice, RichContent(ElectronicDocumentType.Invoice))),
        ["credit-note-rich"] = alanube => Submit(alanube, Document(ElectronicDocumentType.CreditNote, RichContent(ElectronicDocumentType.CreditNote))),
        ["pos-ticket-rich"] = alanube => Submit(alanube, Document(ElectronicDocumentType.PosTicket, RichContent(ElectronicDocumentType.PosTicket))),
        ["pos-adjustment-note-rich"] = alanube => Submit(alanube, Document(ElectronicDocumentType.PosAdjustmentNote, RichContent(ElectronicDocumentType.PosAdjustmentNote))),
        ["provision-company"] = alanube =>
        {
            alanube.Answer = request => request.Method == HttpMethod.Get ? (HttpStatusCode.OK, AlanubeAnswers.NoCompanies) : (HttpStatusCode.Created, AlanubeAnswers.Company);

            return alanube.Provider().ProvisionAsync(Issuer(companyId: null), Contact, CancellationToken.None);
        },
        ["provision-company-with-webhooks"] = alanube =>
        {
            alanube.Answer = request => request.Method == HttpMethod.Get ? (HttpStatusCode.OK, AlanubeAnswers.NoCompanies) : (HttpStatusCode.Created, AlanubeAnswers.Company);

            return alanube.Provider(WithWebhooks()).ProvisionAsync(Issuer(companyId: null), Contact, CancellationToken.None);
        },
        ["register-webhooks"] = alanube =>
        {
            alanube.Answer = _ => (HttpStatusCode.OK, AlanubeAnswers.Company);

            return alanube.Provider(WithWebhooks()).RegisterWebhooksAsync(Issuer(), CancellationToken.None);
        },
        ["update-issuer"] = alanube =>
        {
            alanube.Answer = _ => (HttpStatusCode.OK, AlanubeAnswers.Company);

            return alanube.Provider().UpdateIssuerAsync(Issuer() with { TaxRegimeCode = "48", TaxResponsibilities = ["O-13", "O-23"] }, CancellationToken.None);
        },
        ["test-set-invoice"] = alanube => TestSet(alanube, ElectronicDocumentType.Invoice, "invoices"),
        ["test-set-credit-note"] = alanube => TestSet(alanube, ElectronicDocumentType.CreditNote, "invoices"),
        ["test-set-pos"] = alanube => TestSet(alanube, ElectronicDocumentType.PosTicket, "pos")
    };

    /// <summary>
    /// The fingerprint of the webhooks this service registers, which decides when they are registered again.
    /// </summary>
    /// <returns>The fingerprint.</returns>
    public static string? WebhooksFingerprint() => new FakeAlanube().Provider(WithWebhooks()).WebhooksFingerprint;

    /// <summary>
    /// Runs a scenario and returns the bodies it sent, in order.
    /// </summary>
    /// <param name="name">The name of the scenario.</param>
    /// <returns>The bodies sent.</returns>
    public static async Task<List<SentBody>> RunAsync(string name)
    {
        var alanube = new FakeAlanube();

        await All[name](alanube);

        return alanube.Requests.Where(x => x.Body is not null).Select(x => new SentBody(x.Method.Method, x.PathAndQuery, x.Body!, x.IdempotencyKey)).ToList();
    }

    private static async Task Submit(FakeAlanube alanube, ProviderDocument document)
    {
        alanube.Answer = _ => (HttpStatusCode.Created, document.Type is ElectronicDocumentType.PosTicket or ElectronicDocumentType.PosAdjustmentNote ? AlanubeAnswers.PosTicket : AlanubeAnswers.Accepted);

        await alanube.Provider().SubmitAsync(Issuer(), document, CancellationToken.None);
    }

    private static async Task TestSet(FakeAlanube alanube, ElectronicDocumentType type, string kind)
    {
        alanube.Answer = _ => (HttpStatusCode.Created, $$"""{ "testSets": [ { "id": "1", "type": "{{kind}}", "governmentId": "a70562e0-631e-4ceb-aa65-36887b57dc17", "status": "ACCEPTED" } ] }""");

        await alanube.Provider().RunTestSetAsync(Issuer(), type, "a70562e0-631e-4ceb-aa65-36887b57dc17", CancellationToken.None);
    }
}
