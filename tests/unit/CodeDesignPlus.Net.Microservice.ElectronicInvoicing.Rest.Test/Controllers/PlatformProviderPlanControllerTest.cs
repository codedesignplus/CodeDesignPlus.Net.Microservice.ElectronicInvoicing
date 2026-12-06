using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Quotas;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.ProviderPlan;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Quota;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Test.Controllers;

/// <summary>
/// The plans of the providers, for whoever runs the platform: registered, changed and read, and the month of a plan,
/// with its overage and its estimated cost.
/// </summary>
public class PlatformProviderPlanControllerTest
{
    private readonly Mock<IMediator> mediator = new();

    private PlatformProviderPlanController Controller() => new(mediator.Object);

    private static ProviderPlanMonth Month() => new("Alanube", new LocalDate(2026, 11, 1), Instant.FromUtc(2026, 11, 1, 5, 0), Instant.FromUtc(2026, 12, 1, 5, 0), 3_000, 3_500, 500, 700_000, "COP");

    private static List<ProviderPlanTierInput> Tiers() => [new(200_000, new MoneyInput(14m, "COP")), new(null, new MoneyInput(4m, "COP"))];

    [Fact]
    public async Task GetMonth_DayOfAMonth_AsksForThatMonth()
    {
        // Arrange
        var month = Month();

        mediator.Setup(x => x.Send(It.Is<GetProviderPlanMonthQuery>(q => q.Month == new LocalDate(2026, 11, 17)), It.IsAny<CancellationToken>())).ReturnsAsync(month);

        // Act
        var result = await Controller().GetMonth(null, "2026-11-17", CancellationToken.None);

        // Assert
        Assert.Same(month, Assert.IsType<OkObjectResult>(result).Value);
    }

    [Fact]
    public async Task GetMonth_WithoutMonth_AsksForTheCurrentOne()
    {
        // Arrange
        mediator.Setup(x => x.Send(It.Is<GetProviderPlanMonthQuery>(q => q.Month == null), It.IsAny<CancellationToken>())).ReturnsAsync(Month());

        // Act
        var result = await Controller().GetMonth(null, null, CancellationToken.None);

        // Assert
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task GetMonth_Provider_AsksForTheMonthOfItsPlan()
    {
        // Arrange
        mediator.Setup(x => x.Send(It.Is<GetProviderPlanMonthQuery>(q => q.Provider == "Alanube" && q.Month == null), It.IsAny<CancellationToken>())).ReturnsAsync(Month());

        // Act
        var result = await Controller().GetMonth("Alanube", null, CancellationToken.None);

        // Assert
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task GetMonth_MonthTheContractDoesNotCover_AnswersNoContent()
    {
        // Act
        var result = await Controller().GetMonth(null, "2020-01-01", CancellationToken.None);

        // Assert
        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task GetMonth_TextThatIsNotADate_ThrowsInvalidDate()
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Controller().GetMonth(null, "2026-11", CancellationToken.None));

        // Assert
        Assert.Equal(Infrastructure.Errors.InvalidDate.GetCode(), exception.Code);
    }

    [Fact]
    public async Task GetProviderPlans_Registered_AnswersThemAsTheyAre()
    {
        // Arrange
        List<ProviderPlanDto> plans = [new() { Provider = "Alanube" }];

        mediator.Setup(x => x.Send(It.IsAny<GetProviderPlansQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(plans);

        // Act
        var result = await Controller().GetProviderPlans(CancellationToken.None);

        // Assert
        Assert.Same(plans, Assert.IsType<OkObjectResult>(result).Value);
    }

    [Fact]
    public async Task GetProviderPlan_Provider_AsksForItsPlan()
    {
        // Arrange
        var plan = new ProviderPlanDto { Provider = "Alanube" };

        mediator.Setup(x => x.Send(It.Is<GetProviderPlanQuery>(q => q.Provider == "Alanube"), It.IsAny<CancellationToken>())).ReturnsAsync(plan);

        // Act
        var result = await Controller().GetProviderPlan("Alanube", CancellationToken.None);

        // Assert
        Assert.Same(plan, Assert.IsType<OkObjectResult>(result).Value);
    }

    [Fact]
    public async Task RegisterProviderPlan_Plan_SendsItAndAnswersNoContent()
    {
        // Arrange
        var command = new RegisterProviderPlanCommand("Alanube", 3_000, "America/Bogota", new LocalDate(2026, 11, 4), new LocalDate(2027, 11, 4), Tiers(), [70, 90, 100], 30);

        // Act
        var result = await Controller().RegisterProviderPlan(command, CancellationToken.None);

        // Assert
        Assert.IsType<NoContentResult>(result);
        mediator.Verify(x => x.Send(command, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateProviderPlan_ProviderOfTheRoute_IsTheOneSent()
    {
        // Arrange
        var command = new UpdateProviderPlanCommand(3_000, "America/Bogota", new LocalDate(2027, 11, 4), new LocalDate(2028, 11, 4), Tiers(), [70, 90, 100], 30) { Provider = "Other" };

        // Act
        var result = await Controller().UpdateProviderPlan("Alanube", command, CancellationToken.None);

        // Assert
        Assert.IsType<NoContentResult>(result);
        mediator.Verify(x => x.Send(It.Is<UpdateProviderPlanCommand>(c => c.Provider == "Alanube" && c.ValidUntil == new LocalDate(2028, 11, 4)), It.IsAny<CancellationToken>()), Times.Once);
    }
}
