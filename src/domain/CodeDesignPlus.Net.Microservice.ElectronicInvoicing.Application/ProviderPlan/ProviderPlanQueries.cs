using CodeDesignPlus.Net.Core.Abstractions.Attributes;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Quotas;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.ProviderPlan;

/// <summary>
/// A tier of the price of the documents a month goes over the ones the plan includes.
/// </summary>
public class ProviderPlanTierDto
{
    /// <summary>
    /// The last document of the month, counted from the first one, this tier prices; empty in the last tier, which has no end.
    /// </summary>
    /// <example>200000</example>
    [NotMoney]
    public long? UpTo { get; set; }

    /// <summary>
    /// The price of each document of the tier, in minor units of the currency of the plan.
    /// </summary>
    /// <example>1400</example>
    public long UnitPrice { get; set; }
}

/// <summary>
/// The plan contracted with a provider.
/// </summary>
public class ProviderPlanDto
{
    /// <summary>
    /// The code of the provider.
    /// </summary>
    /// <example>Alanube</example>
    public string Provider { get; set; } = null!;

    /// <summary>
    /// Documents the plan includes in each calendar month. What a month does not use is lost.
    /// </summary>
    /// <example>3000</example>
    [NotMoney]
    public long DocumentsPerMonth { get; set; }

    /// <summary>
    /// IANA time zone of the calendar in which the provider counts the months.
    /// </summary>
    public string TimeZone { get; set; } = null!;

    /// <summary>
    /// The first day of the contract, in the time zone of the plan.
    /// </summary>
    public LocalDate ValidFrom { get; set; }

    /// <summary>
    /// The day the contract ends, in the time zone of the plan: it covers up to the start of that day.
    /// </summary>
    public LocalDate ValidUntil { get; set; }

    /// <summary>
    /// ISO 4217 code of the currency the provider quotes the prices of the plan in.
    /// </summary>
    public string Currency { get; set; } = null!;

    /// <summary>
    /// The tiers of the price of the documents over the included ones, in order.
    /// </summary>
    public List<ProviderPlanTierDto> OverageTiers { get; set; } = [];

    /// <summary>
    /// The percentages of the included documents of a month whose crossing is announced.
    /// </summary>
    /// <example>[70, 90, 100]</example>
    public List<int> AlertPercentages { get; set; } = [];

    /// <summary>
    /// How many days before the end of the contract it is announced.
    /// </summary>
    /// <example>30</example>
    public int ExpiryNoticeDays { get; set; }

    /// <summary>
    /// When the plan was registered.
    /// </summary>
    public Instant CreatedAt { get; set; }

    /// <summary>
    /// When the plan was last changed; empty when it never was.
    /// </summary>
    public Instant? UpdatedAt { get; set; }

    /// <summary>
    /// The plan as the endpoint shows it.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <returns>The plan, with its prices in minor units.</returns>
    public static ProviderPlanDto From(ProviderPlanAggregate plan) => new()
    {
        Provider = plan.Provider,
        DocumentsPerMonth = plan.DocumentsPerMonth,
        TimeZone = plan.TimeZone,
        ValidFrom = plan.ValidFrom,
        ValidUntil = plan.ValidUntil,
        Currency = plan.Currency,
        OverageTiers = [.. plan.OverageTiers.Select(x => new ProviderPlanTierDto { UpTo = x.UpTo, UnitPrice = x.UnitPrice.Amount })],
        AlertPercentages = [.. plan.AlertPercentages],
        ExpiryNoticeDays = plan.ExpiryNoticeDays,
        CreatedAt = plan.CreatedAt,
        UpdatedAt = plan.UpdatedAt
    };
}

/// <summary>
/// Every plan contracted with a provider.
/// </summary>
public record GetProviderPlansQuery : IQuery<List<ProviderPlanDto>>;

/// <summary>
/// Handles <see cref="GetProviderPlansQuery"/>.
/// </summary>
/// <param name="plans">The repository of the plans.</param>
public class GetProviderPlansQueryHandler(IProviderPlanRepository plans) : IQueryHandler<GetProviderPlansQuery, List<ProviderPlanDto>>
{
    /// <summary>
    /// Lists the plans.
    /// </summary>
    /// <param name="request">The query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The plans, ordered by provider; empty when none is registered.</returns>
    public async ValueTask<List<ProviderPlanDto>> Handle(GetProviderPlansQuery request, CancellationToken cancellationToken)
    {
        var found = await plans.FindAllAsync(cancellationToken);

        return [.. found.Select(ProviderPlanDto.From)];
    }
}

/// <summary>
/// The plan contracted with a provider.
/// </summary>
/// <param name="Provider">The code of the provider.</param>
public record GetProviderPlanQuery(string Provider) : IQuery<ProviderPlanDto>;

/// <summary>
/// Handles <see cref="GetProviderPlanQuery"/>.
/// </summary>
/// <param name="plans">The plans of the providers.</param>
public class GetProviderPlanQueryHandler(IProviderPlans plans) : IQueryHandler<GetProviderPlanQuery, ProviderPlanDto>
{
    /// <summary>
    /// Gets the plan.
    /// </summary>
    /// <param name="request">The query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="Exceptions.CodeDesignPlusException">Thrown with <c>230</c> when the provider has no plan.</exception>
    public async ValueTask<ProviderPlanDto> Handle(GetProviderPlanQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        return ProviderPlanDto.From(await plans.GetAsync(request.Provider, cancellationToken));
    }
}
