using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Quotas;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Quota;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Test.Helpers;
using ApplicationErrors = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Test.Quota;

public class ProviderPlanMeterTest
{
    private static readonly Instant NovemberStart = Instant.FromUtc(2026, 11, 1, 5, 0);

    private static readonly Instant DecemberStart = Instant.FromUtc(2026, 12, 1, 5, 0);

    private readonly Mock<IElectronicDocumentRepository> documents = new();

    private readonly Mock<IIssuerRepository> issuers = new();

    private readonly List<Guid> inProduction = [Guid.NewGuid(), Guid.NewGuid()];

    private ProviderPlanMeter Meter()
    {
        issuers.Setup(x => x.FindIdsByProviderAsync("Simulated", IssuerEnvironment.Production, It.IsAny<CancellationToken>())).ReturnsAsync(inProduction);

        return new ProviderPlanMeter(documents.Object, issuers.Object);
    }

    [Fact]
    public async Task MeasureAsync_DayOfTheMonth_CountsTheValidatedDocumentsOfTheIssuersInProductionInTheCalendarMonthOfThePlan()
    {
        // Arrange
        documents.Setup(x => x.CountValidatedBetweenAsync(NovemberStart, DecemberStart, inProduction, It.IsAny<CancellationToken>())).ReturnsAsync(42);

        // Act
        var month = await Meter().MeasureAsync(TestData.ProviderPlan(), new LocalDate(2026, 11, 17), CancellationToken.None);

        // Assert
        Assert.Equal((new LocalDate(2026, 11, 1), 42L, 0L), (month!.Month, month.Used, month.Overage));
    }

    [Fact]
    public async Task MeasureAsync_MonthOverTheIncludedDocuments_EstimatesTheCostOfTheOverageByTiersInTheCurrencyOfThePlan()
    {
        // Arrange: 200,010 documents: 197,000 at COP 14 and 10 at COP 10.
        documents.Setup(x => x.CountValidatedBetweenAsync(NovemberStart, DecemberStart, inProduction, It.IsAny<CancellationToken>())).ReturnsAsync(200_010);

        // Act
        var month = await Meter().MeasureAsync(TestData.ProviderPlan(), new LocalDate(2026, 11, 1), CancellationToken.None);

        // Assert
        Assert.Equal((3_000L, 197_010L, 197_000L * 1_400 + 10 * 1_000, "COP"), (month!.IncludedDocuments, month.Overage, month.EstimatedOverageCost, month.Currency));
    }

    [Fact]
    public async Task MeasureAsync_MonthBeforeTheContract_IsNull()
    {
        // Act
        var month = await Meter().MeasureAsync(TestData.ProviderPlan(), new LocalDate(2026, 10, 1), CancellationToken.None);

        // Assert
        Assert.Null(month);
    }

    [Fact]
    public async Task MeasureAsync_NoIssuerInProduction_CountsNothingWithoutAskingForTheDocuments()
    {
        // Arrange
        inProduction.Clear();

        // Act
        var month = await Meter().MeasureAsync(TestData.ProviderPlan(), new LocalDate(2026, 11, 1), CancellationToken.None);

        // Assert
        Assert.Equal(0, month!.Used);

        documents.Verify(x => x.CountValidatedBetweenAsync(It.IsAny<Instant>(), It.IsAny<Instant>(), It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task MeasureAsync_ContractThatStartsInTheMonth_CountsFromTheStartOfTheContract()
    {
        // Arrange
        var plan = TestData.ProviderPlan(validFrom: new LocalDate(2026, 11, 24));
        var signed = Instant.FromUtc(2026, 11, 24, 5, 0);

        documents.Setup(x => x.CountValidatedBetweenAsync(signed, DecemberStart, inProduction, It.IsAny<CancellationToken>())).ReturnsAsync(3);

        // Act
        var month = await Meter().MeasureAsync(plan, new LocalDate(2026, 11, 1), CancellationToken.None);

        // Assert
        Assert.Equal((signed, 3L), (month!.PeriodStart, month.Used));
    }
}

public class WatchProviderPlanCommandHandlerTest
{
    private static readonly Instant NovemberStart = Instant.FromUtc(2026, 11, 1, 5, 0);

    private readonly Mock<IProviderPlanRepository> plans = new();

    private readonly Mock<IProviderPlanMeter> meter = new();

    private readonly Mock<IProviderPlanUsageRepository> usages = new();

    private readonly Mock<IPubSub> pubsub = new();

    private readonly List<ProviderPlanAggregate> registered = [TestData.ProviderPlan()];

    public WatchProviderPlanCommandHandlerTest()
    {
        usages.EmulateOptimisticUpdate<IProviderPlanUsageRepository, ProviderPlanUsageAggregate>();
        plans.Setup(x => x.FindAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(registered);
    }

    private static ProviderPlanMonth Month(LocalDate month, Instant start, Instant end, long used, string provider = "Simulated") => new(provider, month, start, end, 3_000, used, Math.Max(0, used - 3_000), OverageTier.CostOf(used, 3_000, TestData.ProviderPlan().Tiers()), "COP");

    private WatchProviderPlanCommandHandler Handler(Instant now) => new(plans.Object, meter.Object, usages.Object, pubsub.Object, Fakes.Clock(now), Fakes.Options(Fakes.Options()));

    [Fact]
    public async Task Handle_CurrentMonth_ReturnsItsDocuments()
    {
        // Arrange
        meter.Setup(x => x.MeasureAsync(registered[0], new LocalDate(2026, 11, 1), It.IsAny<CancellationToken>())).ReturnsAsync(Month(new LocalDate(2026, 11, 1), NovemberStart, Instant.FromUtc(2026, 12, 1, 5, 0), 7));

        // Act
        var used = await Handler(TestData.Now).Handle(new WatchProviderPlanCommand(), CancellationToken.None);

        // Assert
        Assert.Equal(7, used);
    }

    [Fact]
    public async Task Handle_TwoPlans_WatchesEachWithItsOwnTerms()
    {
        // Arrange
        var other = TestData.ProviderPlan("Other");

        registered.Add(other);
        meter.Setup(x => x.MeasureAsync(registered[0], new LocalDate(2026, 11, 1), It.IsAny<CancellationToken>())).ReturnsAsync(Month(new LocalDate(2026, 11, 1), NovemberStart, Instant.FromUtc(2026, 12, 1, 5, 0), 7));
        meter.Setup(x => x.MeasureAsync(other, new LocalDate(2026, 11, 1), It.IsAny<CancellationToken>())).ReturnsAsync(Month(new LocalDate(2026, 11, 1), NovemberStart, Instant.FromUtc(2026, 12, 1, 5, 0), 5, "Other"));

        // Act
        var used = await Handler(TestData.Now).Handle(new WatchProviderPlanCommand(), CancellationToken.None);

        // Assert
        Assert.Equal(12, used);
        usages.Verify(x => x.UpdateWithRetryAsync(It.IsAny<Func<Task<ProviderPlanUsageAggregate>>>(), It.IsAny<Func<ProviderPlanUsageAggregate, bool>>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Handle_NoPlanRegistered_FailsSayingSoInsteadOfWatchingNothing()
    {
        // Arrange
        registered.Clear();

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(async () => await Handler(TestData.Now).Handle(new WatchProviderPlanCommand(), CancellationToken.None));

        // Assert
        Assert.Equal(ApplicationErrors.NoProviderPlanRegistered.GetCode(), exception.Code);
        meter.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_MonthOverTheIncludedDocuments_AnnouncesTheThresholdsWithTheOverageAndItsCost()
    {
        // Arrange
        meter.Setup(x => x.MeasureAsync(registered[0], new LocalDate(2026, 11, 1), It.IsAny<CancellationToken>())).ReturnsAsync(Month(new LocalDate(2026, 11, 1), NovemberStart, Instant.FromUtc(2026, 12, 1, 5, 0), 3_100));

        // Act
        await Handler(TestData.Now).Handle(new WatchProviderPlanCommand(), CancellationToken.None);

        // Assert
        var reached = pubsub.Published().OfType<ProviderPlanThresholdReachedDomainEvent>().ToList();

        Assert.Equal(("70,90,100", 100L, 140_000L), (string.Join(",", reached.Select(x => x.Percentage)), reached[^1].Overage, reached[^1].EstimatedOverageCost));
    }

    [Fact]
    public async Task Handle_LateNightInBogotaOnTheLastDay_CountsTheMonthOfThePlanAndNotTheOneOfUtc()
    {
        // Arrange: 22:00 of 30 November in Bogota is already 1 December in UTC.
        var now = Instant.FromUtc(2026, 12, 1, 3, 0);

        meter.Setup(x => x.MeasureAsync(registered[0], new LocalDate(2026, 11, 1), It.IsAny<CancellationToken>())).ReturnsAsync(Month(new LocalDate(2026, 11, 1), NovemberStart, Instant.FromUtc(2026, 12, 1, 5, 0), 5));

        // Act
        var used = await Handler(now).Handle(new WatchProviderPlanCommand(), CancellationToken.None);

        // Assert
        Assert.Equal(5, used);
    }

    [Fact]
    public async Task Handle_PreviousMonthCountedBeforeItsEnd_CountsItAgainToCloseIt()
    {
        // Arrange
        var now = Instant.FromUtc(2026, 12, 1, 6, 0);
        var november = ProviderPlanUsageAggregate.Start("Simulated", new LocalDate(2026, 11, 1), NovemberStart, Instant.FromUtc(2026, 12, 1, 5, 0), "COP", TestData.SystemUser);

        november.Record(2_000, TestData.ProviderPlan(expiryNoticeDays: 0), Instant.FromUtc(2026, 12, 1, 4, 0), TestData.SystemUser);

        usages.Setup(x => x.FindAsync<ProviderPlanUsageAggregate>(november.Id, It.IsAny<CancellationToken>())).ReturnsAsync(november);
        meter.Setup(x => x.MeasureAsync(registered[0], new LocalDate(2026, 11, 1), It.IsAny<CancellationToken>())).ReturnsAsync(Month(new LocalDate(2026, 11, 1), NovemberStart, Instant.FromUtc(2026, 12, 1, 5, 0), 2_050));

        // Act
        await Handler(now).Handle(new WatchProviderPlanCommand(), CancellationToken.None);

        // Assert
        Assert.Equal((2_050L, now), (november.Used, november.CountedAt));
    }

    [Fact]
    public async Task Handle_MonthOutsideTheContract_RecordsNothing()
    {
        // Act
        var used = await Handler(Instant.FromUtc(2028, 1, 10, 12, 0)).Handle(new WatchProviderPlanCommand(), CancellationToken.None);

        // Assert
        Assert.Equal(0, used);

        usages.Verify(x => x.UpdateWithRetryAsync(It.IsAny<Func<Task<ProviderPlanUsageAggregate>>>(), It.IsAny<Func<ProviderPlanUsageAggregate, bool>>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}

public class GetProviderPlanMonthQueryHandlerTest
{
    private readonly Mock<IProviderPlans> plans = new();

    private readonly Mock<IProviderPlanMeter> meter = new();

    private readonly ProviderPlanAggregate plan = TestData.ProviderPlan();

    public GetProviderPlanMonthQueryHandlerTest()
    {
        plans.Setup(x => x.ResolveAsync("Simulated", It.IsAny<CancellationToken>())).ReturnsAsync(plan);
    }

    [Fact]
    public async Task Handle_WithoutMonth_MeasuresTheCurrentMonthOfTheTimeZoneOfThePlan()
    {
        // Arrange
        var handler = new GetProviderPlanMonthQueryHandler(plans.Object, meter.Object, Fakes.Clock(Instant.FromUtc(2026, 12, 1, 3, 0)));

        // Act
        await handler.Handle(new GetProviderPlanMonthQuery("Simulated", null), CancellationToken.None);

        // Assert
        meter.Verify(x => x.MeasureAsync(plan, new LocalDate(2026, 11, 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WithAMonth_MeasuresThatMonth()
    {
        // Arrange
        var handler = new GetProviderPlanMonthQueryHandler(plans.Object, meter.Object, Fakes.Clock());

        // Act
        await handler.Handle(new GetProviderPlanMonthQuery("Simulated", new LocalDate(2027, 2, 14)), CancellationToken.None);

        // Assert
        meter.Verify(x => x.MeasureAsync(plan, new LocalDate(2027, 2, 14), It.IsAny<CancellationToken>()), Times.Once);
    }
}

public class ProviderPlansTest
{
    private readonly Mock<IProviderPlanRepository> repository = new();

    private readonly Mock<IIssuerRepository> issuers = new();

    private ProviderPlans Plans() => new(repository.Object, issuers.Object);

    [Fact]
    public async Task GetAsync_ProviderWithoutPlan_FailsSayingItIsNotRegistered()
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Plans().GetAsync("Alanube", CancellationToken.None));

        // Assert
        Assert.Equal(ApplicationErrors.ProviderPlanNotRegistered.GetCode(), exception.Code);
    }

    [Fact]
    public async Task GetAsync_ProviderWithPlan_ReturnsIt()
    {
        // Arrange
        var plan = TestData.ProviderPlan("Alanube");

        repository.Setup(x => x.FindAsync<ProviderPlanAggregate>(ProviderPlanAggregate.IdFor("Alanube"), It.IsAny<CancellationToken>())).ReturnsAsync(plan);

        // Act & Assert
        Assert.Same(plan, await Plans().GetAsync("Alanube", CancellationToken.None));
    }

    [Fact]
    public async Task OfPlatformIssuerAsync_PlatformIssuerNotRegistered_IsNull()
    {
        // Act & Assert
        Assert.Null(await Plans().OfPlatformIssuerAsync(CancellationToken.None));
    }

    [Fact]
    public async Task OfPlatformIssuerAsync_ProviderOfThePlatformIssuerWithoutPlan_IsNullSoReadingTheQuotaDoesNotFail()
    {
        // Arrange
        var issuer = TestData.RegisteredIssuer("Alanube", PlatformScope.Tenant);

        issuers.Setup(x => x.FindAsync<IssuerAggregate>(IssuerAggregate.IdFor(PlatformScope.Tenant), It.IsAny<CancellationToken>())).ReturnsAsync(issuer);

        // Act & Assert
        Assert.Null(await Plans().OfPlatformIssuerAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ResolveAsync_ProviderNamed_ReturnsItsPlan()
    {
        // Arrange
        var plan = TestData.ProviderPlan("Alanube");

        repository.Setup(x => x.FindAsync<ProviderPlanAggregate>(ProviderPlanAggregate.IdFor("Alanube"), It.IsAny<CancellationToken>())).ReturnsAsync(plan);

        // Act & Assert
        Assert.Same(plan, await Plans().ResolveAsync("Alanube", CancellationToken.None));
    }

    [Fact]
    public async Task ResolveAsync_WithoutProviderAndASinglePlan_ReturnsIt()
    {
        // Arrange
        var plan = TestData.ProviderPlan("Alanube");

        repository.Setup(x => x.FindAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync([plan]);

        // Act & Assert
        Assert.Same(plan, await Plans().ResolveAsync(null, CancellationToken.None));
    }

    [Fact]
    public async Task ResolveAsync_WithoutProviderAndNoPlan_FailsSayingNoneIsRegistered()
    {
        // Arrange
        repository.Setup(x => x.FindAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Plans().ResolveAsync(null, CancellationToken.None));

        // Assert
        Assert.Equal(ApplicationErrors.NoProviderPlanRegistered.GetCode(), exception.Code);
    }

    [Fact]
    public async Task ResolveAsync_WithoutProviderAndSeveralPlans_FailsAskingForTheProvider()
    {
        // Arrange
        repository.Setup(x => x.FindAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync([TestData.ProviderPlan("Alanube"), TestData.ProviderPlan("Simulated")]);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Plans().ResolveAsync(string.Empty, CancellationToken.None));

        // Assert
        Assert.Equal(ApplicationErrors.ProviderOfThePlanIsRequired.GetCode(), exception.Code);
    }

    [Fact]
    public async Task OfPlatformIssuerAsync_ProviderOfThePlatformIssuerWithPlan_ReturnsIt()
    {
        // Arrange
        var plan = TestData.ProviderPlan("Alanube");

        issuers.Setup(x => x.FindAsync<IssuerAggregate>(IssuerAggregate.IdFor(PlatformScope.Tenant), It.IsAny<CancellationToken>())).ReturnsAsync(TestData.RegisteredIssuer("Alanube", PlatformScope.Tenant));
        repository.Setup(x => x.FindAsync<ProviderPlanAggregate>(ProviderPlanAggregate.IdFor("Alanube"), It.IsAny<CancellationToken>())).ReturnsAsync(plan);

        // Act & Assert
        Assert.Same(plan, await Plans().OfPlatformIssuerAsync(CancellationToken.None));
    }
}
