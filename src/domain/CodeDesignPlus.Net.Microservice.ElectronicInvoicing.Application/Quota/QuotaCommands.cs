using System.Globalization;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Quotas;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Quota;

/// <summary>
/// Applies to the quota of a tenant the attributes its license has now.
/// </summary>
/// <param name="Tenant">The tenant.</param>
/// <param name="Attributes">The effective attributes of its license, as ms-tenants publishes them.</param>
/// <param name="LicenseEnd">When the license ends: the period of the quota ends there.</param>
/// <param name="PublishedAt">When the attributes were published, so an older publication arriving late does not undo a newer one.</param>
public record ApplyLicenseQuotaCommand(Guid Tenant, IReadOnlyDictionary<string, string> Attributes, Instant LicenseEnd, Instant PublishedAt) : ICommand<bool>;

/// <summary>
/// Handles <see cref="ApplyLicenseQuotaCommand"/>.
/// </summary>
/// <remarks>
/// The quota is the sum of the integer values of the keys configured in <c>ElectronicInvoicing:Quota:AttributeKeys</c>;
/// a missing key or a value that is not an integer counts as zero (the most restrictive). This service does not know
/// what a package is. The platform's issuer does not read attributes: its quota is the fixed reservation of the
/// configuration, so its license is ignored. Every allowance that changes the quota (a bigger or a smaller one, another
/// end, a period that starts) is announced with how the issuer stands (<c>IssuingAvailabilityChangedDomainEvent</c>):
/// an allowance below what is already used leaves no room, and whoever listens would never hear it otherwise.
/// </remarks>
/// <param name="repository">The repository of the quotas.</param>
/// <param name="availability">Says whether the issuer can issue, for whoever listens.</param>
/// <param name="pubsub">The bus.</param>
/// <param name="clock">The clock.</param>
/// <param name="options">The options of the service.</param>
public class ApplyLicenseQuotaCommandHandler(IDocumentQuotaRepository repository, IIssuingAvailabilityAnnouncer availability, IPubSub pubsub, IClock clock, IOptions<ElectronicInvoicingOptions> options) : ICommandHandler<ApplyLicenseQuotaCommand, bool>
{
    /// <summary>
    /// Applies the quota.
    /// </summary>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether the quota changed.</returns>
    public async ValueTask<bool> Handle(ApplyLicenseQuotaCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var settings = options.Value;

        // The platform's issuer has no license; a license event naming its reserved tenant is not a tenant's.
        if (PlatformScope.Owns(request.Tenant))
        {
            return false;
        }

        var limit = LimitOf(request.Attributes, settings.Quota.AttributeKeys);
        var now = clock.GetCurrentInstant();
        DocumentQuotaAggregate? saved = null;

        var written = await repository.UpdateWithRetryAsync(
            async () => await repository.FindAsync<DocumentQuotaAggregate>(DocumentQuotaAggregate.IdFor(request.Tenant), cancellationToken) ?? DocumentQuotaAggregate.CreateEmpty(request.Tenant, settings.SystemUser),
            quota =>
            {
                saved = null;
                quota.GetAndClearEvents();

                // A new quota is saved even when its first allowance changes nothing, so the period is known.
                var changed = quota.ApplyAllowance(limit, request.LicenseEnd, request.PublishedAt, now, settings.SystemUser) || quota.Version == 0;

                saved = changed ? quota : null;

                return changed;
            },
            cancellationToken);

        List<IDomainEvent> events = [.. saved?.GetAndClearEvents() ?? []];

        if (saved is not null)
        {
            events.Add(await availability.BuildAsync(request.Tenant, saved, now, cancellationToken));
        }

        if (events.Count > 0)
        {
            await pubsub.PublishAsync(events, cancellationToken);
        }

        return written;
    }

    /// <summary>
    /// The quota the attributes allow: the sum of the integer values of the configured keys.
    /// </summary>
    /// <param name="attributes">The attributes of the license.</param>
    /// <param name="keys">The configured keys.</param>
    /// <returns>The quota; zero when no key is there.</returns>
    public static long LimitOf(IReadOnlyDictionary<string, string>? attributes, IEnumerable<string> keys)
    {
        if (attributes is null)
        {
            return 0;
        }

        long limit = 0;

        foreach (var key in keys)
        {
            if (attributes.TryGetValue(key, out var value) && long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number > 0)
            {
                limit += number;
            }
        }

        return limit;
    }
}

/// <summary>
/// The round of the watch of the providers' plans: counts the documents of the current month of each registered plan,
/// with its overage and its estimated cost, and announces the thresholds crossed and the end of the contract.
/// </summary>
public record WatchProviderPlanCommand : ICommand<long>;

/// <summary>
/// Handles <see cref="WatchProviderPlanCommand"/>.
/// </summary>
/// <remarks>
/// Each plan includes documents per calendar month, in the calendar of its provider, that do not carry over, so each
/// month has its own usage. The round also counts again the previous month while its last count is older than its end:
/// the documents validated in its last hours are not lost from its total. Going over the included documents never
/// blocks: it is only announced. Without any plan registered the round fails with <c>232</c> instead of watching
/// nothing in silence.
/// </remarks>
/// <param name="plans">The repository of the plans.</param>
/// <param name="meter">Measures a month of a plan.</param>
/// <param name="usages">The repository of the usage of the plans.</param>
/// <param name="pubsub">The bus.</param>
/// <param name="clock">The clock.</param>
/// <param name="options">The options of the service.</param>
public class WatchProviderPlanCommandHandler(IProviderPlanRepository plans, IProviderPlanMeter meter, IProviderPlanUsageRepository usages, IPubSub pubsub, IClock clock, IOptions<ElectronicInvoicingOptions> options) : ICommandHandler<WatchProviderPlanCommand, long>
{
    /// <summary>
    /// Runs the watch.
    /// </summary>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The documents of the current month of every plan; zero for a plan whose contract does not cover it.</returns>
    /// <exception cref="Exceptions.CodeDesignPlusException">Thrown with <c>232</c> when no plan is registered.</exception>
    public async ValueTask<long> Handle(WatchProviderPlanCommand request, CancellationToken cancellationToken)
    {
        var registered = await plans.FindAllAsync(cancellationToken);

        ApplicationGuard.IsTrue(registered.Count == 0, Errors.NoProviderPlanRegistered);

        var now = clock.GetCurrentInstant();
        var used = 0L;

        foreach (var plan in registered)
        {
            var month = plan.MonthOf(now);

            await CloseAsync(plan, month.PlusMonths(-1), now, cancellationToken);

            var current = await meter.MeasureAsync(plan, month, cancellationToken);

            if (current is null)
            {
                continue;
            }

            await RecordAsync(plan, current, now, cancellationToken);

            used += current.Used;
        }

        return used;
    }

    private async Task CloseAsync(ProviderPlanAggregate plan, LocalDate month, Instant now, CancellationToken cancellationToken)
    {
        if (plan.PeriodOf(month) is not { } period)
        {
            return;
        }

        var saved = await usages.FindAsync<ProviderPlanUsageAggregate>(ProviderPlanUsageAggregate.IdFor(plan.Provider, period.Start), cancellationToken);

        if (saved is null || saved.CountedAt >= saved.PeriodEnd)
        {
            return;
        }

        var measured = await meter.MeasureAsync(plan, month, cancellationToken);

        if (measured is not null)
        {
            await RecordAsync(plan, measured, now, cancellationToken);
        }
    }

    private async Task RecordAsync(ProviderPlanAggregate plan, ProviderPlanMonth measured, Instant now, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        ProviderPlanUsageAggregate? saved = null;

        await usages.UpdateWithRetryAsync(
            async () => await usages.FindAsync<ProviderPlanUsageAggregate>(ProviderPlanUsageAggregate.IdFor(measured.Provider, measured.PeriodStart), cancellationToken) ?? ProviderPlanUsageAggregate.Start(measured.Provider, measured.Month, measured.PeriodStart, measured.PeriodEnd, measured.Currency, settings.SystemUser),
            usage =>
            {
                usage.GetAndClearEvents();
                usage.Record(measured.Used, plan, now, settings.SystemUser);

                saved = usage;

                return true;
            },
            cancellationToken);

        var events = saved?.GetAndClearEvents() ?? [];

        if (events.Count > 0)
        {
            await pubsub.PublishAsync(events, cancellationToken);
        }
    }
}

/// <summary>
/// How a calendar month of the plan of a provider stands, for whoever runs the platform.
/// </summary>
/// <param name="Provider">The code of the provider; null for the only plan registered.</param>
/// <param name="Month">Any day of the month; the current month in the calendar of the plan when it is null.</param>
public record GetProviderPlanMonthQuery(string? Provider, LocalDate? Month) : IQuery<ProviderPlanMonth?>;

/// <summary>
/// Handles <see cref="GetProviderPlanMonthQuery"/>: measures the month now, without waiting for the watch job.
/// </summary>
/// <param name="plans">The plans of the providers.</param>
/// <param name="meter">Measures a month of a plan.</param>
/// <param name="clock">The clock.</param>
public class GetProviderPlanMonthQueryHandler(IProviderPlans plans, IProviderPlanMeter meter, IClock clock) : IQueryHandler<GetProviderPlanMonthQuery, ProviderPlanMonth?>
{
    /// <summary>
    /// Measures the month.
    /// </summary>
    /// <param name="request">The query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>How the month stands; null when the contract does not cover it.</returns>
    /// <exception cref="Exceptions.CodeDesignPlusException">Thrown with <c>230</c> when the provider has no plan, with
    /// <c>232</c> when none is registered and with <c>234</c> when several are and the provider is not named.</exception>
    public async ValueTask<ProviderPlanMonth?> Handle(GetProviderPlanMonthQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var plan = await plans.ResolveAsync(request!.Provider, cancellationToken);
        var month = request.Month ?? plan.MonthOf(clock.GetCurrentInstant());

        return await meter.MeasureAsync(plan, month, cancellationToken);
    }
}
