namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Infrastructure.Repositories;

/// <summary>
/// Mongo repository of the issuers.
/// </summary>
/// <param name="serviceProvider">The service provider.</param>
/// <param name="mongoOptions">The Mongo options.</param>
/// <param name="logger">The logger.</param>
public class IssuerRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<IssuerRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), IIssuerRepository
{
    /// <inheritdoc/>
    public async Task<bool> CreateIfAbsentAsync(IssuerAggregate issuer, CancellationToken cancellationToken)
    {
        try
        {
            await CreateAsync(issuer, cancellationToken);

            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public Task<List<Guid>> FindIdsByProviderAsync(string provider, IssuerEnvironment environment, CancellationToken cancellationToken)
    {
        var filter = Builders<IssuerAggregate>.Filter.Eq(x => x.Provider, provider) & Builders<IssuerAggregate>.Filter.Eq(x => x.Environment, environment);

        return GetCollection<IssuerAggregate>().Find(filter).Project(x => x.Id).ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<List<Guid>> FindIdsAwaitingWebhooksAsync(string provider, string fingerprint, CancellationToken cancellationToken)
    {
        var builder = Builders<IssuerAggregate>.Filter;

        // An issuer saved before the fingerprint existed has no such field, and $ne matches it too.
        var filter = builder.Eq(x => x.Provider, provider) & builder.Eq(x => x.IsActive, true) & builder.Ne(x => x.ProviderIssuerId, null) & builder.Ne(x => x.WebhooksFingerprint, fingerprint);

        return GetCollection<IssuerAggregate>().Find(filter).Project(x => x.Id).ToListAsync(cancellationToken);
    }
}

/// <summary>
/// Mongo repository of the numbering ranges.
/// </summary>
/// <param name="serviceProvider">The service provider.</param>
/// <param name="mongoOptions">The Mongo options.</param>
/// <param name="logger">The logger.</param>
public class NumberingRangeRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<NumberingRangeRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), INumberingRangeRepository
{
    /// <inheritdoc/>
    public async Task<bool> CreateIfAbsentAsync(NumberingRangeAggregate range, CancellationToken cancellationToken)
    {
        try
        {
            await CreateAsync(range, cancellationToken);

            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<List<NumberingRangeAggregate>> FindByTypeAsync(Guid tenant, ElectronicDocumentType type, CancellationToken cancellationToken)
    {
        return await GetCollection<NumberingRangeAggregate>().Find(NumberingFilter(tenant, type)).SortBy(x => x.ValidFrom).ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<NumberingRangeAggregate>> FindAllAsync(Guid tenant, ElectronicDocumentType? type, CancellationToken cancellationToken)
    {
        return await GetCollection<NumberingRangeAggregate>().Find(ListedFilter(tenant, type)).SortBy(x => x.DocumentType).ThenBy(x => x.ValidFrom).ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<NumberingRangeAggregate>> FindWatchedAsync(LocalDate notEndedBefore, CancellationToken cancellationToken)
    {
        var builder = Builders<NumberingRangeAggregate>.Filter;

        var filter = builder.Eq(x => x.IsActive, true) & builder.Eq(x => x.IsDeleted, false) & builder.Gte(x => x.ValidUntil, notEndedBefore);

        return await GetCollection<NumberingRangeAggregate>().Find(filter).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The ranges the issuer of a tenant numbers with: the active ones of the type. A deleted range never numbers.
    /// </summary>
    internal static FilterDefinition<NumberingRangeAggregate> NumberingFilter(Guid tenant, ElectronicDocumentType type)
    {
        var builder = Builders<NumberingRangeAggregate>.Filter;

        return builder.Eq(x => x.Tenant, tenant) & builder.Eq(x => x.DocumentType, type) & builder.Eq(x => x.IsActive, true) & builder.Eq(x => x.IsDeleted, false);
    }

    /// <summary>
    /// The ranges the screen lists for the issuer of a tenant: the inactive ones too, since they can be activated again, but
    /// never a deleted one, which no longer exists for the issuer.
    /// </summary>
    internal static FilterDefinition<NumberingRangeAggregate> ListedFilter(Guid tenant, ElectronicDocumentType? type)
    {
        var builder = Builders<NumberingRangeAggregate>.Filter;

        var filter = builder.Eq(x => x.Tenant, tenant) & builder.Eq(x => x.IsDeleted, false);

        if (type is { } only)
        {
            filter &= builder.Eq(x => x.DocumentType, only);
        }

        return filter;
    }
}

/// <summary>
/// Mongo repository of the quotas of documents.
/// </summary>
/// <param name="serviceProvider">The service provider.</param>
/// <param name="mongoOptions">The Mongo options.</param>
/// <param name="logger">The logger.</param>
public class DocumentQuotaRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<DocumentQuotaRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), IDocumentQuotaRepository
{
}

/// <summary>
/// Mongo repository of the permissions to issue with a test provider.
/// </summary>
/// <param name="serviceProvider">The service provider.</param>
/// <param name="mongoOptions">The Mongo options.</param>
/// <param name="logger">The logger.</param>
public class TestProviderGrantRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<TestProviderGrantRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), ITestProviderGrantRepository
{
}

/// <summary>
/// Mongo repository of the usage of the providers' plans.
/// </summary>
/// <param name="serviceProvider">The service provider.</param>
/// <param name="mongoOptions">The Mongo options.</param>
/// <param name="logger">The logger.</param>
public class ProviderPlanUsageRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<ProviderPlanUsageRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), IProviderPlanUsageRepository
{
}

/// <summary>
/// Mongo repository of the plans contracted with the providers.
/// </summary>
/// <param name="serviceProvider">The service provider.</param>
/// <param name="mongoOptions">The Mongo options.</param>
/// <param name="logger">The logger.</param>
public class ProviderPlanRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<ProviderPlanRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), IProviderPlanRepository
{
    /// <inheritdoc/>
    public async Task<bool> CreateIfAbsentAsync(ProviderPlanAggregate plan, CancellationToken cancellationToken)
    {
        try
        {
            await CreateAsync(plan, cancellationToken);

            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public Task<List<ProviderPlanAggregate>> FindAllAsync(CancellationToken cancellationToken)
    {
        var filter = Builders<ProviderPlanAggregate>.Filter.Eq(x => x.Tenant, PlatformScope.Tenant);

        return GetCollection<ProviderPlanAggregate>().Find(filter).SortBy(x => x.Provider).ToListAsync(cancellationToken);
    }
}

/// <summary>
/// Mongo repository of the fiscal data managed from outside the issuers.
/// </summary>
/// <param name="serviceProvider">The service provider.</param>
/// <param name="mongoOptions">The Mongo options.</param>
/// <param name="logger">The logger.</param>
public class ManagedFiscalProfileRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<ManagedFiscalProfileRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), IManagedFiscalProfileRepository
{
    /// <inheritdoc/>
    public Task<List<Guid>> FindTenantsAsync(CancellationToken cancellationToken)
    {
        var filter = Builders<ManagedFiscalProfileAggregate>.Filter.Eq(x => x.IsActive, true);

        return GetCollection<ManagedFiscalProfileAggregate>().Find(filter).Project(x => x.Tenant).ToListAsync(cancellationToken);
    }
}
