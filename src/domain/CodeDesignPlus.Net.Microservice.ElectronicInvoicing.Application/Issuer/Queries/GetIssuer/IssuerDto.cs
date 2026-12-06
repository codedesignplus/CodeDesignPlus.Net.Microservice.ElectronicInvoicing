using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Providers;
using CodeDesignPlus.Net.Core.Abstractions.Attributes;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Issuer.Queries.GetIssuer;

/// <summary>
/// What the service shows of an issuer. It never carries a credential: only the last four characters of each.
/// </summary>
public class IssuerDto : IDtoBase
{
    /// <summary>
    /// The identifier of the issuer.
    /// </summary>
    /// <example>6f1c2a40-3b7e-4d1a-9c55-2e8b7d4f9a10</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// The tenant of the issuer. The platform's issuer carries the tenant reserved for the platform.
    /// </summary>
    /// <example>b1e4c2d8-7a3f-4e19-8c6d-5f2a9e0b3c71</example>
    public Guid Tenant { get; set; }

    /// <summary>
    /// Whether it belongs to the platform's issuer and not to a tenant.
    /// </summary>
    /// <example>false</example>
    public bool PlatformIssuer { get; set; }

    /// <summary>
    /// The country, as an ISO 3166-1 alpha-2 code.
    /// </summary>
    /// <example>CO</example>
    public string Country { get; set; } = null!;

    /// <summary>
    /// The type of identification, as a code of the list of the tax authority.
    /// </summary>
    /// <example>31</example>
    public string TaxIdTypeCode { get; set; } = null!;

    /// <summary>
    /// The tax identification number, with its check digit after a hyphen.
    /// </summary>
    /// <example>901458213-7</example>
    public string TaxId { get; set; } = null!;

    /// <summary>
    /// The legal name.
    /// </summary>
    /// <example>Conjunto Residencial Los Almendros P.H.</example>
    public string LegalName { get; set; } = null!;

    /// <summary>
    /// The type of person, as a code of the options of the issuer.
    /// </summary>
    /// <example>1</example>
    public string PersonTypeCode { get; set; } = null!;

    /// <summary>
    /// The tax regime, as a code of the options of the issuer.
    /// </summary>
    /// <example>49</example>
    public string TaxRegimeCode { get; set; } = null!;

    /// <summary>
    /// The fiscal responsibilities, as codes of the options of the issuer.
    /// </summary>
    /// <example>["R-99-PN"]</example>
    public List<string> TaxResponsibilities { get; set; } = [];

    /// <summary>
    /// The fiscal address.
    /// </summary>
    public PostalAddress Address { get; set; } = null!;

    /// <summary>
    /// The email of the issuer.
    /// </summary>
    /// <example>facturacion@losalmendros.com.co</example>
    public string Email { get; set; } = null!;

    /// <summary>
    /// The phone of the issuer.
    /// </summary>
    /// <example>6017451200</example>
    public string Phone { get; set; } = null!;

    /// <summary>
    /// The time zone of the issuer, as an IANA identifier.
    /// </summary>
    /// <example>America/Bogota</example>
    public string TimeZoneId { get; set; } = null!;

    /// <summary>
    /// The technology provider it issues with.
    /// </summary>
    /// <example>Alanube</example>
    public string Provider { get; set; } = null!;

    /// <summary>
    /// Whether its provider is a test one: its documents never reach the tax authority and have no fiscal validity.
    /// </summary>
    /// <example>false</example>
    public bool TestProvider { get; set; }

    /// <summary>
    /// The providers the issuer may choose: the ones of its country, the default first, and then the test ones when its
    /// tenant has the permission.
    /// </summary>
    /// <example>["Alanube"]</example>
    public List<string> AvailableProviders { get; set; } = [];

    /// <summary>
    /// Whether the issuer already exists in its provider.
    /// </summary>
    /// <example>true</example>
    public bool Provisioned { get; set; }

    /// <summary>
    /// The enablement.
    /// </summary>
    public IssuerStatus Status { get; set; }

    /// <summary>
    /// Where its documents go.
    /// </summary>
    public IssuerEnvironment Environment { get; set; }

    /// <summary>
    /// The test set of the enablement tests.
    /// </summary>
    /// <example>a70562e0-631e-4ceb-aa65-36887b57dc17</example>
    public string? TestSetId { get; set; }

    /// <summary>
    /// The version of the mandate accepted, if any.
    /// </summary>
    /// <example>1.0</example>
    public string? MandateVersion { get; set; }

    /// <summary>
    /// When the mandate was accepted.
    /// </summary>
    /// <example>2026-11-18T14:05:42Z</example>
    public Instant? MandateAcceptedAt { get; set; }

    /// <summary>
    /// The user who accepted the mandate.
    /// </summary>
    /// <example>4c9e1f27-8b3a-4d6e-a2f5-7e0c3b9d1a48</example>
    public Guid? MandateAcceptedBy { get; set; }

    /// <summary>
    /// The signed mandate, as a reference to the file storage.
    /// </summary>
    public StoredFile? MandateFile { get; set; }

    /// <summary>
    /// The code of the error that says why the issuer is suspended, while it is.
    /// </summary>
    public string? SuspensionReasonCode { get; set; }

    /// <summary>
    /// Whether it can send documents now. An issuer with a test provider cannot while its tenant has no permission.
    /// </summary>
    /// <example>true</example>
    public bool CanIssue { get; set; }

    /// <summary>
    /// What its provider can do; null when the provider is not available.
    /// </summary>
    public CapabilitiesDto? Capabilities { get; set; }

    /// <summary>
    /// Its quota of documents.
    /// </summary>
    public QuotaDto Quota { get; set; } = null!;

    /// <summary>
    /// What the issuer has and what it must have today, when its tax regime or its fiscal responsibilities differ from
    /// the fiscal profile the platform manages for its tenant; null when they match or there is no profile in force.
    /// </summary>
    public FiscalProfileMismatchDto? FiscalProfileMismatch { get; set; }

    /// <summary>
    /// The code of the error that says why the provider refused the last change of the fiscal data the issuer must
    /// follow; null while the provider has them. While it is set the issuer does not issue.
    /// </summary>
    public string? FiscalDataRejectionCode { get; set; }

    /// <summary>
    /// The issuer as the service shows it.
    /// </summary>
    /// <param name="issuer">The issuer.</param>
    /// <param name="capabilities">What its provider can do.</param>
    /// <param name="quota">Its quota, if it has one.</param>
    /// <param name="provider">What the configuration and the permission of its tenant say of its provider.</param>
    /// <param name="now">The current instant.</param>
    /// <param name="alertPercentages">The percentages of use at which the tenant is warned of its quota.</param>
    /// <param name="target">What the issuer must have today by the history of its tenant; null without one in force.</param>
    /// <returns>The DTO.</returns>
    public static IssuerDto From(IssuerAggregate issuer, ProviderCapabilities? capabilities, DocumentQuotaAggregate? quota, IssuerProviderDto provider, Instant now, IEnumerable<int> alertPercentages, FiscalDataTarget? target = null) => new()
    {
        FiscalProfileMismatch = target is null || target.IsMetBy(issuer) ? null : new FiscalProfileMismatchDto(new FiscalProfileSideDto(issuer.TaxRegimeCode, [.. issuer.TaxResponsibilities]), FiscalProfileSideDto.From(target)),
        FiscalDataRejectionCode = issuer.FiscalDataRejectionCode,
        Id = issuer.Id,
        Tenant = issuer.Tenant,
        PlatformIssuer = PlatformScope.Owns(issuer.Tenant),
        Country = issuer.Country,
        TaxIdTypeCode = issuer.TaxIdTypeCode,
        TaxId = issuer.TaxId,
        LegalName = issuer.LegalName,
        PersonTypeCode = issuer.PersonTypeCode,
        TaxRegimeCode = issuer.TaxRegimeCode,
        TaxResponsibilities = [.. issuer.TaxResponsibilities],
        Address = issuer.Address,
        Email = issuer.Email,
        Phone = issuer.Phone,
        TimeZoneId = issuer.TimeZoneId,
        Provider = issuer.Provider,
        TestProvider = provider.TestProvider,
        AvailableProviders = [.. provider.Available],
        Provisioned = !string.IsNullOrWhiteSpace(issuer.ProviderIssuerId),
        Status = issuer.Status,
        Environment = issuer.Environment,
        TestSetId = issuer.TestSetId,
        MandateVersion = issuer.Mandate?.Version,
        MandateAcceptedAt = issuer.Mandate?.AcceptedAt,
        MandateAcceptedBy = issuer.Mandate?.AcceptedBy,
        MandateFile = issuer.Mandate?.File,
        SuspensionReasonCode = issuer.SuspensionReasonCode,
        CanIssue = issuer.CanIssue && capabilities is not null && provider.Allowed,
        Capabilities = capabilities is null ? null : CapabilitiesDto.From(capabilities),
        Quota = QuotaDto.From(quota, now, alertPercentages)
    };
}

/// <summary>
/// What the configuration and the permission of the tenant say of the provider of an issuer.
/// </summary>
/// <param name="Available">The providers the issuer may choose, the default first.</param>
/// <param name="TestProvider">Whether its provider is a test one.</param>
/// <param name="Allowed">Whether the issuer may issue with its provider now: false for a test provider whose permission is not granted.</param>
public record IssuerProviderDto(IReadOnlyList<string> Available, bool TestProvider, bool Allowed);

/// <summary>
/// What the provider of an issuer can do, as the screens need it.
/// </summary>
public class CapabilitiesDto
{
    /// <summary>
    /// The types of document it issues.
    /// </summary>
    public List<ElectronicDocumentType> DocumentTypes { get; set; } = [];

    /// <summary>
    /// Who gives the numbers.
    /// </summary>
    public NumberingMode Numbering { get; set; }

    /// <summary>
    /// Whether the test set is sent through the API.
    /// </summary>
    /// <example>true</example>
    public bool HabilitationByApi { get; set; }

    /// <summary>
    /// Whether an invoice can carry prepayments.
    /// </summary>
    /// <example>true</example>
    public bool SupportsPrepayments { get; set; }

    /// <summary>
    /// Whether a note can correct a document issued elsewhere.
    /// </summary>
    /// <example>true</example>
    public bool ExternalBillingReference { get; set; }

    /// <summary>
    /// How the result arrives.
    /// </summary>
    public StatusUpdatesMode StatusUpdates { get; set; }

    /// <summary>
    /// Whether the issue date sent is the one the document carries; when false the provider puts the day it receives it,
    /// and the caller adopts the date of the validated document.
    /// </summary>
    /// <example>false</example>
    public bool IssuerSetsIssueDate { get; set; }

    /// <summary>
    /// The capabilities as the screens need them.
    /// </summary>
    /// <param name="capabilities">The capabilities.</param>
    /// <returns>The DTO.</returns>
    public static CapabilitiesDto From(ProviderCapabilities capabilities) => new()
    {
        DocumentTypes = [.. capabilities.DocumentTypes.Order()],
        Numbering = capabilities.Numbering,
        HabilitationByApi = capabilities.HabilitationByApi,
        SupportsPrepayments = capabilities.SupportsPrepayments,
        ExternalBillingReference = capabilities.ExternalBillingReference,
        StatusUpdates = capabilities.StatusUpdates,
        IssuerSetsIssueDate = capabilities.IssuerSetsIssueDate
    };
}

/// <summary>
/// The quota of documents of an issuer as it stands now.
/// </summary>
public class QuotaDto
{
    /// <summary>
    /// Documents allowed in the period.
    /// </summary>
    /// <example>500</example>
    [NotMoney]
    public long Limit { get; set; }

    /// <summary>
    /// Documents used in the period.
    /// </summary>
    /// <example>37</example>
    [NotMoney]
    public long Used { get; set; }

    /// <summary>
    /// Documents an invoice or a ticket can still use now; the notes always go.
    /// </summary>
    /// <example>463</example>
    [NotMoney]
    public long Remaining { get; set; }

    /// <summary>
    /// When the period started.
    /// </summary>
    /// <example>2026-11-01T05:00:00Z</example>
    public Instant? PeriodStart { get; set; }

    /// <summary>
    /// When the period ends.
    /// </summary>
    /// <example>2026-12-01T05:00:00Z</example>
    public Instant? PeriodEnd { get; set; }

    /// <summary>
    /// The percentages of use at which the tenant is warned, in ascending order, so a screen says the quota runs low by
    /// the same measure the service warns with.
    /// </summary>
    /// <example>[70, 90, 100]</example>
    public List<int> AlertPercentages { get; set; } = [];

    /// <summary>
    /// The quota as it stands now.
    /// </summary>
    /// <param name="quota">The quota, if the issuer has one.</param>
    /// <param name="now">The current instant.</param>
    /// <param name="alertPercentages">The percentages of use at which the tenant is warned.</param>
    /// <returns>The DTO; all zero without a quota, but with the percentages.</returns>
    public static QuotaDto From(DocumentQuotaAggregate? quota, Instant now, IEnumerable<int> alertPercentages)
    {
        var alerts = alertPercentages.Distinct().Order().ToList();

        if (quota is null)
        {
            return new QuotaDto { AlertPercentages = alerts };
        }

        var remaining = quota.RemainingAt(now);
        var renewed = quota.PeriodEnd is { } end && now >= end && quota.RenewedUntil > end;

        return new QuotaDto
        {
            Limit = quota.Limit,
            Used = renewed ? 0 : quota.Used,
            Remaining = remaining,
            PeriodStart = renewed ? quota.PeriodEnd : quota.PeriodStart,
            PeriodEnd = quota.PeriodEndAt(now),
            AlertPercentages = alerts
        };
    }
}

/// <summary>
/// The tax regime and the fiscal responsibilities of one side: the issuer as it is, or what it must have.
/// </summary>
/// <param name="TaxRegimeCode">Code of the tax regime.</param>
/// <param name="TaxResponsibilities">Codes of every fiscal responsibility.</param>
public sealed record FiscalProfileSideDto(string TaxRegimeCode, List<string> TaxResponsibilities)
{
    /// <summary>
    /// What an issuer must have.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <returns>The DTO.</returns>
    public static FiscalProfileSideDto From(FiscalDataTarget target) => new(target.TaxRegimeCode, [.. target.TaxResponsibilities]);
}

/// <summary>
/// The difference between the issuer and the history of fiscal data managed from outside it.
/// </summary>
/// <param name="Issuer">What the issuer has.</param>
/// <param name="FiscalProfile">What it must have today.</param>
public sealed record FiscalProfileMismatchDto(FiscalProfileSideDto Issuer, FiscalProfileSideDto FiscalProfile);
