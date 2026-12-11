using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Issuers;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.NumberingRange;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Test.Helpers;
using AppErrors = CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Test.NumberingRange;

public class NumberingRangeCorrectionCommandsTest
{
    private static readonly LocalDate ValidFrom = new(2026, 1, 1);
    private static readonly LocalDate ValidUntil = new(2027, 12, 31);

    private readonly Mock<INumberingRangeRepository> ranges = new();
    private readonly Mock<IElectronicDocumentRepository> documents = new();
    private readonly Mock<IUserContext> user = new();
    private readonly Mock<IPubSub> pubsub = new();

    public NumberingRangeCorrectionCommandsTest()
    {
        user.Setup(x => x.Tenant).Returns(TestData.Tenant);
        user.Setup(x => x.IdUser).Returns(TestData.User);
        ranges.EmulateOptimisticUpdate<INumberingRangeRepository, NumberingRangeAggregate>();
    }

    /// <summary>
    /// A range already saved for an issuer: with a version, and without the events of its creation.
    /// </summary>
    private NumberingRangeAggregate Stored(Guid tenant, long from = 990000000, long to = 995000000)
    {
        var range = TestData.Range(TestData.EnabledIssuer(tenant: tenant), from: from, to: to);

        range.GetAndClearEvents();
        typeof(NumberingRangeAggregate).GetProperty(nameof(NumberingRangeAggregate.Version))!.SetValue(range, 1L);
        ranges.Setup(x => x.FindAsync<NumberingRangeAggregate>(range.Id, It.IsAny<CancellationToken>())).ReturnsAsync(range);

        return range;
    }

    private CorrectNumberingRangeCommandHandler CorrectHandler() => new(ranges.Object, documents.Object, user.Object, pubsub.Object);

    /// <summary>
    /// The documents of the issuer of a range already carry these consecutives inside it.
    /// </summary>
    private void DocumentsUsed(NumberingRangeAggregate range, long lowest, long highest)
    {
        documents.Setup(x => x.FindLowestConsecutiveAsync(range.IssuerId, range.DocumentType, range.Prefix, range.From, range.To, It.IsAny<CancellationToken>())).ReturnsAsync(lowest);
        documents.Setup(x => x.FindHighestConsecutiveAsync(range.IssuerId, range.DocumentType, range.Prefix, range.From, range.To, It.IsAny<CancellationToken>())).ReturnsAsync(highest);
    }

    [Fact]
    public async Task Correct_RangeOfTheTenant_SavesItAndPublishesTheCorrectedResolution()
    {
        // Arrange
        var range = Stored(TestData.Tenant, from: 991148966);

        // Act
        await CorrectHandler().Handle(new CorrectNumberingRangeCommand(range.Id, null, 990000000, 995000000, ValidFrom, ValidUntil), CancellationToken.None);

        // Assert
        var published = pubsub.Published();

        Assert.Equal((990000000L, 990000000L, 1), (range.From, Assert.Single(published.OfType<NumberingRangeRegisteredDomainEvent>()).From, published.OfType<NumberingRangeCorrectedDomainEvent>().Count()));
    }

    [Fact]
    public async Task Correct_RangeOfThePlatformFromItsEndpoint_CorrectsIt()
    {
        // Arrange
        var range = Stored(PlatformScope.Tenant, from: 991148966);

        // Act
        await CorrectHandler().Handle(new CorrectNumberingRangeCommand(range.Id, null, 990000000, 995000000, ValidFrom, ValidUntil) { PlatformIssuer = true }, CancellationToken.None);

        // Assert
        Assert.Equal((990000000L, true), (range.From, Assert.Single(pubsub.Published().OfType<NumberingRangeCorrectedDomainEvent>()).PlatformIssuer));
    }

    [Fact]
    public async Task Correct_RangeOfThePlatformFromTheTenantsEndpoint_IsNotFound()
    {
        // Arrange
        var range = Stored(PlatformScope.Tenant, from: 991148966);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => CorrectHandler().Handle(new CorrectNumberingRangeCommand(range.Id, null, 990000000, 995000000, ValidFrom, ValidUntil), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal((AppErrors.NumberingRangeNotFound.GetCode(), 991148966L, 0), (exception.Code, range.From, pubsub.Published().Count));
    }

    [Fact]
    public async Task Correct_RangeOfAnotherTenant_IsNotFound()
    {
        // Arrange
        var range = Stored(Guid.NewGuid());

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => CorrectHandler().Handle(new CorrectNumberingRangeCommand(range.Id, null, 990000000, 999000000, ValidFrom, ValidUntil), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal((AppErrors.NumberingRangeNotFound.GetCode(), 995000000L), (exception.Code, range.To));
    }

    [Fact]
    public async Task Correct_RangeThatDoesNotExist_IsNotFound()
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => CorrectHandler().Handle(new CorrectNumberingRangeCommand(Guid.NewGuid(), null, 1, 10, ValidFrom, ValidUntil), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal(AppErrors.NumberingRangeNotFound.GetCode(), exception.Code);
    }

    [Fact]
    public async Task Correct_LastNumberBelowTheLastDocumentOfTheCaller_IsRefusedAndPublishesNothing()
    {
        // Arrange: Los Guayacanes numbers from ms-invoicing; the range still says 990000000 as its next number, but the
        // documents went up to 992868063.
        var range = Stored(TestData.Tenant);

        DocumentsUsed(range, 990000000, 992868063);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => CorrectHandler().Handle(new CorrectNumberingRangeCommand(range.Id, null, 990000000, 990000005, ValidFrom, ValidUntil), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal((DomainErrors.NumberingRangeNextOutOfRange.GetCode(), 995000000L, 0), (exception.Code, range.To, pubsub.Published().Count));
    }

    [Fact]
    public async Task Correct_FirstNumberAboveTheFirstDocument_IsRefused()
    {
        // Arrange
        var range = Stored(TestData.Tenant);

        DocumentsUsed(range, 990000000, 992868063);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => CorrectHandler().Handle(new CorrectNumberingRangeCommand(range.Id, null, 990000001, 995000000, ValidFrom, ValidUntil), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal((DomainErrors.NumberingRangeFirstNumberAboveUsed.GetCode(), 990000000L), (exception.Code, range.From));
    }

    [Fact]
    public async Task Correct_RangeOfThePlatformThatKeepsItsDocuments_IsSaved()
    {
        // Arrange
        var range = Stored(PlatformScope.Tenant);

        DocumentsUsed(range, 990000000, 992868063);

        // Act
        await CorrectHandler().Handle(new CorrectNumberingRangeCommand(range.Id, null, 990000000, 992868063, ValidFrom, ValidUntil) { PlatformIssuer = true }, CancellationToken.None);

        // Assert
        Assert.Equal((992868063L, 1), (range.To, pubsub.Published().OfType<NumberingRangeCorrectedDomainEvent>().Count()));
    }

    [Fact]
    public async Task Correct_SameValues_PublishesNothing()
    {
        // Arrange
        var range = Stored(TestData.Tenant);

        // Act
        await CorrectHandler().Handle(new CorrectNumberingRangeCommand(range.Id, null, 990000000, 995000000, ValidFrom, ValidUntil), CancellationToken.None);

        // Assert
        Assert.Empty(pubsub.Published());
    }

    [Fact]
    public async Task Deactivate_RangeOfTheTenant_DeactivatesItAndPublishesIt()
    {
        // Arrange
        var range = Stored(TestData.Tenant);

        // Act
        await new DeactivateNumberingRangeCommandHandler(ranges.Object, user.Object, pubsub.Object).Handle(new DeactivateNumberingRangeCommand(range.Id), CancellationToken.None);

        // Assert
        Assert.Equal((false, true), (range.IsActive, pubsub.Published().Single() is NumberingRangeDeactivatedDomainEvent));
    }

    [Fact]
    public async Task Deactivate_RangeOfThePlatformFromItsEndpoint_DeactivatesIt()
    {
        // Arrange
        var range = Stored(PlatformScope.Tenant);

        // Act
        await new DeactivateNumberingRangeCommandHandler(ranges.Object, user.Object, pubsub.Object).Handle(new DeactivateNumberingRangeCommand(range.Id) { PlatformIssuer = true }, CancellationToken.None);

        // Assert
        Assert.False(range.IsActive);
    }

    [Fact]
    public async Task Deactivate_RangeOfAnotherTenant_IsNotFound()
    {
        // Arrange
        var range = Stored(Guid.NewGuid());

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => new DeactivateNumberingRangeCommandHandler(ranges.Object, user.Object, pubsub.Object).Handle(new DeactivateNumberingRangeCommand(range.Id), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal((AppErrors.NumberingRangeNotFound.GetCode(), true), (exception.Code, range.IsActive));
    }

    [Fact]
    public async Task Deactivate_AlreadyInactive_PublishesNothing()
    {
        // Arrange
        var range = Stored(TestData.Tenant);

        range.Deactivate(TestData.User);
        range.GetAndClearEvents();

        // Act
        await new DeactivateNumberingRangeCommandHandler(ranges.Object, user.Object, pubsub.Object).Handle(new DeactivateNumberingRangeCommand(range.Id), CancellationToken.None);

        // Assert
        Assert.Empty(pubsub.Published());
    }

    [Fact]
    public async Task Activate_InactiveRangeOfTheTenant_ActivatesItAndPublishesIt()
    {
        // Arrange
        var range = Stored(TestData.Tenant);

        range.Deactivate(TestData.User);
        range.GetAndClearEvents();

        // Act
        await new ActivateNumberingRangeCommandHandler(ranges.Object, user.Object, pubsub.Object).Handle(new ActivateNumberingRangeCommand(range.Id), CancellationToken.None);

        // Assert
        Assert.Equal((true, true), (range.IsActive, pubsub.Published().Single() is NumberingRangeActivatedDomainEvent));
    }

    [Fact]
    public async Task Activate_RangeOfTheTenantFromThePlatformsEndpoint_IsNotFound()
    {
        // Arrange
        var range = Stored(TestData.Tenant);

        range.Deactivate(TestData.User);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => new ActivateNumberingRangeCommandHandler(ranges.Object, user.Object, pubsub.Object).Handle(new ActivateNumberingRangeCommand(range.Id) { PlatformIssuer = true }, CancellationToken.None).AsTask());

        // Assert
        Assert.Equal((AppErrors.NumberingRangeNotFound.GetCode(), false), (exception.Code, range.IsActive));
    }

    [Fact]
    public async Task Correct_DeletedRange_IsNotFoundAndKeepsItsValues()
    {
        // Arrange
        var range = Stored(TestData.Tenant, from: 991148966);

        range.IsDeleted = true;

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => CorrectHandler().Handle(new CorrectNumberingRangeCommand(range.Id, null, 990000000, 995000000, ValidFrom, ValidUntil), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal((AppErrors.NumberingRangeNotFound.GetCode(), 991148966L, 0), (exception.Code, range.From, pubsub.Published().Count));
    }

    [Fact]
    public async Task Deactivate_DeletedRange_IsNotFound()
    {
        // Arrange
        var range = Stored(TestData.Tenant);

        range.IsDeleted = true;

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => new DeactivateNumberingRangeCommandHandler(ranges.Object, user.Object, pubsub.Object).Handle(new DeactivateNumberingRangeCommand(range.Id), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal((AppErrors.NumberingRangeNotFound.GetCode(), true, 0), (exception.Code, range.IsActive, pubsub.Published().Count));
    }

    [Fact]
    public async Task Activate_DeletedInactiveRange_IsNotFoundAndStaysInactive()
    {
        // Arrange
        var range = Stored(TestData.Tenant);

        range.Deactivate(TestData.User);
        range.GetAndClearEvents();
        range.IsDeleted = true;

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => new ActivateNumberingRangeCommandHandler(ranges.Object, user.Object, pubsub.Object).Handle(new ActivateNumberingRangeCommand(range.Id), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal((AppErrors.NumberingRangeNotFound.GetCode(), false, 0), (exception.Code, range.IsActive, pubsub.Published().Count));
    }
}

public class NumberingRangeCorrectionValidatorsTest
{
    private static readonly LocalDate ValidFrom = new(2026, 1, 1);
    private static readonly LocalDate ValidUntil = new(2027, 12, 31);

    [Fact]
    public void CorrectValidator_LastNumberBelowTheFirst_IsRefusedWithItsCode()
    {
        // Act
        var result = new CorrectNumberingRangeValidator().Validate(new CorrectNumberingRangeCommand(Guid.NewGuid(), null, 100, 99, ValidFrom, ValidUntil));

        // Assert
        Assert.Contains(result.Errors, x => x.PropertyName == nameof(CorrectNumberingRangeCommand.To) && x.ErrorCode == DomainErrors.NumberingRangeEndsBeforeItStarts.GetCode());
    }

    [Fact]
    public void CorrectValidator_ValidityReversed_IsRefusedWithItsCode()
    {
        // Act
        var result = new CorrectNumberingRangeValidator().Validate(new CorrectNumberingRangeCommand(Guid.NewGuid(), null, 1, 10, ValidUntil, ValidFrom));

        // Assert
        Assert.Contains(result.Errors, x => x.PropertyName == nameof(CorrectNumberingRangeCommand.ValidUntil) && x.ErrorCode == DomainErrors.NumberingRangeValidityIsReversed.GetCode());
    }

    [Fact]
    public void CorrectValidator_WithoutId_IsRefused()
    {
        // Act
        var result = new CorrectNumberingRangeValidator().Validate(new CorrectNumberingRangeCommand(Guid.Empty, null, 1, 10, ValidFrom, ValidUntil));

        // Assert
        Assert.Contains(result.Errors, x => x.PropertyName == nameof(CorrectNumberingRangeCommand.Id));
    }

    [Fact]
    public void CorrectValidator_ValidCorrectionWithoutTechnicalKey_IsValid()
    {
        // Act
        var result = new CorrectNumberingRangeValidator().Validate(new CorrectNumberingRangeCommand(Guid.NewGuid(), null, 990000000, 995000000, ValidFrom, ValidUntil));

        // Assert
        Assert.True(result.IsValid);
    }

    [Fact]
    public void DeactivateAndActivateValidators_WithoutId_AreRefused()
    {
        // Act
        var deactivate = new DeactivateNumberingRangeValidator().Validate(new DeactivateNumberingRangeCommand(Guid.Empty));
        var activate = new ActivateNumberingRangeValidator().Validate(new ActivateNumberingRangeCommand(Guid.Empty));

        // Assert
        Assert.Equal((false, false), (deactivate.IsValid, activate.IsValid));
    }
}

public class GetNumberingRangesQueryHandlerTest
{
    [Fact]
    public async Task Handle_InactiveRange_IsListedAsInactive()
    {
        // Arrange
        var ranges = new Mock<INumberingRangeRepository>();
        var user = new Mock<IUserContext>();
        var range = TestData.Range(TestData.EnabledIssuer());

        range.Deactivate(TestData.User);
        user.Setup(x => x.Tenant).Returns(TestData.Tenant);
        ranges.Setup(x => x.FindAllAsync(TestData.Tenant, null, It.IsAny<CancellationToken>())).ReturnsAsync([range]);

        // Act
        var listed = await new GetNumberingRangesQueryHandler(ranges.Object, new Mock<IElectronicDocumentRepository>().Object, user.Object).Handle(new GetNumberingRangesQuery(null), CancellationToken.None);

        // Assert
        Assert.Equal((range.Id, false), (listed.Single().Id, listed.Single().IsActive));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_CallerNumberedPastTheNext_CountsFromTheLastDocument(bool platform)
    {
        // Arrange: Los Guayacanes (or the platform) numbers SETP from its own sequence; the range never moved its next
        // number from 990000000, but the documents went up to 992868063.
        var tenant = platform ? PlatformScope.Tenant : TestData.Tenant;
        var ranges = new Mock<INumberingRangeRepository>();
        var documents = new Mock<IElectronicDocumentRepository>();
        var user = new Mock<IUserContext>();
        var range = TestData.Range(TestData.EnabledIssuer(tenant: tenant), from: 990000000, to: 995000000);

        user.Setup(x => x.Tenant).Returns(TestData.Tenant);
        ranges.Setup(x => x.FindAllAsync(tenant, null, It.IsAny<CancellationToken>())).ReturnsAsync([range]);
        documents.Setup(x => x.FindHighestConsecutiveAsync(range.IssuerId, range.DocumentType, range.Prefix, 990000000, 995000000, It.IsAny<CancellationToken>())).ReturnsAsync(992868063L);

        // Act
        var listed = await new GetNumberingRangesQueryHandler(ranges.Object, documents.Object, user.Object).Handle(new GetNumberingRangesQuery(null) { PlatformIssuer = platform }, CancellationToken.None);

        // Assert
        var shown = listed.Single();

        Assert.Equal((992868063L, 992868064L, 2131937L), (shown.LastUsed.GetValueOrDefault(), shown.Next, shown.Remaining));
    }

    [Fact]
    public async Task Handle_NoDocumentInTheRange_ShowsItUnused()
    {
        // Arrange
        var ranges = new Mock<INumberingRangeRepository>();
        var user = new Mock<IUserContext>();
        var range = TestData.Range(TestData.EnabledIssuer(), from: 1, to: 5000);

        user.Setup(x => x.Tenant).Returns(TestData.Tenant);
        ranges.Setup(x => x.FindAllAsync(TestData.Tenant, null, It.IsAny<CancellationToken>())).ReturnsAsync([range]);

        // Act
        var listed = await new GetNumberingRangesQueryHandler(ranges.Object, new Mock<IElectronicDocumentRepository>().Object, user.Object).Handle(new GetNumberingRangesQuery(null), CancellationToken.None);

        // Assert
        var shown = listed.Single();

        Assert.Equal(((long?)null, 1L, 5000L), (shown.LastUsed, shown.Next, shown.Remaining));
    }
}
