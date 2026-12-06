namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain;

/// <summary>
/// The plan contracted with a provider, shared by every issuer that issues with it: a number of documents included each
/// calendar month, which do not carry over, and a price by tiers for the documents a month goes over them.
/// </summary>
/// <remarks>
/// <para>
/// Whoever runs the platform registers it, one per provider, with an id derived from the provider. It belongs to the
/// platform's scope (<see cref="PlatformScope"/>): the plan is the deployment's, not a tenant's.
/// </para>
/// <para>
/// The prices keep the currency the provider quotes them in, and the months are counted in the time zone of the
/// provider's calendar: both are terms of the contract, so they are data of the plan and not of any tenant.
/// </para>
/// <para>
/// Going over the included documents never blocks an issue: the provider bills the overage. The plan is only watched,
/// to announce the thresholds and to estimate what each month will cost. Two operators may change it at once, hence
/// <see cref="IVersionedAggregate"/>.
/// </para>
/// </remarks>
public class ProviderPlanAggregate(Guid id) : AggregateRootBase(id), IVersionedAggregate
{
    /// <summary>
    /// Namespace of the ids derived from the provider. Changing it would orphan every stored plan.
    /// </summary>
    private static readonly Guid IdNamespace = Guid.Parse("c4a71e93-5b2d-4f08-9e36-0d8b2a6f71c5");

    /// <inheritdoc/>
    public long Version { get; private set; }

    /// <summary>
    /// The tenant reserved for the platform's scope (<see cref="PlatformScope.Tenant"/>).
    /// </summary>
    public Guid Tenant { get; private set; }

    /// <summary>
    /// The provider of the plan.
    /// </summary>
    public string Provider { get; private set; } = null!;

    /// <summary>
    /// Documents the plan includes in each calendar month. What a month does not use is lost.
    /// </summary>
    [NotMoney]
    public long DocumentsPerMonth { get; private set; }

    /// <summary>
    /// IANA time zone of the calendar in which the provider counts the months.
    /// </summary>
    public string TimeZone { get; private set; } = null!;

    /// <summary>
    /// The first day of the contract, in the time zone of the plan.
    /// </summary>
    public LocalDate ValidFrom { get; private set; }

    /// <summary>
    /// The day the contract ends, in the time zone of the plan: it covers up to the start of that day.
    /// </summary>
    public LocalDate ValidUntil { get; private set; }

    /// <summary>
    /// ISO 4217 code of the currency the provider quotes the prices of the plan in: the one of its tiers.
    /// </summary>
    public string Currency { get; private set; } = null!;

    /// <summary>
    /// The tiers of the price of the documents over the included ones, in order; only the last one may have no end.
    /// </summary>
    public List<ProviderPlanTier> OverageTiers { get; private set; } = [];

    /// <summary>
    /// The percentages of the included documents of a month whose crossing is announced.
    /// </summary>
    public List<int> AlertPercentages { get; private set; } = [];

    /// <summary>
    /// How many days before the end of the contract it is announced.
    /// </summary>
    public int ExpiryNoticeDays { get; private set; }

    /// <summary>
    /// The id of the plan of a provider: always the same for the same provider.
    /// </summary>
    /// <param name="provider">The provider.</param>
    /// <returns>The deterministic id.</returns>
    public static Guid IdFor(string provider) => DeterministicGuid.Create(IdNamespace, provider);

    /// <summary>
    /// Registers the plan of a provider that has none.
    /// </summary>
    /// <param name="provider">The provider.</param>
    /// <param name="terms">The terms of the plan.</param>
    /// <param name="createdBy">Who registers it.</param>
    /// <param name="now">The current instant.</param>
    /// <returns>The plan, not yet saved (version 0).</returns>
    public static ProviderPlanAggregate Register(string provider, ProviderPlanTerms terms, Guid createdBy, Instant now)
    {
        DomainGuard.IsNullOrWhiteSpace(provider, Errors.ProviderIsRequired);
        DomainGuard.GuidIsEmpty(createdBy, Errors.CreatedByIsRequired);

        var plan = new ProviderPlanAggregate(IdFor(provider))
        {
            Tenant = PlatformScope.Tenant,
            Provider = provider,
            IsActive = true,
            CreatedBy = createdBy,
            CreatedAt = now
        };

        plan.Apply(terms);

        return plan;
    }

    /// <summary>
    /// Replaces the terms of the plan, as the provider renewed or changed them.
    /// </summary>
    /// <param name="terms">The terms of the plan.</param>
    /// <param name="updatedBy">Who changes it.</param>
    /// <param name="now">The current instant.</param>
    public void Update(ProviderPlanTerms terms, Guid updatedBy, Instant now)
    {
        DomainGuard.GuidIsEmpty(updatedBy, Errors.CreatedByIsRequired);

        Apply(terms);

        UpdatedBy = updatedBy;
        UpdatedAt = now;
    }

    /// <summary>
    /// The time zone of the plan.
    /// </summary>
    /// <returns>The zone.</returns>
    public DateTimeZone Zone() => DateTimeZoneProviders.Tzdb[TimeZone];

    /// <summary>
    /// When the contract starts, as an instant: the start of its first day in the time zone of the plan.
    /// </summary>
    public Instant From() => ValidFrom.AtStartOfDayInZone(Zone()).ToInstant();

    /// <summary>
    /// When the contract ends, as an instant: the start of <see cref="ValidUntil"/> in the time zone of the plan.
    /// </summary>
    public Instant Until() => ValidUntil.AtStartOfDayInZone(Zone()).ToInstant();

    /// <summary>
    /// How long before the end of the contract it is announced.
    /// </summary>
    public Duration ExpiryNotice() => Duration.FromDays(ExpiryNoticeDays);

    /// <summary>
    /// The tiers of the price as <see cref="OverageTier.CostOf"/> prices them, in minor units of <see cref="Currency"/>.
    /// </summary>
    /// <returns>The tiers, in order.</returns>
    public List<OverageTier> Tiers() => [.. OverageTiers.Select(x => new OverageTier(x.UpTo, x.UnitPrice.Amount))];

    /// <summary>
    /// The calendar month an instant falls in, in the time zone of the plan.
    /// </summary>
    /// <param name="instant">The instant.</param>
    /// <returns>The first day of the month.</returns>
    public LocalDate MonthOf(Instant instant)
    {
        var day = instant.InZone(Zone()).Date;

        return new LocalDate(day.Year, day.Month, 1);
    }

    /// <summary>
    /// The period of a month that the contract covers: the month, cut at the start and the end of the contract.
    /// </summary>
    /// <param name="month">The first day of the month.</param>
    /// <returns>Its start and its exclusive end; null when the contract does not cover any of it.</returns>
    public (Instant Start, Instant End)? PeriodOf(LocalDate month)
    {
        var zone = Zone();
        var start = Instant.Max(month.AtStartOfDayInZone(zone).ToInstant(), From());
        var end = Instant.Min(month.PlusMonths(1).AtStartOfDayInZone(zone).ToInstant(), Until());

        if (end <= start)
        {
            return null;
        }

        return (start, end);
    }

    private void Apply(ProviderPlanTerms terms)
    {
        DomainGuard.IsNull(terms, Errors.ProviderPlanWithoutOverageTiers);
        DomainGuard.IsTrue(terms.DocumentsPerMonth <= 0, Errors.ProviderPlanDocumentsMustBePositive);
        DomainGuard.IsTrue(string.IsNullOrWhiteSpace(terms.TimeZone) || DateTimeZoneProviders.Tzdb.GetZoneOrNull(terms.TimeZone) is null, Errors.ProviderPlanTimeZoneIsInvalid);
        DomainGuard.IsTrue(terms.ValidUntil <= terms.ValidFrom, Errors.ProviderPlanEndsBeforeItStarts);
        DomainGuard.IsTrue(terms.ExpiryNoticeDays < 0, Errors.ProviderPlanExpiryNoticeIsInvalid);
        DomainGuard.IsTrue((terms.AlertPercentages ?? []).Any(x => x <= 0 || x > 100), Errors.ProviderPlanAlertPercentageIsInvalid);

        var tiers = terms.OverageTiers ?? [];

        DomainGuard.IsTrue(tiers.Count == 0, Errors.ProviderPlanWithoutOverageTiers);
        DomainGuard.IsTrue(tiers.Any(x => x?.UnitPrice is null || x.UnitPrice.Amount < 0 || !IsCurrencyCode(x.UnitPrice.Currency)), Errors.ProviderPlanTierPriceIsInvalid);
        DomainGuard.IsTrue(tiers.Select(x => x.UnitPrice.Currency).Distinct(StringComparer.Ordinal).Count() > 1, Errors.ProviderPlanTiersMixCurrencies);

        var previous = terms.DocumentsPerMonth;

        for (var i = 0; i < tiers.Count; i++)
        {
            var upTo = tiers[i].UpTo;

            DomainGuard.IsTrue(upTo is null && i < tiers.Count - 1, Errors.ProviderPlanTierLimitIsInvalid);
            DomainGuard.IsTrue(upTo is { } end && end <= previous, Errors.ProviderPlanTierLimitIsInvalid);

            previous = upTo ?? previous;
        }

        DocumentsPerMonth = terms.DocumentsPerMonth;
        TimeZone = terms.TimeZone;
        ValidFrom = terms.ValidFrom;
        ValidUntil = terms.ValidUntil;
        OverageTiers = [.. tiers];
        Currency = tiers[0].UnitPrice.Currency;
        AlertPercentages = [.. (terms.AlertPercentages ?? []).Distinct().Order()];
        ExpiryNoticeDays = terms.ExpiryNoticeDays;
    }

    private static bool IsCurrencyCode(string? code) => code is { Length: 3 } && code.All(char.IsAsciiLetterUpper);
}
