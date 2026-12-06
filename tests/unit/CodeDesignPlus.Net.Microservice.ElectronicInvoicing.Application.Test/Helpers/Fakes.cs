using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Quotas;
namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Test.Helpers;

/// <summary>
/// What the handlers share in the tests: options, a fixed clock and repositories whose optimistic update runs the change
/// on what <c>FindAsync</c> returns, as the SDK does.
/// </summary>
public static class Fakes
{
    /// <summary>
    /// The plans of the providers, where the provider of the platform's issuer has <paramref name="platformPlan"/>.
    /// </summary>
    /// <param name="platformPlan">The plan of the provider of the platform's issuer; null when it has none.</param>
    public static IProviderPlans Plans(ProviderPlanAggregate? platformPlan)
    {
        var plans = new Mock<IProviderPlans>();

        plans.Setup(x => x.OfPlatformIssuerAsync(It.IsAny<CancellationToken>())).ReturnsAsync(platformPlan);

        return plans.Object;
    }

    /// <summary>
    /// The plans of the providers, where the provider of the platform's issuer has the plan of <see cref="TestData.ProviderPlan"/>.
    /// </summary>
    public static IProviderPlans Plans() => Plans(TestData.ProviderPlan());

    public static ElectronicInvoicingOptions Options() => new()
    {
        Routing = new() { ["CO"] = ["Simulated", "Other"] },
        CashPaymentForm = "1",
        CheckDigitDocumentTypes = [.. TestData.CheckDigitRules().DocumentTypes],
        BuyerCheckDigitDocumentTypes = [.. TestData.CheckDigitRules().DocumentTypes],
        CheckDigitWeights = [.. TestData.CheckDigitRules().Weights],
        SystemUser = TestData.SystemUser,
        FilesTarget = "electronic-documents",
        PlatformIssuer = new PlatformIssuerOptions { ReservedDocuments = 500, FilesTarget = "platform-electronic-documents" },
        Quota = new QuotaOptions { AttributeKeys = ["documents_key"], AlertPercentages = [80, 100] },
        StatusCheck = new StatusCheckOptions { InitialDelay = TimeSpan.FromMinutes(1), MaxDelay = TimeSpan.FromMinutes(30), BackoffFactor = 2, MaxAttempts = 5, SentTimeout = TimeSpan.FromHours(6), BatchSize = 100, Lease = TimeSpan.FromMinutes(3) },
        IssuerOptions = IssuerOptions()
    };

    /// <summary>
    /// The lists of the form of an issuer of Colombia and the version of the mandate in force.
    /// </summary>
    public static IssuerSetupOptions IssuerOptions() => new()
    {
        MandateVersion = "1.0",
        Countries = new()
        {
            ["CO"] = new IssuerCatalogsOptions
            {
                PersonTypes = [new() { Code = "1", Name = "Persona jurídica y asimiladas" }, new() { Code = "2", Name = "Persona natural y asimiladas" }],
                TaxRegimes = [new() { Code = "48", Name = "Responsable de IVA" }, new() { Code = "49", Name = "No responsable de IVA" }],
                TaxResponsibilities = [new() { Code = "O-13", Name = "Gran contribuyente" }, new() { Code = "R-99-PN", Name = "No aplica – Otros" }],
                NoResponsibilityCode = "R-99-PN"
            }
        }
    };

    /// <summary>
    /// As production: the country routes a real provider and the simulated one is only for the tenants with the permission.
    /// </summary>
    public static ElectronicInvoicingOptions TestProviderOptions()
    {
        var options = Options();

        options.Routing = new() { ["CO"] = ["Other"] };
        options.TestProviders = ["Simulated"];

        return options;
    }

    public static IOptions<ElectronicInvoicingOptions> Options(ElectronicInvoicingOptions options) => Microsoft.Extensions.Options.Options.Create(options);

    public static IClock Clock(Instant? now = null) => new FixedClock(now ?? TestData.Now);

    public static ProviderCapabilities Capabilities(NumberingMode numbering = NumberingMode.ByPlatform, bool externalReference = true, StatusUpdatesMode updates = StatusUpdatesMode.Poll) => new(
        numbering,
        true,
        new HashSet<ElectronicDocumentType>(Enum.GetValues<ElectronicDocumentType>()),
        true,
        externalReference,
        updates,
        IdempotencyMode.LookupByNumber,
        true,
        true,
        false);

    /// <summary>
    /// Makes <c>UpdateWithRetryAsync</c> load and change like the SDK, on whatever <c>FindAsync</c> returns.
    /// </summary>
    public static void EmulateOptimisticUpdate<TRepository, TEntity>(this Mock<TRepository> repository)
        where TRepository : class, IRepositoryBase
        where TEntity : class, IEntityBase, IVersionedAggregate
    {
        repository
            .Setup(x => x.UpdateWithRetryAsync(It.IsAny<Func<Task<TEntity>>>(), It.IsAny<Func<TEntity, bool>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<Task<TEntity>>, Func<TEntity, bool>, CancellationToken>(async (load, change, _) =>
            {
                var entity = await load();

                return entity is not null && change(entity);
            });
    }

    /// <summary>
    /// The events published, flattened.
    /// </summary>
    public static List<IDomainEvent> Published(this Mock<IPubSub> pubsub) => [.. pubsub.Invocations
        .Where(x => x.Method.Name == nameof(IPubSub.PublishAsync))
        .SelectMany(x => x.Arguments[0] switch
        {
            IEnumerable<IDomainEvent> many => many,
            IDomainEvent one => [one],
            _ => []
        })];

    private sealed class FixedClock(Instant now) : IClock
    {
        public Instant GetCurrentInstant() => now;
    }
}
