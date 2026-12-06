using CodeDesignPlus.Net.gRpc.Clients.Abstractions;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Quotas;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.ProviderPlan;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Test.Helpers;
using CodeDesignPlus.Net.ValueObjects.Financial;
using AppErrors = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Errors;
using Currency = CodeDesignPlus.Net.ValueObjects.Financial.Currency;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Test.ProviderPlan;

/// <summary>
/// The plan of a provider is registered and changed by whoever runs the platform: the prices are written in major units
/// of the currency the provider quotes them in and kept in its minor units, a provider has a single plan and a plan
/// that does not exist cannot change.
/// </summary>
public class ProviderPlanCommandsTest
{
    private readonly Mock<IProviderPlanRepository> plans = new();
    private readonly Mock<IElectronicInvoiceProviderFactory> factory = new();
    private readonly Mock<ICurrencyGrpc> currencies = new();
    private readonly Mock<IUserContext> user = new();
    private ProviderPlanAggregate? created;

    public ProviderPlanCommandsTest()
    {
        currencies.Setup(x => x.GetCurrencyAsync(It.IsAny<Guid?>(), "COP", It.IsAny<int?>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Currency.Create(Guid.NewGuid(), "Peso colombiano", "COP", "$", 2, 170));
        user.SetupGet(x => x.IdUser).Returns(TestData.User);
        plans.Setup(x => x.CreateIfAbsentAsync(It.IsAny<ProviderPlanAggregate>(), It.IsAny<CancellationToken>()))
            .Callback<ProviderPlanAggregate, CancellationToken>((plan, _) => created = plan)
            .ReturnsAsync(true);
        plans.EmulateOptimisticUpdate<IProviderPlanRepository, ProviderPlanAggregate>();
    }

    private ProviderPlanTermsReader Reader() => new(currencies.Object);

    private RegisterProviderPlanCommandHandler Register() => new(plans.Object, factory.Object, Reader(), user.Object, Fakes.Clock());

    private UpdateProviderPlanCommandHandler Update() => new(plans.Object, Reader(), user.Object, Fakes.Clock());

    private static List<ProviderPlanTierInput> Tiers(string currency = "COP") => [new(200_000, new MoneyInput(14m, currency)), new(500_000, new MoneyInput(10m, currency)), new(1_000_000, new MoneyInput(6m, currency)), new(null, new MoneyInput(4m, currency))];

    private static RegisterProviderPlanCommand Registration(string currency = "COP") => new("Alanube", 3_000, "America/Bogota", new LocalDate(2026, 11, 4), new LocalDate(2027, 11, 4), Tiers(currency), [70, 90, 100], 30);

    [Fact]
    public async Task Register_PricesInMajorUnits_KeepsThemInMinorUnitsOfTheirCurrency()
    {
        // Act
        await Register().Handle(Registration(), CancellationToken.None);

        // Assert
        Assert.Equal(
            ("Alanube", "America/Bogota", "COP", "1400,1000,600,400", TestData.User),
            (created!.Provider, created.TimeZone, created.Currency, string.Join(",", created.OverageTiers.Select(x => x.UnitPrice.Amount)), created.CreatedBy));
    }

    [Fact]
    public async Task Register_ProviderWithAPlan_FailsSayingItIsAlreadyRegistered()
    {
        // Arrange
        plans.Setup(x => x.CreateIfAbsentAsync(It.IsAny<ProviderPlanAggregate>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Register().Handle(Registration(), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal(AppErrors.ProviderPlanAlreadyRegistered.GetCode(), exception.Code);
    }

    [Fact]
    public async Task Register_CurrencyUnknownToLocations_FailsWithCurrencyNotFound()
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Register().Handle(Registration("XYZ"), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal((AppErrors.CurrencyNotFound.GetCode(), (ProviderPlanAggregate?)null), (exception.Code, created));
    }

    [Fact]
    public async Task Update_ProviderWithoutPlan_FailsSayingItIsNotRegistered()
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Update().Handle(new UpdateProviderPlanCommand(3_000, "America/Bogota", new LocalDate(2027, 11, 4), new LocalDate(2028, 11, 4), Tiers(), [70], 30) { Provider = "Alanube" }, CancellationToken.None).AsTask());

        // Assert
        Assert.Equal(AppErrors.ProviderPlanNotRegistered.GetCode(), exception.Code);
    }

    [Fact]
    public async Task Update_WithoutTheProviderOfTheRoute_FailsAsAnInvalidRequest()
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Update().Handle(new UpdateProviderPlanCommand(3_000, "America/Bogota", new LocalDate(2027, 11, 4), new LocalDate(2028, 11, 4), Tiers(), [70], 30), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal(AppErrors.InvalidRequest.GetCode(), exception.Code);
    }

    [Fact]
    public async Task Update_RenewedContract_ReplacesTheTermsOfTheStoredPlan()
    {
        // Arrange
        var stored = TestData.ProviderPlan("Alanube");

        plans.Setup(x => x.ExistsAsync<ProviderPlanAggregate>(stored.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        plans.Setup(x => x.FindAsync<ProviderPlanAggregate>(stored.Id, It.IsAny<CancellationToken>())).ReturnsAsync(stored);

        // Act
        await Update().Handle(new UpdateProviderPlanCommand(5_000, "America/Bogota", new LocalDate(2027, 11, 4), new LocalDate(2028, 11, 4), [new(null, new MoneyInput(3.5m, "COP"))], [80], 15) { Provider = "Alanube" }, CancellationToken.None);

        // Assert
        Assert.Equal(
            (5_000L, new LocalDate(2028, 11, 4), 350L, "80", 15, (Guid?)TestData.User),
            (stored.DocumentsPerMonth, stored.ValidUntil, stored.OverageTiers.Single().UnitPrice.Amount, string.Join(",", stored.AlertPercentages), stored.ExpiryNoticeDays, stored.UpdatedBy));
    }
}
