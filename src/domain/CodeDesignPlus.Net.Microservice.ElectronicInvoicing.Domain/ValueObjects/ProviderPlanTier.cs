using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.ValueObjects;

/// <summary>
/// A tier of the price of the documents a month goes over the ones the plan of a provider includes, as the provider
/// quotes it.
/// </summary>
/// <param name="UpTo">The last document of the month, counted from the first one, this tier prices; null for the last tier, which has no end.</param>
/// <param name="UnitPrice">The price of each document of the tier, in minor units of the currency the provider quotes it in.</param>
public sealed record ProviderPlanTier([property: NotMoney] long? UpTo, Money UnitPrice);

/// <summary>
/// The terms of the plan contracted with a provider: what it includes each month, while the contract lasts, what the
/// documents over the included ones cost and when its use is announced.
/// </summary>
/// <param name="DocumentsPerMonth">Documents the plan includes in each calendar month; what a month does not use is lost.</param>
/// <param name="TimeZone">IANA time zone of the calendar in which the provider counts the months.</param>
/// <param name="ValidFrom">The first day of the contract, in the time zone of the plan.</param>
/// <param name="ValidUntil">The day the contract ends, in the time zone of the plan: it covers up to the start of that day.</param>
/// <param name="OverageTiers">The tiers of the price of the documents over the included ones, in order; only the last one may have no end.</param>
/// <param name="AlertPercentages">The percentages of the included documents of a month whose crossing is announced.</param>
/// <param name="ExpiryNoticeDays">How many days before the end of the contract it is announced.</param>
public sealed record ProviderPlanTerms([property: NotMoney] long DocumentsPerMonth, string TimeZone, LocalDate ValidFrom, LocalDate ValidUntil, List<ProviderPlanTier> OverageTiers, List<int> AlertPercentages, int ExpiryNoticeDays);
