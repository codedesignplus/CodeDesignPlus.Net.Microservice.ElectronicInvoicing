using CodeDesignPlus.Net.Core.Abstractions.Attributes;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.ElectronicDocument.DataTransferObjects;

/// <summary>
/// What the service shows of an electronic document. The amounts are in minor units of its currency.
/// </summary>
public class ElectronicDocumentDto : IDtoBase
{
    /// <summary>
    /// The identifier of the electronic document, the one the process that issued it gave.
    /// </summary>
    /// <example>d7a3e5c1-2f4b-4e8a-9c6d-1b0f3e7a5c92</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// The tenant that issues the document. The documents of the platform carry the tenant reserved for the platform.
    /// </summary>
    /// <example>b1e4c2d8-7a3f-4e19-8c6d-5f2a9e0b3c71</example>
    public Guid Tenant { get; set; }

    /// <summary>
    /// Whether it belongs to the platform's issuer and not to a tenant.
    /// </summary>
    /// <example>false</example>
    public bool PlatformIssuer { get; set; }

    /// <summary>
    /// The identifier of the issuer.
    /// </summary>
    /// <example>6f1c2a40-3b7e-4d1a-9c55-2e8b7d4f9a10</example>
    public Guid IssuerId { get; set; }

    /// <summary>
    /// The type of the document.
    /// </summary>
    public ElectronicDocumentType Type { get; set; }

    /// <summary>
    /// The reference the process that issued it gave, such as the number of the sale or the collection.
    /// </summary>
    /// <example>FAC-2026-000187</example>
    public string Reference { get; set; } = null!;

    /// <summary>
    /// The status of the document.
    /// </summary>
    public ElectronicDocumentStatus Status { get; set; }

    /// <summary>
    /// The prefix of the number, once it has one.
    /// </summary>
    /// <example>FEAL</example>
    public string? Prefix { get; set; }

    /// <summary>
    /// The consecutive of the number, once it has one.
    /// </summary>
    /// <example>187</example>
    [NotMoney]
    public long? Consecutive { get; set; }

    /// <summary>
    /// The CUFE (the CUDE in the notes and the point of sale), once the tax authority validates the document.
    /// </summary>
    /// <example>a4f7b9c2e1d3f5a7b9c1e3d5f7a9b1c3e5d7f9a1b3c5e7d9f1a3b5c7e9d1f3a5b7c9e1d3f5a7b9c1e3d5f7a9b1c3e5d7</example>
    public string? Cufe { get; set; }

    /// <summary>
    /// The issue date the provider put on the document.
    /// </summary>
    /// <example>2026-11-20</example>
    public LocalDate? IssueDate { get; set; }

    /// <summary>
    /// When the tax authority validated it.
    /// </summary>
    /// <example>2026-11-20T15:32:10Z</example>
    public Instant? ValidatedAt { get; set; }

    /// <summary>
    /// Who rejected it and why, as it came, while it is rejected.
    /// </summary>
    public DocumentRejection? Rejection { get; set; }

    /// <summary>
    /// The signed XML, as a reference to the file storage.
    /// </summary>
    public StoredFile? Xml { get; set; }

    /// <summary>
    /// The attached document with the answer of the tax authority, as a reference to the file storage.
    /// </summary>
    public StoredFile? AttachedDocument { get; set; }

    /// <summary>
    /// The graphic representation (the PDF), as a reference to the file storage.
    /// </summary>
    public StoredFile? Pdf { get; set; }

    /// <summary>
    /// Whether the tax authority is not answering and the provider keeps it in contingency.
    /// </summary>
    /// <example>false</example>
    public bool Contingency { get; set; }

    /// <summary>
    /// The last status the provider gave, as it came.
    /// </summary>
    /// <example>SENT/ACCEPTED</example>
    public string? ProviderStatus { get; set; }

    /// <summary>
    /// How many sends or checks it took.
    /// </summary>
    /// <example>1</example>
    public int Attempts { get; set; }

    /// <summary>
    /// When it is looked at again.
    /// </summary>
    /// <example>2026-11-20T15:37:10Z</example>
    public Instant? NextCheckAt { get; set; }

    /// <summary>
    /// What happened the last time it was looked at.
    /// </summary>
    /// <example>files-stored</example>
    public string? LastCheckOutcome { get; set; }

    /// <summary>
    /// When it ran out of retries, while it waits for someone to retry it.
    /// </summary>
    public Instant? StalledAt { get; set; }

    /// <summary>
    /// Whether it is validated and its files are still being asked for, because its XML is not kept yet.
    /// </summary>
    /// <example>false</example>
    public bool FilesPending { get; set; }

    /// <summary>
    /// When its files ran out of retries without being kept, while it waits for someone to retry it.
    /// </summary>
    public Instant? FilesStalledAt { get; set; }

    /// <summary>
    /// The document that must be validated before this one is sent.
    /// </summary>
    public Guid? PrecededBy { get; set; }

    /// <summary>
    /// What the document says.
    /// </summary>
    public DocumentContent Content { get; set; } = null!;

    /// <summary>
    /// When the document was created.
    /// </summary>
    /// <example>2026-11-20T15:31:58Z</example>
    public Instant CreatedAt { get; set; }

    /// <summary>
    /// The document as the service shows it.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The DTO.</returns>
    /// <remarks>
    /// Field by field on purpose: a mapping by convention would publish by itself whatever a later member of the
    /// aggregate is called.
    /// </remarks>
    public static ElectronicDocumentDto From(ElectronicDocumentAggregate document) => new()
    {
        Id = document.Id,
        Tenant = document.Tenant,
        PlatformIssuer = PlatformScope.Owns(document.Tenant),
        IssuerId = document.IssuerId,
        Type = document.Type,
        Reference = document.Reference,
        Status = document.Status,
        Prefix = document.Number?.Prefix,
        Consecutive = document.Number?.Consecutive,
        Cufe = document.Cufe,
        IssueDate = document.IssueDate,
        ValidatedAt = document.ValidatedAt,
        Rejection = document.Rejection,
        Xml = document.Files?.Xml,
        AttachedDocument = document.Files?.AttachedDocument,
        Pdf = document.Files?.Pdf,
        Contingency = document.Contingency,
        ProviderStatus = document.ProviderStatus,
        Attempts = document.Attempts,
        NextCheckAt = document.NextCheckAt,
        LastCheckOutcome = document.LastCheckOutcome,
        StalledAt = document.StalledAt,
        FilesPending = document.FilesPending,
        FilesStalledAt = document.FilesStalledAt,
        PrecededBy = document.PrecededBy,
        Content = document.Content,
        CreatedAt = document.CreatedAt
    };
}

/// <summary>
/// An electronic document as it stands after it is issued or retried. The answer of the tax authority arrives later:
/// read the document to follow it.
/// </summary>
/// <param name="Id">The identifier of the electronic document.</param>
/// <param name="Status">Its status.</param>
/// <param name="Prefix">The prefix of its number, when it already has one, such as <c>FEAL</c>.</param>
/// <param name="Consecutive">The consecutive of its number, when it already has one, such as <c>187</c>.</param>
public sealed record IssuedDocumentDto(Guid Id, ElectronicDocumentStatus Status, string? Prefix, long? Consecutive)
{
    /// <summary>
    /// The answer for a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The answer.</returns>
    public static IssuedDocumentDto From(ElectronicDocumentAggregate document) => new(document.Id, document.Status, document.Number?.Prefix, document.Number?.Consecutive);
}
