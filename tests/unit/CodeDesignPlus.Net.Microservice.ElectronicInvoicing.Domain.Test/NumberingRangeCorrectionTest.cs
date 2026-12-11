namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.Test;

public class NumberingRangeCorrectionTest
{
    private static readonly LocalDate Today = new(2026, 11, 4);
    private static readonly LocalDate ValidFrom = new(2026, 1, 1);
    private static readonly LocalDate ValidUntil = new(2027, 12, 31);

    private static NumberingRangeAggregate Range(long from = 1, long to = 100)
    {
        var range = NumberingRangeAggregate.Create(TestData.Tenant, Guid.NewGuid(), TestData.Resolution(from: from, to: to), NumberingSource.Platform, TestData.User);

        range.GetAndClearEvents();

        return range;
    }

    [Fact]
    public void Correct_FirstNumberRegisteredTooHigh_LowersItAndKeepsTheNextNumberGiven()
    {
        // Arrange: the range of the platform registered at 991148966 instead of 990000000, with two numbers given.
        var range = Range(from: 991148966, to: 995000000);

        range.Reserve(Today);
        range.Reserve(Today);

        // Act
        var corrected = range.Correct(null, 990000000, 995000000, ValidFrom, ValidUntil, null, null, TestData.User);

        // Assert
        Assert.Equal((true, 990000000L, 991148968L), (corrected, range.From, range.Next));
    }

    [Fact]
    public void Correct_FirstNumberAboveTheNext_RaisesTheNextToIt()
    {
        // Arrange
        var range = Range(from: 1, to: 100);

        // Act
        range.Correct(null, 50, 100, ValidFrom, ValidUntil, null, null, TestData.User);

        // Assert
        Assert.Equal(50L, range.Next);
    }

    [Fact]
    public void Correct_NumbersGivenDoNotFit_ThrowsNumberingRangeNextOutOfRange()
    {
        // Arrange: ten numbers given, so the next one is 11.
        var range = Range(from: 1, to: 100);

        for (var i = 0; i < 10; i++)
        {
            range.Reserve(Today);
        }

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => range.Correct(null, 1, 9, ValidFrom, ValidUntil, null, null, TestData.User));

        // Assert
        Assert.Equal((Errors.NumberingRangeNextOutOfRange.GetCode(), 100L, 11L), (exception.Code, range.To, range.Next));
    }

    [Fact]
    public void Correct_LastNumberIsTheLastOneGiven_IsAcceptedAndLeavesTheRangeUsedUp()
    {
        // Arrange
        var range = Range(from: 1, to: 100);

        for (var i = 0; i < 10; i++)
        {
            range.Reserve(Today);
        }

        // Act
        range.Correct(null, 1, 10, ValidFrom, ValidUntil, null, null, TestData.User);

        // Assert
        Assert.Equal((10L, 0L, false), (range.To, range.Remaining, range.IsUsableOn(Today)));
    }

    [Fact]
    public void Correct_LastNumberBelowTheLastUsedByTheCaller_ThrowsNumberingRangeNextOutOfRange()
    {
        // Arrange: Los Guayacanes numbers SETP from ms-invoicing, so the next number stays at the first one while the
        // documents already went up to 992868063.
        var range = Range(from: 990000000, to: 995000000);

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => range.Correct(null, 990000000, 990000005, ValidFrom, ValidUntil, 990000000, 992868063, TestData.User));

        // Assert
        Assert.Equal((Errors.NumberingRangeNextOutOfRange.GetCode(), 995000000L, 0), (exception.Code, range.To, range.GetAndClearEvents().Count));
    }

    [Fact]
    public void Correct_LastNumberIsTheLastUsedByTheCaller_IsAccepted()
    {
        // Arrange: the point of sale of Los Guayacanes used POSG 1 to 5 from its own sequence.
        var range = Range(from: 1, to: 5000);

        // Act
        var corrected = range.Correct(null, 1, 5, ValidFrom, ValidUntil, 1, 5, TestData.User);

        // Assert
        Assert.Equal((true, 5L, 0L), (corrected, range.To, range.RemainingAfter(5)));
    }

    [Fact]
    public void Correct_FirstNumberAboveTheFirstUsed_ThrowsNumberingRangeFirstNumberAboveUsed()
    {
        // Arrange: the document 990000000 was already issued with this range.
        var range = Range(from: 990000000, to: 995000000);

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => range.Correct(null, 990000001, 995000000, ValidFrom, ValidUntil, 990000000, 992868063, TestData.User));

        // Assert
        Assert.Equal((Errors.NumberingRangeFirstNumberAboveUsed.GetCode(), 990000000L), (exception.Code, range.From));
    }

    [Fact]
    public void Correct_FirstNumberIsTheFirstUsed_IsAccepted()
    {
        // Arrange
        var range = Range(from: 1, to: 5000);

        // Act
        var corrected = range.Correct(null, 3, 5000, ValidFrom, ValidUntil, 3, 5, TestData.User);

        // Assert
        Assert.Equal((true, 3L), (corrected, range.From));
    }

    [Fact]
    public void LastUsed_CallerWentPastTheNext_IsTheHighestItUsed()
    {
        // Arrange
        var range = Range(from: 990000000, to: 995000000);

        // Act
        var last = range.LastUsed(992868063);

        // Assert
        Assert.Equal((992868063L, 992868064L, 2131937L), (last, range.NextAfter(992868063), range.RemainingAfter(992868063)));
    }

    [Fact]
    public void LastUsed_NothingUsed_IsNullAndTheNextIsTheFirst()
    {
        // Arrange
        var range = Range(from: 1, to: 100);

        // Act
        var last = range.LastUsed(null);

        // Assert
        Assert.Equal(((long?)null, 1L, 100L), (last, range.NextAfter(null), range.RemainingAfter(null)));
    }

    [Fact]
    public void LastUsed_ServiceGaveMoreThanTheDocumentsCarry_IsTheLastGiven()
    {
        // Arrange: three numbers given, but only the first one reached a document.
        var range = Range(from: 1, to: 100);

        range.Reserve(Today);
        range.Reserve(Today);
        range.Reserve(Today);

        // Act
        var last = range.LastUsed(1);

        // Assert
        Assert.Equal((3L, 4L, 97L), (last.GetValueOrDefault(), range.NextAfter(1), range.RemainingAfter(1)));
    }

    [Fact]
    public void Correct_LastNumberBelowTheFirst_ThrowsNumberingRangeEndsBeforeItStarts()
    {
        // Arrange
        var range = Range();

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => range.Correct(null, 100, 99, ValidFrom, ValidUntil, null, null, TestData.User));

        // Assert
        Assert.Equal(Errors.NumberingRangeEndsBeforeItStarts.GetCode(), exception.Code);
    }

    [Fact]
    public void Correct_ValidityEndsBeforeItStarts_ThrowsNumberingRangeValidityIsReversed()
    {
        // Arrange
        var range = Range();

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => range.Correct(null, 1, 100, ValidUntil, ValidFrom, null, null, TestData.User));

        // Assert
        Assert.Equal(Errors.NumberingRangeValidityIsReversed.GetCode(), exception.Code);
    }

    [Fact]
    public void Correct_NegativeFirstNumber_ThrowsNumberingRangeIsInvalid()
    {
        // Arrange
        var range = Range();

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => range.Correct(null, -1, 100, ValidFrom, ValidUntil, null, null, TestData.User));

        // Assert
        Assert.Equal(Errors.NumberingRangeIsInvalid.GetCode(), exception.Code);
    }

    [Fact]
    public void Correct_SameValues_ChangesNothingAndRaisesNothing()
    {
        // Arrange
        var range = Range();

        // Act
        var corrected = range.Correct("technical-key-of-test", 1, 100, ValidFrom, ValidUntil, null, null, TestData.User);

        // Assert
        Assert.Equal((false, 0), (corrected, range.GetAndClearEvents().Count));
    }

    [Fact]
    public void Correct_BlankTechnicalKey_KeepsTheOneItHas()
    {
        // Arrange
        var range = Range();

        // Act
        range.Correct(" ", 1, 200, ValidFrom, ValidUntil, null, null, TestData.User);

        // Assert
        Assert.Equal("technical-key-of-test", range.TechnicalKey);
    }

    [Fact]
    public void Correct_NewTechnicalKey_ReplacesIt()
    {
        // Arrange
        var range = Range();

        // Act
        var corrected = range.Correct("new-key", 1, 100, ValidFrom, ValidUntil, null, null, TestData.User);

        // Assert
        Assert.Equal((true, "new-key"), (corrected, range.TechnicalKey));
    }

    [Fact]
    public void Correct_Changed_AnnouncesTheCorrectionAndTheResolutionAsItStandsNow()
    {
        // Arrange
        var range = Range(from: 1, to: 100);

        // Act
        range.Correct(null, 1, 500, ValidFrom, ValidUntil, null, null, TestData.SystemUser);

        // Assert
        var events = range.GetAndClearEvents();
        var corrected = Assert.Single(events.OfType<NumberingRangeCorrectedDomainEvent>());
        var registered = Assert.Single(events.OfType<NumberingRangeRegisteredDomainEvent>());

        Assert.Equal((100L, 500L, TestData.SystemUser, 500L, range.CreatedAt), (corrected.Before.To, corrected.After.To, corrected.CorrectedBy, registered.To, registered.RegisteredAt));
    }

    [Fact]
    public void Correct_NumbersChanged_ForgetsTheirAlertAndKeepsTheOneOfTheValidity()
    {
        // Arrange: both alerts given, the numbers because the callers reached the 95th of 100.
        var range = Range(from: 1, to: 100);

        range.CheckRunningOut(Today, 10, 1000, highestUsed: 95);

        // Act
        range.Correct(null, 1, 1000, ValidFrom, ValidUntil, null, null, TestData.User);

        // Assert
        Assert.Equal([NumberingRangeAlert.Validity], range.Alerts);
    }

    [Fact]
    public void Correct_ValidityExtended_ForgetsItsAlertAndKeepsTheOneOfTheNumbers()
    {
        // Arrange
        var range = Range(from: 1, to: 100);

        range.CheckRunningOut(Today, 10, 1000, highestUsed: 95);

        // Act
        range.Correct(null, 1, 100, ValidFrom, ValidUntil.PlusYears(1), null, null, TestData.User);

        // Assert
        Assert.Equal([NumberingRangeAlert.Numbers], range.Alerts);
    }

    [Fact]
    public void Correct_InactiveRange_IsCorrectedAndStaysInactive()
    {
        // Arrange
        var range = Range();

        range.Deactivate(TestData.User);

        // Act
        var corrected = range.Correct(null, 1, 200, ValidFrom, ValidUntil, null, null, TestData.User);

        // Assert
        Assert.Equal((true, false), (corrected, range.IsActive));
    }

    [Fact]
    public void Deactivate_Active_StopsGivingNumbersAndAnnouncesIt()
    {
        // Arrange
        var range = Range();

        // Act
        var deactivated = range.Deactivate(TestData.SystemUser);

        // Assert
        var announced = Assert.IsType<NumberingRangeDeactivatedDomainEvent>(Assert.Single(range.GetAndClearEvents()));

        Assert.Equal((true, false, false, TestData.SystemUser), (deactivated, range.IsActive, range.IsUsableOn(Today), announced.DeactivatedBy));
    }

    [Fact]
    public void Deactivate_AlreadyInactive_ChangesNothing()
    {
        // Arrange
        var range = Range();

        range.Deactivate(TestData.User);
        range.GetAndClearEvents();

        // Act
        var deactivated = range.Deactivate(TestData.User);

        // Assert
        Assert.Equal((false, 0), (deactivated, range.GetAndClearEvents().Count));
    }

    [Fact]
    public void Activate_Inactive_GivesNumbersAgainFromTheNextItHad()
    {
        // Arrange
        var range = Range();

        range.Reserve(Today);
        range.Deactivate(TestData.User);
        range.GetAndClearEvents();

        // Act
        var activated = range.Activate(TestData.User);

        // Assert
        Assert.IsType<NumberingRangeActivatedDomainEvent>(Assert.Single(range.GetAndClearEvents()));
        Assert.Equal((true, true, 2L), (activated, range.IsUsableOn(Today), range.Reserve(Today).Consecutive));
    }

    [Fact]
    public void Activate_AlreadyActive_ChangesNothing()
    {
        // Arrange
        var range = Range();

        // Act
        var activated = range.Activate(TestData.User);

        // Assert
        Assert.Equal((false, 0), (activated, range.GetAndClearEvents().Count));
    }
}
