using CodeDesignPlus.Net.ValueObjects.Financial;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.Enums;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.ValueObjects;
using NodaTime;
using IssuerEnvironment = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.Enums.IssuerEnvironment;
using IssuerStatus = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.Enums.IssuerStatus;
using Buyer = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.ValueObjects.Buyer;
using DocumentContent = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.ValueObjects.DocumentContent;
using BillingReference = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.ValueObjects.BillingReference;
using PaymentMeans = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.ValueObjects.PaymentMeans;
using LineTax = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.ValueObjects.LineTax;
using Prepayment = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.ValueObjects.Prepayment;
using PointOfSale = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.ValueObjects.PointOfSale;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Tests.Shared;

/// <summary>
/// Invented data shared by the tests: no tax id, email or phone belongs to anyone.
/// </summary>
public static class TestData
{
    public static readonly Guid Tenant = Guid.Parse("aa000000-0000-4000-8000-000000000001");

    public static readonly Guid User = Guid.Parse("aa000000-0000-4000-8000-000000000002");

    public static readonly Guid SystemUser = Guid.Parse("aa000000-0000-4000-8000-000000000003");

    public static readonly Guid PlatformTenant = PlatformScope.Tenant;

    public static readonly Instant Now = Instant.FromUtc(2026, 11, 4, 15, 0);

    public static PostalAddress Address() => new("Calle 1 # 2-3", "CO", "Colombia", "11", "Bogota", "11001", "Bogota", "110111");

    public static Buyer Buyer(string identification = "900000001") => new("1", "31", identification, CheckDigitRules().Compute(identification)?.ToString(), "Comprador de Prueba SAS", null, null, "comprador@example.com", "3000000000", "ZZ", ["R-99-PN"], Address());

    /// <summary>
    /// Two units of 10.000,00 with 19 % VAT: 20.000,00 gross and 3.800,00 of tax, in minor units of a currency with two decimals.
    /// </summary>
    public static DocumentLine Line() => new("SVC-1", "Servicio de prueba", 2, "94", 1_000_000, 0, 2_000_000, [new LineTax("01", "IVA", 1900, 2_000_000, 380_000)], []);

    public static DocumentTotals Totals() => new("COP", 2, 2_000_000, 0, 380_000, 0, 0, 2_380_000);

    public static DocumentContent InvoiceContent(string identification = "900000001") => new(Buyer(identification), [Line()], Totals(), [], new PaymentMeans("1", "10"), null, [], null, null);

    /// <summary>
    /// A cash register with its six texts, as a point of sale ticket needs it.
    /// </summary>
    public static PointOfSale PointOfSale() => new("REG-001", "Standard", "Punto de Prueba", "Calle 9 # 8-7", "Cajera de Prueba", "SALE-0001");

    public static DocumentContent PosTicketContent(string identification = "900000001") => InvoiceContent(identification) with { PointOfSale = PointOfSale() };

    /// <summary>
    /// The content a document of a type needs to be valid: the register in a ticket and the reference in a note.
    /// </summary>
    public static DocumentContent ContentOf(ElectronicDocumentType type) => type == ElectronicDocumentType.PosTicket ? PosTicketContent() : DocumentContent.IsNote(type) ? NoteContent() : InvoiceContent();

    public static BillingReference ExternalReference() => new(null, "SETP", 990000001, "cufe-of-the-corrected-invoice", new LocalDate(2026, 11, 1));

    public static DocumentContent NoteContent() => InvoiceContent() with { BillingReference = ExternalReference(), CorrectionConceptCode = "2" };

    public static IssuerFiscalData FiscalData() => new("CO", "31", "900000002-1", "Emisor de Prueba SAS", "1", "48", ["O-13"], Address(), "emisor@example.com", "3000000001", "America/Bogota");

    /// <summary>
    /// The rules of the check digit as the deployment configures them: the type <c>31</c> carries one, computed with the
    /// weights of its tax authority.
    /// </summary>
    public static CheckDigitRules CheckDigitRules() => new(["31"], [3, 7, 13, 17, 19, 23, 29, 37, 41, 43, 47, 53, 59, 67, 71]);

    public static IssuerMandate Mandate() => new("1.0", Now, User, null);

    /// <summary>
    /// A plan like the contract with Alanube: 3,000 documents a month and the overage by tiers, in centavos of COP, in the
    /// calendar of Bogota.
    /// </summary>
    public static ProviderPlanTerms PlanTerms(LocalDate? validFrom = null, LocalDate? validUntil = null, int expiryNoticeDays = 30) => new(
        3_000,
        "America/Bogota",
        validFrom ?? new LocalDate(2026, 11, 1),
        validUntil ?? new LocalDate(2027, 11, 1),
        [new(200_000, Money.FromLong(1_400, "COP")), new(500_000, Money.FromLong(1_000, "COP")), new(1_000_000, Money.FromLong(600, "COP")), new(null, Money.FromLong(400, "COP"))],
        [70, 90, 100],
        expiryNoticeDays);

    /// <summary>
    /// The registered plan of a provider, with <see cref="PlanTerms"/>.
    /// </summary>
    public static ProviderPlanAggregate ProviderPlan(string provider = "Simulated", LocalDate? validFrom = null, LocalDate? validUntil = null, int expiryNoticeDays = 30) => ProviderPlanAggregate.Register(provider, PlanTerms(validFrom, validUntil, expiryNoticeDays), User, Now);

    public static IssuerAggregate RegisteredIssuer(string provider = "Simulated", Guid? tenant = null) => IssuerAggregate.Register(tenant ?? Tenant, FiscalData(), provider, User, CheckDigitRules());

    public static IssuerAggregate EnabledIssuer(string provider = "Simulated", Guid? tenant = null)
    {
        var issuer = RegisteredIssuer(provider, tenant);

        issuer.AcceptMandate(Mandate(), User);
        issuer.Enable(IssuerEnvironment.Test, false, User);
        issuer.GetAndClearEvents();

        return issuer;
    }

    public static NumberingResolution Resolution(ElectronicDocumentType type = ElectronicDocumentType.Invoice, string prefix = "SETP", long from = 990000000, long to = 995000000) => new(type, "18760000001", "technical-key-of-test", prefix, from, to, new LocalDate(2026, 1, 1), new LocalDate(2027, 12, 31));

    public static NumberingRangeAggregate Range(IssuerAggregate issuer, ElectronicDocumentType type = ElectronicDocumentType.Invoice, long from = 990000000, long to = 995000000) => NumberingRangeAggregate.Create(issuer.Tenant, issuer.Id, Resolution(type, from: from, to: to), NumberingSource.Platform, User);

    public static ElectronicDocumentAggregate Document(Guid? id = null, ElectronicDocumentType type = ElectronicDocumentType.Invoice, DocumentContent? content = null, Guid? precededBy = null, Guid? tenant = null)
    {
        var owner = tenant ?? Tenant;

        var document = ElectronicDocumentAggregate.Create(id ?? Guid.NewGuid(), owner, IssuerAggregate.IdFor(owner), type, "orders:order:1", content ?? ContentOf(type), precededBy, Now, User);

        document.GetAndClearEvents();

        return document;
    }
}
