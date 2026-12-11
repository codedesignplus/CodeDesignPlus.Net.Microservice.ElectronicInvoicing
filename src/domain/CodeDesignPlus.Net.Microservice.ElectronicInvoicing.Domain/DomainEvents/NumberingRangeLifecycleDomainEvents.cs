namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.DomainEvents;

/// <summary>
/// What a correction of a numbering range touches, before or after it.
/// </summary>
/// <param name="HasTechnicalKey">Whether it has its technical key. The key itself never travels in an event.</param>
/// <param name="From">The first number authorized.</param>
/// <param name="To">The last number authorized.</param>
/// <param name="Next">The next number to give.</param>
/// <param name="ValidFrom">The first day of the validity, in the time zone of the issuer.</param>
/// <param name="ValidUntil">The last day of the validity, in the time zone of the issuer.</param>
public sealed record NumberingRangeCorrection(bool HasTechnicalKey, long From, long To, long Next, LocalDate ValidFrom, LocalDate ValidUntil);

/// <summary>
/// A numbering range registered with a wrong value was corrected by hand: its technical key, its numbers or its
/// validity. It keeps what it was, so the correction can be audited; the resolution as it stands now is announced with
/// <see cref="NumberingRangeRegisteredDomainEvent"/>.
/// </summary>
/// <param name="aggregateId">The id of the range.</param>
/// <param name="tenant">The tenant of the issuer; the reserved tenant of the platform when <paramref name="platformIssuer"/> is set.</param>
/// <param name="platformIssuer">Whether the range is of the platform's own issuer and not of a tenant.</param>
/// <param name="issuerId">The id of the issuer.</param>
/// <param name="documentType">The type of document the range numbers.</param>
/// <param name="prefix">The prefix authorized.</param>
/// <param name="resolutionNumber">The number of the resolution.</param>
/// <param name="before">What the range was.</param>
/// <param name="after">What the range is now.</param>
/// <param name="correctedBy">Who corrected it.</param>
/// <param name="eventId">The id of the event.</param>
/// <param name="occurredAt">When the event occurred.</param>
/// <param name="metadata">The metadata of the event.</param>
[EventKey<NumberingRangeAggregate>(1, "NumberingRangeCorrectedDomainEvent")]
public sealed class NumberingRangeCorrectedDomainEvent(
    Guid aggregateId,
    Guid tenant,
    bool platformIssuer,
    Guid issuerId,
    ElectronicDocumentType documentType,
    string prefix,
    string resolutionNumber,
    NumberingRangeCorrection before,
    NumberingRangeCorrection after,
    Guid correctedBy,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata)
{
    /// <summary>
    /// Tenant of the issuer; the reserved tenant of the platform for the platform's issuer.
    /// </summary>
    public Guid Tenant { get; } = tenant;

    /// <summary>
    /// Whether the range is of the platform's own issuer and not of a tenant.
    /// </summary>
    public bool PlatformIssuer { get; } = platformIssuer;

    /// <summary>
    /// The id of the issuer.
    /// </summary>
    public Guid IssuerId { get; } = issuerId;

    /// <summary>
    /// The type of document the range numbers.
    /// </summary>
    public ElectronicDocumentType DocumentType { get; } = documentType;

    /// <summary>
    /// The prefix authorized.
    /// </summary>
    public string Prefix { get; } = prefix;

    /// <summary>
    /// The number of the resolution.
    /// </summary>
    public string ResolutionNumber { get; } = resolutionNumber;

    /// <summary>
    /// What the range was.
    /// </summary>
    public NumberingRangeCorrection Before { get; } = before;

    /// <summary>
    /// What the range is now.
    /// </summary>
    public NumberingRangeCorrection After { get; } = after;

    /// <summary>
    /// Who corrected it.
    /// </summary>
    public Guid CorrectedBy { get; } = correctedBy;
}

/// <summary>
/// A numbering range was taken out of use: it gives no more numbers until it is activated again.
/// </summary>
/// <param name="aggregateId">The id of the range.</param>
/// <param name="tenant">The tenant of the issuer; the reserved tenant of the platform when <paramref name="platformIssuer"/> is set.</param>
/// <param name="platformIssuer">Whether the range is of the platform's own issuer and not of a tenant.</param>
/// <param name="issuerId">The id of the issuer.</param>
/// <param name="documentType">The type of document the range numbers.</param>
/// <param name="prefix">The prefix authorized.</param>
/// <param name="resolutionNumber">The number of the resolution.</param>
/// <param name="deactivatedBy">Who deactivated it.</param>
/// <param name="eventId">The id of the event.</param>
/// <param name="occurredAt">When the event occurred.</param>
/// <param name="metadata">The metadata of the event.</param>
[EventKey<NumberingRangeAggregate>(1, "NumberingRangeDeactivatedDomainEvent")]
public sealed class NumberingRangeDeactivatedDomainEvent(
    Guid aggregateId,
    Guid tenant,
    bool platformIssuer,
    Guid issuerId,
    ElectronicDocumentType documentType,
    string prefix,
    string resolutionNumber,
    Guid deactivatedBy,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata)
{
    /// <summary>
    /// Tenant of the issuer; the reserved tenant of the platform for the platform's issuer.
    /// </summary>
    public Guid Tenant { get; } = tenant;

    /// <summary>
    /// Whether the range is of the platform's own issuer and not of a tenant.
    /// </summary>
    public bool PlatformIssuer { get; } = platformIssuer;

    /// <summary>
    /// The id of the issuer.
    /// </summary>
    public Guid IssuerId { get; } = issuerId;

    /// <summary>
    /// The type of document the range numbers.
    /// </summary>
    public ElectronicDocumentType DocumentType { get; } = documentType;

    /// <summary>
    /// The prefix authorized.
    /// </summary>
    public string Prefix { get; } = prefix;

    /// <summary>
    /// The number of the resolution.
    /// </summary>
    public string ResolutionNumber { get; } = resolutionNumber;

    /// <summary>
    /// Who deactivated it.
    /// </summary>
    public Guid DeactivatedBy { get; } = deactivatedBy;
}

/// <summary>
/// A numbering range that was deactivated is in use again, with the next number it had.
/// </summary>
/// <param name="aggregateId">The id of the range.</param>
/// <param name="tenant">The tenant of the issuer; the reserved tenant of the platform when <paramref name="platformIssuer"/> is set.</param>
/// <param name="platformIssuer">Whether the range is of the platform's own issuer and not of a tenant.</param>
/// <param name="issuerId">The id of the issuer.</param>
/// <param name="documentType">The type of document the range numbers.</param>
/// <param name="prefix">The prefix authorized.</param>
/// <param name="resolutionNumber">The number of the resolution.</param>
/// <param name="activatedBy">Who activated it.</param>
/// <param name="eventId">The id of the event.</param>
/// <param name="occurredAt">When the event occurred.</param>
/// <param name="metadata">The metadata of the event.</param>
[EventKey<NumberingRangeAggregate>(1, "NumberingRangeActivatedDomainEvent")]
public sealed class NumberingRangeActivatedDomainEvent(
    Guid aggregateId,
    Guid tenant,
    bool platformIssuer,
    Guid issuerId,
    ElectronicDocumentType documentType,
    string prefix,
    string resolutionNumber,
    Guid activatedBy,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata)
{
    /// <summary>
    /// Tenant of the issuer; the reserved tenant of the platform for the platform's issuer.
    /// </summary>
    public Guid Tenant { get; } = tenant;

    /// <summary>
    /// Whether the range is of the platform's own issuer and not of a tenant.
    /// </summary>
    public bool PlatformIssuer { get; } = platformIssuer;

    /// <summary>
    /// The id of the issuer.
    /// </summary>
    public Guid IssuerId { get; } = issuerId;

    /// <summary>
    /// The type of document the range numbers.
    /// </summary>
    public ElectronicDocumentType DocumentType { get; } = documentType;

    /// <summary>
    /// The prefix authorized.
    /// </summary>
    public string Prefix { get; } = prefix;

    /// <summary>
    /// The number of the resolution.
    /// </summary>
    public string ResolutionNumber { get; } = resolutionNumber;

    /// <summary>
    /// Who activated it.
    /// </summary>
    public Guid ActivatedBy { get; } = activatedBy;
}
