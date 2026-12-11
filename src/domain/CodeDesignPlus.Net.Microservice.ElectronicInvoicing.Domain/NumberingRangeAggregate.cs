namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain;

/// <summary>
/// A numbering resolution of the tax authority for an issuer and a type of document: its prefix, its range, its
/// validity and the next consecutive.
/// </summary>
/// <remarks>
/// Two documents created at once reserve their numbers on the same range, hence <see cref="IVersionedAggregate"/>: the
/// second one conflicts, reads again and takes the next number, so no number is given twice. When the provider numbers,
/// the range is an informative mirror and is never consumed.
/// <para>
/// Its id derives from the issuer, the type, the prefix and the resolution, so synchronizing it again from the provider
/// finds the same range.
/// </para>
/// </remarks>
public class NumberingRangeAggregate(Guid id) : AggregateRootBase(id), IVersionedAggregate
{
    /// <summary>
    /// Namespace of the ids derived from the resolution. Changing it would orphan every stored range.
    /// </summary>
    private static readonly Guid IdNamespace = Guid.Parse("9b2e47d1-0c6f-4e38-a5d2-71f8e3b6c914");

    /// <summary>
    /// The longest prefix: four letters or digits. The tax authority admits no special characters in a prefix and the
    /// providers take up to four in an invoice and a ticket; the callers write their own prefixes to the same rule, so a
    /// number they give always fits a range registered here.
    /// </summary>
    public const int MaxPrefixLength = 4;

    /// <inheritdoc/>
    public long Version { get; private set; }

    /// <summary>
    /// Tenant of the issuer.
    /// </summary>
    public Guid Tenant { get; private set; }

    /// <summary>
    /// The id of the issuer.
    /// </summary>
    public Guid IssuerId { get; private set; }

    /// <summary>
    /// The type of document the range numbers.
    /// </summary>
    public ElectronicDocumentType DocumentType { get; private set; }

    /// <summary>
    /// The number of the resolution.
    /// </summary>
    public string ResolutionNumber { get; private set; } = null!;

    /// <summary>
    /// The technical key of the resolution, which goes into the CUFE.
    /// </summary>
    public string? TechnicalKey { get; private set; }

    /// <summary>
    /// The prefix authorized.
    /// </summary>
    public string Prefix { get; private set; } = null!;

    /// <summary>
    /// The first number authorized.
    /// </summary>
    public long From { get; private set; }

    /// <summary>
    /// The last number authorized.
    /// </summary>
    public long To { get; private set; }

    /// <summary>
    /// The first day of the validity, in the time zone of the issuer.
    /// </summary>
    public LocalDate ValidFrom { get; private set; }

    /// <summary>
    /// The last day of the validity, in the time zone of the issuer.
    /// </summary>
    public LocalDate ValidUntil { get; private set; }

    /// <summary>
    /// The next number to give.
    /// </summary>
    public long Next { get; private set; }

    /// <summary>
    /// Who gives the numbers.
    /// </summary>
    public NumberingSource Source { get; private set; }

    /// <summary>
    /// The alerts already given, so each one is given once.
    /// </summary>
    public List<NumberingRangeAlert> Alerts { get; private set; } = [];

    /// <summary>
    /// How many numbers are left.
    /// </summary>
    public long Remaining => Math.Max(0, To - Next + 1);

    /// <summary>
    /// The id of a resolution of an issuer: always the same for the same issuer, type, prefix and resolution.
    /// </summary>
    /// <param name="issuerId">The id of the issuer.</param>
    /// <param name="type">The type of document.</param>
    /// <param name="prefix">The prefix.</param>
    /// <param name="resolutionNumber">The number of the resolution.</param>
    /// <returns>The deterministic id.</returns>
    public static Guid IdFor(Guid issuerId, ElectronicDocumentType type, string prefix, string resolutionNumber) => DeterministicGuid.Create(IdNamespace, $"{issuerId}|{type}|{prefix}|{resolutionNumber}");

    /// <summary>
    /// Whether a prefix is valid: from one to <see cref="MaxPrefixLength"/> ASCII letters or digits, without a hyphen or any
    /// other character.
    /// </summary>
    /// <param name="prefix">The prefix.</param>
    /// <returns>True when it is valid.</returns>
    public static bool IsValidPrefix(string? prefix) => !string.IsNullOrEmpty(prefix) && prefix.Length <= MaxPrefixLength && prefix.All(char.IsAsciiLetterOrDigit);

    /// <summary>
    /// Registers a resolution of an issuer.
    /// </summary>
    /// <param name="tenant">Tenant of the issuer.</param>
    /// <param name="issuerId">The id of the issuer.</param>
    /// <param name="data">The resolution.</param>
    /// <param name="source">Who gives the numbers.</param>
    /// <param name="createdBy">Who registered it.</param>
    /// <returns>The range, starting at its first number, with its <see cref="NumberingRangeRegisteredDomainEvent"/>.</returns>
    public static NumberingRangeAggregate Create(Guid tenant, Guid issuerId, NumberingResolution data, NumberingSource source, Guid createdBy)
    {
        DomainGuard.GuidIsEmpty(tenant, Errors.TenantIsRequired);
        DomainGuard.GuidIsEmpty(issuerId, Errors.IssuerIsRequired);
        DomainGuard.GuidIsEmpty(createdBy, Errors.CreatedByIsRequired);
        EnsureValid(data);

        var range = new NumberingRangeAggregate(IdFor(issuerId, data.DocumentType, data.Prefix, data.ResolutionNumber))
        {
            Tenant = tenant,
            IssuerId = issuerId,
            DocumentType = data.DocumentType,
            ResolutionNumber = data.ResolutionNumber,
            TechnicalKey = data.TechnicalKey,
            Prefix = data.Prefix,
            From = data.From,
            To = data.To,
            ValidFrom = data.ValidFrom,
            ValidUntil = data.ValidUntil,
            Next = data.From,
            Source = source,
            IsActive = true,
            CreatedBy = createdBy,
            CreatedAt = SystemClock.Instance.GetCurrentInstant()
        };

        range.AddRegisteredEvent();

        return range;
    }

    /// <summary>
    /// Refreshes the resolution with what the provider says now, keeping the next number. A change is announced again
    /// with <see cref="NumberingRangeRegisteredDomainEvent"/>.
    /// </summary>
    /// <param name="data">The resolution as the provider has it.</param>
    /// <param name="updatedBy">Who synchronized it.</param>
    /// <returns>False when nothing changed.</returns>
    public bool Refresh(NumberingResolution data, Guid updatedBy)
    {
        EnsureValid(data);

        if (TechnicalKey == data.TechnicalKey && From == data.From && To == data.To && ValidFrom == data.ValidFrom && ValidUntil == data.ValidUntil)
        {
            return false;
        }

        TechnicalKey = data.TechnicalKey;
        From = data.From;
        To = data.To;
        ValidFrom = data.ValidFrom;
        ValidUntil = data.ValidUntil;
        Next = Math.Max(Next, data.From);

        // A range that grows or is extended may need its alerts again when it runs out once more.
        Alerts = [];

        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        AddRegisteredEvent();

        return true;
    }

    /// <summary>
    /// Corrects a resolution registered with a wrong value: its technical key, its first and last numbers and its validity.
    /// The type, the prefix and the resolution number make its id and are not corrected; a different one is registered as
    /// another range.
    /// </summary>
    /// <param name="technicalKey">The new technical key, which goes into the CUFE; null or blank keeps the one it has.</param>
    /// <param name="from">The first number authorized.</param>
    /// <param name="to">The last number authorized.</param>
    /// <param name="validFrom">The first day of the validity, in the time zone of the issuer.</param>
    /// <param name="validUntil">The last day of the validity, in the time zone of the issuer.</param>
    /// <param name="lowestUsed">The lowest consecutive of the range a document already carries, or null when none does.</param>
    /// <param name="highestUsed">The highest consecutive of the range a document already carries, or null when none does.</param>
    /// <param name="updatedBy">Who corrected it.</param>
    /// <returns>False when nothing changed.</returns>
    /// <remarks>
    /// The corrected range keeps inside every number already used, the ones this service gave and the ones its callers
    /// gave (a caller that numbers its own documents does not move <see cref="Next"/>, so only its documents say how far
    /// it went):
    /// <list type="bullet">
    /// <item>the last number cannot be below the last one used, <c>max(Next - 1, highestUsed)</c>, or the next documents
    /// would fall outside the resolution (<see cref="Errors.NumberingRangeNextOutOfRange"/>);</item>
    /// <item>the first number cannot be above the first one a document carries, or that document, validated or still on
    /// its way (a rejected one is corrected on the same number), would fall outside it
    /// (<see cref="Errors.NumberingRangeFirstNumberAboveUsed"/>). A number this service gave that no document kept leaves
    /// nothing outside, so it does not count here.</item>
    /// </list>
    /// The next number never goes back, so a number already given is never given again: it goes up to the new first
    /// number when it was below it. The alerts of what changed are forgotten, so the watch
    /// raises them again if they still apply. The corrected resolution is announced again with
    /// <see cref="NumberingRangeRegisteredDomainEvent"/>, so the callers that number their own documents take it, and
    /// with <see cref="NumberingRangeCorrectedDomainEvent"/>, which keeps what it was.
    /// </remarks>
    public bool Correct(string? technicalKey, long from, long to, LocalDate validFrom, LocalDate validUntil, long? lowestUsed, long? highestUsed, Guid updatedBy)
    {
        DomainGuard.IsTrue(from < 0, Errors.NumberingRangeIsInvalid);
        DomainGuard.IsTrue(to < from, Errors.NumberingRangeEndsBeforeItStarts);
        DomainGuard.IsTrue(validUntil < validFrom, Errors.NumberingRangeValidityIsReversed);

        // The key is never shown, so whoever corrects the range without retyping it keeps the one it has.
        var key = string.IsNullOrWhiteSpace(technicalKey) ? TechnicalKey : technicalKey.Trim();
        var next = Math.Max(Next, from);

        // The last number may be the last one used: the range is then used up, but every number used fits in it.
        DomainGuard.IsTrue(LastUsed(highestUsed) > to, Errors.NumberingRangeNextOutOfRange);
        DomainGuard.IsTrue(lowestUsed < from, Errors.NumberingRangeFirstNumberAboveUsed);

        if (TechnicalKey == key && From == from && To == to && ValidFrom == validFrom && ValidUntil == validUntil)
        {
            return false;
        }

        var before = new NumberingRangeCorrection(TechnicalKey is not null, From, To, Next, ValidFrom, ValidUntil);

        if (From != from || To != to || Next != next)
        {
            Alerts.Remove(NumberingRangeAlert.Numbers);
        }

        if (ValidUntil != validUntil)
        {
            Alerts.Remove(NumberingRangeAlert.Validity);
        }

        TechnicalKey = key;
        From = from;
        To = to;
        ValidFrom = validFrom;
        ValidUntil = validUntil;
        Next = next;

        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        var after = new NumberingRangeCorrection(TechnicalKey is not null, From, To, Next, ValidFrom, ValidUntil);

        AddEvent(new NumberingRangeCorrectedDomainEvent(Id, Tenant, PlatformScope.Owns(Tenant), IssuerId, DocumentType, Prefix, ResolutionNumber, before, after, updatedBy));
        AddRegisteredEvent();

        return true;
    }

    /// <summary>
    /// Takes the range out of use: it gives no more numbers and is not watched until it is activated again.
    /// </summary>
    /// <param name="updatedBy">Who deactivated it.</param>
    /// <returns>False when it was already inactive.</returns>
    public bool Deactivate(Guid updatedBy)
    {
        if (!IsActive)
        {
            return false;
        }

        IsActive = false;
        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        AddEvent(new NumberingRangeDeactivatedDomainEvent(Id, Tenant, PlatformScope.Owns(Tenant), IssuerId, DocumentType, Prefix, ResolutionNumber, updatedBy));

        return true;
    }

    /// <summary>
    /// Puts back into use a range that was deactivated, with the next number it had.
    /// </summary>
    /// <param name="updatedBy">Who activated it.</param>
    /// <returns>False when it was already active.</returns>
    public bool Activate(Guid updatedBy)
    {
        if (IsActive)
        {
            return false;
        }

        IsActive = true;
        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        AddEvent(new NumberingRangeActivatedDomainEvent(Id, Tenant, PlatformScope.Owns(Tenant), IssuerId, DocumentType, Prefix, ResolutionNumber, updatedBy));

        return true;
    }

    /// <summary>
    /// Whether a number given by the caller belongs to the range: its prefix and a consecutive between the first and the
    /// last number authorized.
    /// </summary>
    /// <param name="number">The number.</param>
    /// <returns>True when the range authorizes it.</returns>
    public bool Covers(DocumentNumber number) => number is not null && string.Equals(Prefix, number.Prefix, StringComparison.Ordinal) && number.Consecutive >= From && number.Consecutive <= To;

    /// <summary>
    /// Whether the range is valid on a day.
    /// </summary>
    /// <param name="today">The day, in the time zone of the issuer.</param>
    /// <returns>True when the day is inside its validity.</returns>
    public bool IsValidOn(LocalDate today) => today >= ValidFrom && today <= ValidUntil;

    /// <summary>
    /// Whether the range can give a number on a day.
    /// </summary>
    /// <param name="today">The day, in the time zone of the issuer.</param>
    /// <returns>True when it is active, valid that day and has numbers left.</returns>
    public bool IsUsableOn(LocalDate today) => IsActive && Source == NumberingSource.Platform && today >= ValidFrom && today <= ValidUntil && Remaining > 0;

    /// <summary>
    /// Gives the next number.
    /// </summary>
    /// <param name="today">The day, in the time zone of the issuer.</param>
    /// <returns>The number given.</returns>
    public DocumentNumber Reserve(LocalDate today)
    {
        DomainGuard.IsTrue(Source != NumberingSource.Platform, Errors.NumberingRangeIsInvalid);
        DomainGuard.IsTrue(today > ValidUntil, Errors.NumberingRangeExpired);
        DomainGuard.IsTrue(today < ValidFrom, Errors.NumberingRangeNotValidYet);
        DomainGuard.IsTrue(Remaining <= 0, Errors.NumberingRangeExhausted);

        var number = new DocumentNumber(Prefix, Next);

        Next++;

        return number;
    }

    /// <summary>
    /// Raises the alerts of a range that is running out, each one once.
    /// </summary>
    /// <param name="today">The day, in the time zone of the issuer.</param>
    /// <param name="remainingPercentage">Below this percentage of numbers left, the numbers are running out.</param>
    /// <param name="daysBeforeExpiry">Fewer days than these before the end of the validity, the validity is running out.</param>
    /// <param name="highestUsed">The highest consecutive of the range a document already carries, or null when none does.</param>
    /// <returns>True when an alert was raised.</returns>
    /// <remarks>
    /// A caller that numbers its own documents consumes the range without moving <see cref="Next"/>, so the numbers left
    /// count from the highest consecutive used when it is past <see cref="Next"/>.
    /// </remarks>
    public bool CheckRunningOut(LocalDate today, int remainingPercentage, int daysBeforeExpiry, long? highestUsed = null)
    {
        if (!IsActive || today > ValidUntil)
        {
            return false;
        }

        var raised = false;
        var size = To - From + 1;
        var remaining = RemainingAfter(highestUsed);

        if (Source == NumberingSource.Platform && !Alerts.Contains(NumberingRangeAlert.Numbers) && remaining * 100 <= size * remainingPercentage)
        {
            raised |= Raise(NumberingRangeAlert.Numbers, remaining);
        }

        if (!Alerts.Contains(NumberingRangeAlert.Validity) && Period.Between(today, ValidUntil, PeriodUnits.Days).Days <= daysBeforeExpiry)
        {
            raised |= Raise(NumberingRangeAlert.Validity, remaining);
        }

        return raised;
    }

    /// <summary>
    /// How many numbers are left counting the ones the callers used: from the highest consecutive used when it is past
    /// <see cref="Next"/>.
    /// </summary>
    /// <param name="highestUsed">The highest consecutive of the range a document carries, or null when none does.</param>
    /// <returns>The numbers left.</returns>
    public long RemainingAfter(long? highestUsed) => highestUsed is { } used && used >= Next ? Math.Max(0, To - used) : Remaining;

    /// <summary>
    /// The last number already used: the highest one a document carries or the last one this service gave, whichever is
    /// higher.
    /// </summary>
    /// <param name="highestUsed">The highest consecutive of the range a document carries, or null when none does.</param>
    /// <returns>The last number used, or null when none was used.</returns>
    public long? LastUsed(long? highestUsed)
    {
        long? given = Next > From ? Next - 1 : null;

        if (given is null || highestUsed is null)
        {
            return given ?? highestUsed;
        }

        return Math.Max(given.Value, highestUsed.Value);
    }

    /// <summary>
    /// The next number counting the ones the callers used: one past <see cref="LastUsed"/> when it is at or past
    /// <see cref="Next"/>.
    /// </summary>
    /// <param name="highestUsed">The highest consecutive of the range a document carries, or null when none does.</param>
    /// <returns>The next number.</returns>
    public long NextAfter(long? highestUsed) => LastUsed(highestUsed) is { } last && last >= Next ? last + 1 : Next;

    private bool Raise(NumberingRangeAlert alert, long remaining)
    {
        Alerts.Add(alert);

        AddEvent(new NumberingRangeRunningOutDomainEvent(Id, Tenant, IssuerId, DocumentType, Prefix, alert, remaining, ValidUntil));

        return true;
    }

    private void AddRegisteredEvent() => AddEvent(new NumberingRangeRegisteredDomainEvent(Id, Tenant, PlatformScope.Owns(Tenant), IssuerId, DocumentType, Prefix, ResolutionNumber, TechnicalKey, From, To, ValidFrom, ValidUntil) { RegisteredAt = CreatedAt });

    private static void EnsureValid(NumberingResolution data)
    {
        DomainGuard.IsNull(data, Errors.NumberingRangeIsInvalid);
        DomainGuard.IsFalse(Enum.IsDefined(data.DocumentType), Errors.DocumentTypeNotSupported);
        DomainGuard.IsNullOrWhiteSpace(data.ResolutionNumber, Errors.NumberingRangeIsInvalid);
        DomainGuard.IsFalse(IsValidPrefix(data.Prefix), Errors.PrefixIsInvalid);
        DomainGuard.IsTrue(data.From < 0 || data.To < data.From, Errors.NumberingRangeIsInvalid);
        DomainGuard.IsTrue(data.ValidUntil < data.ValidFrom, Errors.NumberingRangeIsInvalid);
    }
}

/// <summary>
/// A numbering resolution as the tax authority issued it.
/// </summary>
/// <param name="DocumentType">The type of document it numbers.</param>
/// <param name="ResolutionNumber">The number of the resolution.</param>
/// <param name="TechnicalKey">The technical key, which goes into the CUFE.</param>
/// <param name="Prefix">The prefix authorized: one to four letters or digits.</param>
/// <param name="From">The first number authorized.</param>
/// <param name="To">The last number authorized.</param>
/// <param name="ValidFrom">The first day of the validity.</param>
/// <param name="ValidUntil">The last day of the validity.</param>
public sealed record NumberingResolution(ElectronicDocumentType DocumentType, string ResolutionNumber, string? TechnicalKey, string Prefix, long From, long To, LocalDate ValidFrom, LocalDate ValidUntil);
