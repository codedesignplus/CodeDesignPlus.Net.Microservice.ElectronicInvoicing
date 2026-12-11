using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Numbering;
using AppErrors = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Test.Common;

/// <summary>
/// An inactive range numbers nothing, even when whoever reads the ranges hands it over.
/// </summary>
public class NumberingServiceInactiveRangeTest
{
    private static readonly LocalDate Today = new(2026, 11, 4);

    private readonly Mock<INumberingRangeRepository> ranges = new();
    private readonly IssuerAggregate issuer = TestData.EnabledIssuer();

    private void Found(params NumberingRangeAggregate[] found) => ranges.Setup(x => x.FindByTypeAsync(TestData.Tenant, ElectronicDocumentType.Invoice, It.IsAny<CancellationToken>())).ReturnsAsync([.. found]);

    [Fact]
    public async Task SelectAsync_InactiveRangeBeforeAnActiveOne_SelectsTheActiveOne()
    {
        // Arrange: the inactive one starts first, so it would be chosen if it counted.
        var inactive = TestData.Range(issuer, from: 1, to: 100);
        var active = TestData.Range(issuer, from: 101, to: 200);

        inactive.Deactivate(TestData.User);
        Found(inactive, active);

        // Act
        var selected = await new NumberingService(ranges.Object).SelectAsync(TestData.Tenant, ElectronicDocumentType.Invoice, Today, CancellationToken.None);

        // Assert
        Assert.Same(active, selected);
    }

    [Fact]
    public async Task SelectAsync_OnlyAnInactiveRange_ThrowsNoUsableNumberingRange()
    {
        // Arrange
        var inactive = TestData.Range(issuer);

        inactive.Deactivate(TestData.User);
        Found(inactive);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => new NumberingService(ranges.Object).SelectAsync(TestData.Tenant, ElectronicDocumentType.Invoice, Today, CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.NoUsableNumberingRange.GetCode(), exception.Code);
    }

    [Fact]
    public async Task MatchAsync_NumberOnlyAnInactiveRangeCovers_ThrowsCallerNumberOutOfRange()
    {
        // Arrange
        var inactive = TestData.Range(issuer, from: 1, to: 100);
        var active = TestData.Range(issuer, from: 101, to: 200);

        inactive.Deactivate(TestData.User);
        Found(inactive, active);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => new NumberingService(ranges.Object).MatchAsync(TestData.Tenant, ElectronicDocumentType.Invoice, new DocumentNumber("SETP", 50), Today, CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.CallerNumberOutOfRange.GetCode(), exception.Code);
    }
}
