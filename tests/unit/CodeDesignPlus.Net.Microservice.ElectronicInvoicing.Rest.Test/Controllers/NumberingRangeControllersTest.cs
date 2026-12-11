using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.NumberingRange;
using Microsoft.AspNetCore.Mvc;
using NodaTime;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Test.Controllers;

/// <summary>
/// Correcting, deactivating and activating a range takes the id from the route and the scope from the controller,
/// whatever the body says.
/// </summary>
public class NumberingRangeControllersTest
{
    private readonly Mock<IMediator> mediator = new();
    private readonly Guid id = Guid.NewGuid();

    private static CorrectNumberingRangeCommand Body(Guid id, bool platformIssuer = false) => new(id, "key", 990000000, 995000000, new LocalDate(2026, 1, 1), new LocalDate(2027, 12, 31)) { PlatformIssuer = platformIssuer };

    [Fact]
    public async Task NumberingRangeCorrect_BodyMarkedForThePlatformWithAnotherId_CorrectsTheRangeOfTheRouteForTheTenant()
    {
        // Act
        var result = await new NumberingRangeController(mediator.Object).CorrectNumberingRange(id, Body(Guid.NewGuid(), platformIssuer: true), CancellationToken.None);

        // Assert
        Assert.IsType<NoContentResult>(result);
        mediator.Verify(x => x.Send(It.Is<CorrectNumberingRangeCommand>(c => c.Id == id && !c.PlatformIssuer && c.From == 990000000), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PlatformNumberingRangeCorrect_Call_CorrectsTheRangeOfThePlatform()
    {
        // Act
        await new PlatformNumberingRangeController(mediator.Object).CorrectNumberingRange(id, Body(Guid.Empty), CancellationToken.None);

        // Assert
        mediator.Verify(x => x.Send(It.Is<CorrectNumberingRangeCommand>(c => c.Id == id && c.PlatformIssuer), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task NumberingRangeDeactivate_Call_DeactivatesTheRangeOfTheTenant()
    {
        // Act
        var result = await new NumberingRangeController(mediator.Object).DeactivateNumberingRange(id, CancellationToken.None);

        // Assert
        Assert.IsType<NoContentResult>(result);
        mediator.Verify(x => x.Send(It.Is<DeactivateNumberingRangeCommand>(c => c.Id == id && !c.PlatformIssuer), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PlatformNumberingRangeDeactivate_Call_DeactivatesTheRangeOfThePlatform()
    {
        // Act
        await new PlatformNumberingRangeController(mediator.Object).DeactivateNumberingRange(id, CancellationToken.None);

        // Assert
        mediator.Verify(x => x.Send(It.Is<DeactivateNumberingRangeCommand>(c => c.Id == id && c.PlatformIssuer), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task NumberingRangeActivate_Call_ActivatesTheRangeOfTheTenant()
    {
        // Act
        var result = await new NumberingRangeController(mediator.Object).ActivateNumberingRange(id, CancellationToken.None);

        // Assert
        Assert.IsType<NoContentResult>(result);
        mediator.Verify(x => x.Send(It.Is<ActivateNumberingRangeCommand>(c => c.Id == id && !c.PlatformIssuer), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PlatformNumberingRangeActivate_Call_ActivatesTheRangeOfThePlatform()
    {
        // Act
        await new PlatformNumberingRangeController(mediator.Object).ActivateNumberingRange(id, CancellationToken.None);

        // Assert
        mediator.Verify(x => x.Send(It.Is<ActivateNumberingRangeCommand>(c => c.Id == id && c.PlatformIssuer), It.IsAny<CancellationToken>()), Times.Once);
    }
}
