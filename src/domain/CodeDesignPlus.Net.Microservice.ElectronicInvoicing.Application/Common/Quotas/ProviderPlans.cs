namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Quotas;

/// <summary>
/// The plans contracted with the providers, as the rest of the service reads them.
/// </summary>
/// <remarks>
/// A plan is never made up: a provider without one is an error that says so (<c>230</c>), not a plan with values nobody
/// chose.
/// </remarks>
public interface IProviderPlans
{
    /// <summary>
    /// The plan of a provider.
    /// </summary>
    /// <param name="provider">The code of the provider.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="Exceptions.CodeDesignPlusException">Thrown with <c>230</c> when the provider has no plan.</exception>
    Task<ProviderPlanAggregate> GetAsync(string provider, CancellationToken cancellationToken);

    /// <summary>
    /// The plan of a provider when it is named; when it is not, the only plan registered.
    /// </summary>
    /// <param name="provider">The code of the provider; null or empty to take the only plan registered.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="Exceptions.CodeDesignPlusException">Thrown with <c>230</c> when the provider named has no plan, with
    /// <c>232</c> when none is registered and with <c>234</c> when several are and the provider is not named.</exception>
    Task<ProviderPlanAggregate> ResolveAsync(string? provider, CancellationToken cancellationToken);

    /// <summary>
    /// The plan of the provider of the platform's issuer, whose contract bounds the period of its fixed allowance.
    /// </summary>
    /// <remarks>
    /// It does not fail when the plan is missing: whoever reads the quota of the platform, or announces whether it can
    /// issue, must keep working while the plan is registered. Without a plan, no allowance is given (none is made up).
    /// </remarks>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The plan; null while the platform's issuer is not registered or its provider has no plan.</returns>
    Task<ProviderPlanAggregate?> OfPlatformIssuerAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Reads the plans from their repository.
/// </summary>
/// <param name="plans">The repository of the plans.</param>
/// <param name="issuers">The repository of the issuers.</param>
public sealed class ProviderPlans(IProviderPlanRepository plans, IIssuerRepository issuers) : IProviderPlans
{
    /// <inheritdoc/>
    public async Task<ProviderPlanAggregate> GetAsync(string provider, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNullOrEmpty(provider, Errors.ProviderPlanNotRegistered.With(string.Empty));

        var plan = await plans.FindAsync<ProviderPlanAggregate>(ProviderPlanAggregate.IdFor(provider), cancellationToken);

        ApplicationGuard.IsNull(plan, Errors.ProviderPlanNotRegistered.With(provider));

        return plan!;
    }

    /// <inheritdoc/>
    public async Task<ProviderPlanAggregate> ResolveAsync(string? provider, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(provider))
        {
            return await GetAsync(provider, cancellationToken);
        }

        var registered = await plans.FindAllAsync(cancellationToken);

        ApplicationGuard.IsTrue(registered.Count == 0, Errors.NoProviderPlanRegistered);
        ApplicationGuard.IsTrue(registered.Count > 1, Errors.ProviderOfThePlanIsRequired);

        return registered[0];
    }

    /// <inheritdoc/>
    public async Task<ProviderPlanAggregate?> OfPlatformIssuerAsync(CancellationToken cancellationToken)
    {
        var issuer = await issuers.FindAsync<IssuerAggregate>(IssuerAggregate.IdFor(PlatformScope.Tenant), cancellationToken);

        if (issuer is null || string.IsNullOrWhiteSpace(issuer.Provider))
        {
            return null;
        }

        return await plans.FindAsync<ProviderPlanAggregate>(ProviderPlanAggregate.IdFor(issuer.Provider), cancellationToken);
    }
}
