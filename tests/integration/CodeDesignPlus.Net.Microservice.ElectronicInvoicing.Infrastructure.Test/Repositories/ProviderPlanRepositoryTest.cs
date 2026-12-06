using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Tests.Shared;
using NodaTime;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Infrastructure.Test.Repositories;

/// <summary>
/// The plans of the providers against a real Mongo: one per provider however many operators register it at once, and
/// every term read back as it was written, with the prices in the currency the provider quotes them in.
/// </summary>
[Collection(MongoContainerFixture.Collection)]
public class ProviderPlanRepositoryTest
{
    private readonly IProviderPlanRepository plans;

    public ProviderPlanRepositoryTest(MongoContainerFixture fixture)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mongo:Enable"] = "true",
                ["Mongo:ConnectionString"] = fixture.ConnectionString,
                ["Mongo:Database"] = $"db-ms-electronicinvoicing-{Guid.NewGuid():N}",
                ["Mongo:RegisterHealthCheck"] = "false",
            })
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddMongo<Startup>(configuration);

        plans = services.BuildServiceProvider().GetRequiredService<IProviderPlanRepository>();
    }

    [Fact]
    public async Task CreateIfAbsentAsync_NewPlan_ReadsBackEveryTermWithThePricesInTheirCurrency()
    {
        // Arrange
        var plan = TestData.ProviderPlan("Alanube", new LocalDate(2026, 11, 4), new LocalDate(2027, 11, 4));

        // Act
        var created = await plans.CreateIfAbsentAsync(plan, CancellationToken.None);

        // Assert
        var stored = await plans.FindAsync<ProviderPlanAggregate>(ProviderPlanAggregate.IdFor("Alanube"), CancellationToken.None);

        Assert.Equal(
            (true, PlatformScope.Tenant, "Alanube", 3_000L, "America/Bogota", new LocalDate(2026, 11, 4), new LocalDate(2027, 11, 4), "COP", "70,90,100", 30),
            (created, stored.Tenant, stored.Provider, stored.DocumentsPerMonth, stored.TimeZone, stored.ValidFrom, stored.ValidUntil, stored.Currency, string.Join(",", stored.AlertPercentages), stored.ExpiryNoticeDays));
        Assert.Equal(
            "200000:1400 COP|500000:1000 COP|1000000:600 COP|:400 COP",
            string.Join("|", stored.OverageTiers.Select(x => $"{x.UpTo}:{x.UnitPrice.Amount} {x.UnitPrice.Currency}")));
    }

    [Fact]
    public async Task CreateIfAbsentAsync_ProviderWithAPlan_IsRefusedAndKeepsTheFirstOne()
    {
        // Arrange
        await plans.CreateIfAbsentAsync(TestData.ProviderPlan("Alanube"), CancellationToken.None);

        // Act
        var created = await plans.CreateIfAbsentAsync(TestData.ProviderPlan("Alanube", validUntil: new LocalDate(2030, 1, 1)), CancellationToken.None);

        // Assert
        var stored = await plans.FindAsync<ProviderPlanAggregate>(ProviderPlanAggregate.IdFor("Alanube"), CancellationToken.None);

        Assert.Equal((false, new LocalDate(2027, 11, 1)), (created, stored.ValidUntil));
    }

    [Fact]
    public async Task FindAllAsync_SeveralProviders_ListsThemByProvider()
    {
        // Arrange
        await plans.CreateIfAbsentAsync(TestData.ProviderPlan("Simulated"), CancellationToken.None);
        await plans.CreateIfAbsentAsync(TestData.ProviderPlan("Alanube"), CancellationToken.None);

        // Act
        var found = await plans.FindAllAsync(CancellationToken.None);

        // Assert
        Assert.Equal(["Alanube", "Simulated"], found.Select(x => x.Provider));
    }

    [Fact]
    public async Task UpdateWithRetryAsync_NewTerms_ReadsThemBack()
    {
        // Arrange
        await plans.CreateIfAbsentAsync(TestData.ProviderPlan("Alanube"), CancellationToken.None);

        var renewed = TestData.PlanTerms(new LocalDate(2027, 11, 1), new LocalDate(2028, 11, 1), 45);

        // Act
        await plans.UpdateWithRetryAsync(
            () => plans.FindAsync<ProviderPlanAggregate>(ProviderPlanAggregate.IdFor("Alanube"), CancellationToken.None),
            plan =>
            {
                plan.Update(renewed, TestData.User, TestData.Now);

                return true;
            },
            CancellationToken.None);

        // Assert
        var stored = await plans.FindAsync<ProviderPlanAggregate>(ProviderPlanAggregate.IdFor("Alanube"), CancellationToken.None);

        Assert.Equal((new LocalDate(2028, 11, 1), 45, 2L), (stored.ValidUntil, stored.ExpiryNoticeDays, stored.Version));
    }
}
