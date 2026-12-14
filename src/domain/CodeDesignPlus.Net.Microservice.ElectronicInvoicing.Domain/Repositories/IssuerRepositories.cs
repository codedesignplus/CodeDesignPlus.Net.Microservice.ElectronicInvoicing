namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.Repositories;

/// <summary>
/// The issuers, one per tenant.
/// </summary>
public interface IIssuerRepository : IRepositoryBase
{
    /// <summary>
    /// Saves a new issuer unless the tenant already has one.
    /// </summary>
    /// <param name="issuer">The issuer to save.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>false</c> when the tenant already had an issuer.</returns>
    Task<bool> CreateIfAbsentAsync(IssuerAggregate issuer, CancellationToken cancellationToken);

    /// <summary>
    /// The ids of the issuers that issue with a provider in an environment.
    /// </summary>
    /// <param name="provider">The code of the provider.</param>
    /// <param name="environment">The environment their documents go to.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ids.</returns>
    Task<List<Guid>> FindIdsByProviderAsync(string provider, IssuerEnvironment environment, CancellationToken cancellationToken);

    /// <summary>
    /// The ids of the issuers created in a provider whose webhooks are not the ones of a fingerprint.
    /// </summary>
    /// <param name="provider">The code of the provider.</param>
    /// <param name="fingerprint">The fingerprint of the webhooks the provider must have.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ids.</returns>
    Task<List<Guid>> FindIdsAwaitingWebhooksAsync(string provider, string fingerprint, CancellationToken cancellationToken);
}

/// <summary>
/// The numbering resolutions of the issuers.
/// </summary>
public interface INumberingRangeRepository : IRepositoryBase
{
    /// <summary>
    /// Saves a new range unless one with its id already exists.
    /// </summary>
    /// <param name="range">The range to save.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>false</c> when the range already existed.</returns>
    Task<bool> CreateIfAbsentAsync(NumberingRangeAggregate range, CancellationToken cancellationToken);

    /// <summary>
    /// The active ranges of an issuer for a type of document.
    /// </summary>
    /// <param name="tenant">The tenant of the issuer.</param>
    /// <param name="type">The type of document.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ranges, the earliest validity first.</returns>
    Task<List<NumberingRangeAggregate>> FindByTypeAsync(Guid tenant, ElectronicDocumentType type, CancellationToken cancellationToken);

    /// <summary>
    /// Every range of an issuer, the inactive ones too, so whoever keeps them can see and activate them again.
    /// </summary>
    /// <param name="tenant">The tenant of the issuer.</param>
    /// <param name="type">Only the ranges of this type; null for all.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ranges, by type and then the earliest validity first.</returns>
    Task<List<NumberingRangeAggregate>> FindAllAsync(Guid tenant, ElectronicDocumentType? type, CancellationToken cancellationToken);

    /// <summary>
    /// The active ranges of every issuer, for the watch.
    /// </summary>
    /// <remarks>
    /// Which ones already ended is not decided here: each range ends on the calendar of its issuer, and the watch looks at
    /// it there (Kappali pendings/793).
    /// </remarks>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ranges.</returns>
    Task<List<NumberingRangeAggregate>> FindWatchedAsync(CancellationToken cancellationToken);
}

/// <summary>
/// The quotas of documents of the issuers.
/// </summary>
public interface IDocumentQuotaRepository : IRepositoryBase
{
}

/// <summary>
/// The permissions of the tenants to issue with a test provider.
/// </summary>
public interface ITestProviderGrantRepository : IRepositoryBase
{
}

/// <summary>
/// The usage of the providers' plans.
/// </summary>
public interface IProviderPlanUsageRepository : IRepositoryBase
{
}

/// <summary>
/// The plans contracted with the providers, one per provider.
/// </summary>
public interface IProviderPlanRepository : IRepositoryBase
{
    /// <summary>
    /// Saves a new plan unless its provider already has one.
    /// </summary>
    /// <param name="plan">The plan to save.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>false</c> when the provider already had a plan.</returns>
    Task<bool> CreateIfAbsentAsync(ProviderPlanAggregate plan, CancellationToken cancellationToken);

    /// <summary>
    /// Every registered plan, by provider.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The plans, ordered by provider.</returns>
    Task<List<ProviderPlanAggregate>> FindAllAsync(CancellationToken cancellationToken);
}

/// <summary>
/// The fiscal data managed from outside the issuers, one history per tenant.
/// </summary>
public interface IManagedFiscalProfileRepository : IRepositoryBase
{
    /// <summary>
    /// The tenants that have a history, for the round that applies the versions whose day came.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The tenants.</returns>
    Task<List<Guid>> FindTenantsAsync(CancellationToken cancellationToken);
}
