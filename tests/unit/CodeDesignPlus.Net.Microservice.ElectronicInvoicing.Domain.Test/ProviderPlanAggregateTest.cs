using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.Test;

/// <summary>
/// The plan contracted with a provider (Kappali pendings/785): its terms are data the platform registers, never values
/// written in the code or the settings.
/// </summary>
public class ProviderPlanAggregateTest
{
    private static string CodeOf(Action action) => Assert.Throws<CodeDesignPlusException>(action).Code;

    private static ProviderPlanTerms Terms() => TestData.PlanTerms();

    [Fact]
    public void Register_TermsOfAlanube_KeepsThemInThePlatformScopeWithTheCurrencyOfTheTiers()
    {
        // Act
        var plan = TestData.ProviderPlan("Alanube");

        // Assert
        Assert.Equal(
            (ProviderPlanAggregate.IdFor("Alanube"), PlatformScope.Tenant, "Alanube", 3_000L, "America/Bogota", "COP", "70,90,100", 30, 0L),
            (plan.Id, plan.Tenant, plan.Provider, plan.DocumentsPerMonth, plan.TimeZone, plan.Currency, string.Join(",", plan.AlertPercentages), plan.ExpiryNoticeDays, plan.Version));
    }

    [Fact]
    public void IdFor_SameProvider_IsAlwaysTheSame()
    {
        // Act & Assert
        Assert.Equal(ProviderPlanAggregate.IdFor("Alanube"), ProviderPlanAggregate.IdFor("Alanube"));
        Assert.NotEqual(ProviderPlanAggregate.IdFor("Alanube"), ProviderPlanAggregate.IdFor("Simulated"));
    }

    [Fact]
    public void FromAndUntil_DaysOfTheContract_AreTheirStartInTheTimeZoneOfThePlan()
    {
        // Arrange
        var plan = TestData.ProviderPlan("Alanube", new LocalDate(2026, 11, 4), new LocalDate(2027, 11, 4));

        // Act & Assert: 00:00 in Bogota is 05:00 UTC.
        Assert.Equal((Instant.FromUtc(2026, 11, 4, 5, 0), Instant.FromUtc(2027, 11, 4, 5, 0)), (plan.From(), plan.Until()));
    }

    [Fact]
    public void MonthOf_LateNightInBogotaOnTheLastDay_IsTheMonthOfBogota()
    {
        // Act & Assert: 22:00 of 30 November in Bogota is already 1 December in UTC.
        Assert.Equal(new LocalDate(2026, 11, 1), TestData.ProviderPlan().MonthOf(Instant.FromUtc(2026, 12, 1, 3, 0)));
    }

    [Fact]
    public void PeriodOf_MonthAfterTheContract_IsNull()
    {
        // Act & Assert
        Assert.Null(TestData.ProviderPlan().PeriodOf(new LocalDate(2027, 12, 1)));
    }

    [Fact]
    public void PeriodOf_MonthInWhichTheContractEnds_EndsWithTheContract()
    {
        // Arrange
        var plan = TestData.ProviderPlan(validUntil: new LocalDate(2027, 11, 15));

        // Act
        var period = plan.PeriodOf(new LocalDate(2027, 11, 1));

        // Assert
        Assert.Equal((Instant.FromUtc(2027, 11, 1, 5, 0), Instant.FromUtc(2027, 11, 15, 5, 0)), period);
    }

    [Fact]
    public void Tiers_PricesOfThePlan_AreInMinorUnits()
    {
        // Act
        var tiers = TestData.ProviderPlan().Tiers();

        // Assert
        Assert.Equal("200000:1400,500000:1000,1000000:600,:400", string.Join(",", tiers.Select(x => $"{x.UpTo}:{x.UnitPrice}")));
    }

    [Fact]
    public void Update_NewTerms_ReplacesThemAndSignsTheChange()
    {
        // Arrange
        var plan = TestData.ProviderPlan();
        var later = TestData.Now + Duration.FromDays(1);

        // Act
        plan.Update(Terms() with { DocumentsPerMonth = 5_000, ExpiryNoticeDays = 45 }, TestData.SystemUser, later);

        // Assert
        Assert.Equal((5_000L, 45, TestData.SystemUser, (Instant?)later), (plan.DocumentsPerMonth, plan.ExpiryNoticeDays, plan.UpdatedBy, plan.UpdatedAt));
    }

    [Fact]
    public void Register_WithoutProvider_FailsWithProviderIsRequired()
    {
        // Act & Assert
        Assert.Equal(Errors.ProviderIsRequired.GetCode(), CodeOf(() => ProviderPlanAggregate.Register(" ", Terms(), TestData.User, TestData.Now)));
    }

    public static TheoryData<string, Func<ProviderPlanTerms, ProviderPlanTerms>> InvalidTerms() => new()
    {
        { Errors.ProviderPlanDocumentsMustBePositive.GetCode(), x => x with { DocumentsPerMonth = 0 } },
        { Errors.ProviderPlanTimeZoneIsInvalid.GetCode(), x => x with { TimeZone = "Mars/Olympus" } },
        { Errors.ProviderPlanTimeZoneIsInvalid.GetCode(), x => x with { TimeZone = "" } },
        { Errors.ProviderPlanEndsBeforeItStarts.GetCode(), x => x with { ValidUntil = x.ValidFrom } },
        { Errors.ProviderPlanExpiryNoticeIsInvalid.GetCode(), x => x with { ExpiryNoticeDays = -1 } },
        { Errors.ProviderPlanAlertPercentageIsInvalid.GetCode(), x => x with { AlertPercentages = [0, 90] } },
        { Errors.ProviderPlanAlertPercentageIsInvalid.GetCode(), x => x with { AlertPercentages = [101] } },
        { Errors.ProviderPlanWithoutOverageTiers.GetCode(), x => x with { OverageTiers = [] } },
        { Errors.ProviderPlanTierPriceIsInvalid.GetCode(), x => x with { OverageTiers = [new(null, Money.FromLong(-1, "COP"))] } },
        { Errors.ProviderPlanTierPriceIsInvalid.GetCode(), x => x with { OverageTiers = [new(null, null!)] } },
        { Errors.ProviderPlanTiersMixCurrencies.GetCode(), x => x with { OverageTiers = [new(200_000, Money.FromLong(1_400, "COP")), new(null, Money.FromLong(1, "USD"))] } },
        { Errors.ProviderPlanTierLimitIsInvalid.GetCode(), x => x with { OverageTiers = [new(2_000, Money.FromLong(1_400, "COP")), new(null, Money.FromLong(400, "COP"))] } },
        { Errors.ProviderPlanTierLimitIsInvalid.GetCode(), x => x with { OverageTiers = [new(null, Money.FromLong(1_400, "COP")), new(null, Money.FromLong(400, "COP"))] } },
        { Errors.ProviderPlanTierLimitIsInvalid.GetCode(), x => x with { OverageTiers = [new(500_000, Money.FromLong(1_400, "COP")), new(200_000, Money.FromLong(1_000, "COP"))] } },
    };

    [Theory]
    [MemberData(nameof(InvalidTerms))]
    public void Register_InvalidTerms_FailsWithItsCode(string code, Func<ProviderPlanTerms, ProviderPlanTerms> change)
    {
        // Act & Assert
        Assert.Equal(code, CodeOf(() => ProviderPlanAggregate.Register("Alanube", change(Terms()), TestData.User, TestData.Now)));
    }

    [Fact]
    public void Update_InvalidTerms_KeepsThePreviousOnes()
    {
        // Arrange
        var plan = TestData.ProviderPlan();

        // Act
        CodeOf(() => plan.Update(Terms() with { DocumentsPerMonth = -5 }, TestData.SystemUser, TestData.Now));

        // Assert
        Assert.Equal(3_000L, plan.DocumentsPerMonth);
    }
}
