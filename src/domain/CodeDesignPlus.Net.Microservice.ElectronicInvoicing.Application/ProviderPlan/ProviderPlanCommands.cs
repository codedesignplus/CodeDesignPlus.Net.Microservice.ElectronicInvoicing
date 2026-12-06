using CodeDesignPlus.Net.Core.Abstractions.Attributes;
using CodeDesignPlus.Net.gRpc.Clients.Abstractions;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Providers;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.ProviderPlan;

/// <summary>
/// A tier of the price of the documents a month goes over the ones the plan includes, as the provider quotes it.
/// </summary>
/// <param name="UpTo">The last document of the month, counted from the first one, this tier prices, such as <c>200000</c>. Leave it empty in the last tier, which has no end.</param>
/// <param name="UnitPrice">The price of each document of the tier, in major units and in the currency the provider quotes it in, such as <c>{ "amount": 14, "currency": "COP" }</c>.</param>
public sealed record ProviderPlanTierInput([property: NotMoney] long? UpTo, MoneyInput UnitPrice);

/// <summary>
/// Registers the plan contracted with a provider that has none.
/// </summary>
/// <param name="Provider">The code of the provider, such as <c>Alanube</c>.</param>
/// <param name="DocumentsPerMonth">Documents the plan includes in each calendar month, such as <c>3000</c>. What a month does not use is lost.</param>
/// <param name="TimeZone">IANA time zone of the calendar in which the provider counts the months, such as <c>America/Bogota</c>.</param>
/// <param name="ValidFrom">The first day of the contract, as <c>yyyy-MM-dd</c>.</param>
/// <param name="ValidUntil">The day the contract ends, as <c>yyyy-MM-dd</c>: it covers up to the start of that day.</param>
/// <param name="OverageTiers">The tiers of the price of the documents over the included ones, in order; only the last one may have no end.</param>
/// <param name="AlertPercentages">The percentages of the included documents of a month whose crossing is announced, such as <c>[70, 90, 100]</c>.</param>
/// <param name="ExpiryNoticeDays">How many days before the end of the contract it is announced, such as <c>30</c>.</param>
public record RegisterProviderPlanCommand(string Provider, [property: NotMoney] long DocumentsPerMonth, string TimeZone, LocalDate ValidFrom, LocalDate ValidUntil, List<ProviderPlanTierInput> OverageTiers, List<int> AlertPercentages, int ExpiryNoticeDays) : ICommand;

/// <summary>
/// Replaces the terms of the plan contracted with a provider, as the provider renewed or changed them.
/// </summary>
/// <param name="DocumentsPerMonth">Documents the plan includes in each calendar month, such as <c>3000</c>. What a month does not use is lost.</param>
/// <param name="TimeZone">IANA time zone of the calendar in which the provider counts the months, such as <c>America/Bogota</c>.</param>
/// <param name="ValidFrom">The first day of the contract, as <c>yyyy-MM-dd</c>.</param>
/// <param name="ValidUntil">The day the contract ends, as <c>yyyy-MM-dd</c>: it covers up to the start of that day.</param>
/// <param name="OverageTiers">The tiers of the price of the documents over the included ones, in order; only the last one may have no end.</param>
/// <param name="AlertPercentages">The percentages of the included documents of a month whose crossing is announced, such as <c>[70, 90, 100]</c>.</param>
/// <param name="ExpiryNoticeDays">How many days before the end of the contract it is announced, such as <c>30</c>.</param>
public record UpdateProviderPlanCommand([property: NotMoney] long DocumentsPerMonth, string TimeZone, LocalDate ValidFrom, LocalDate ValidUntil, List<ProviderPlanTierInput> OverageTiers, List<int> AlertPercentages, int ExpiryNoticeDays) : ICommand
{
    /// <summary>
    /// The code of the provider whose plan changes. The endpoint sets it from its route; the body of the request cannot.
    /// </summary>
    /// <remarks>
    /// Nullable on purpose: ASP.NET treats a non-nullable reference property of the body as implicitly required and
    /// refuses the request with 400 before the endpoint can set it from the route. The validator and the handler require it.
    /// </remarks>
    [Newtonsoft.Json.JsonIgnore]
    public string? Provider { get; init; }
}

/// <summary>
/// Validates <see cref="RegisterProviderPlanCommand"/>.
/// </summary>
public class RegisterProviderPlanValidator : AbstractValidator<RegisterProviderPlanCommand>
{
    /// <summary>
    /// Declares the rules of the command.
    /// </summary>
    public RegisterProviderPlanValidator()
    {
        RuleFor(x => x.Provider).NotEmpty().MaximumLength(FieldLength.Name);
        RuleFor(x => x.DocumentsPerMonth).GreaterThan(0);
        RuleFor(x => x.TimeZone).NotEmpty().MaximumLength(FieldLength.Name);
        RuleFor(x => x.ValidUntil).GreaterThan(x => x.ValidFrom);
        RuleFor(x => x.OverageTiers).NotEmpty();
        RuleForEach(x => x.OverageTiers).SetValidator(new ProviderPlanTierInputValidator());
        RuleForEach(x => x.AlertPercentages).InclusiveBetween(1, 100);
        RuleFor(x => x.ExpiryNoticeDays).GreaterThanOrEqualTo(0);
    }
}

/// <summary>
/// Validates <see cref="UpdateProviderPlanCommand"/>.
/// </summary>
public class UpdateProviderPlanValidator : AbstractValidator<UpdateProviderPlanCommand>
{
    /// <summary>
    /// Declares the rules of the command.
    /// </summary>
    public UpdateProviderPlanValidator()
    {
        RuleFor(x => x.Provider).NotEmpty().MaximumLength(FieldLength.Name);
        RuleFor(x => x.DocumentsPerMonth).GreaterThan(0);
        RuleFor(x => x.TimeZone).NotEmpty().MaximumLength(FieldLength.Name);
        RuleFor(x => x.ValidUntil).GreaterThan(x => x.ValidFrom);
        RuleFor(x => x.OverageTiers).NotEmpty();
        RuleForEach(x => x.OverageTiers).SetValidator(new ProviderPlanTierInputValidator());
        RuleForEach(x => x.AlertPercentages).InclusiveBetween(1, 100);
        RuleFor(x => x.ExpiryNoticeDays).GreaterThanOrEqualTo(0);
    }
}

/// <summary>
/// Validates a <see cref="ProviderPlanTierInput"/>.
/// </summary>
public class ProviderPlanTierInputValidator : AbstractValidator<ProviderPlanTierInput>
{
    /// <summary>
    /// Declares the rules of a tier.
    /// </summary>
    public ProviderPlanTierInputValidator()
    {
        RuleFor(x => x.UpTo).GreaterThan(0).When(x => x.UpTo is not null);
        RuleFor(x => x.UnitPrice).NotNull();
        RuleFor(x => x.UnitPrice.Amount).GreaterThanOrEqualTo(0).When(x => x.UnitPrice is not null);
        RuleFor(x => x.UnitPrice.Currency).NotEmpty().Length(3).When(x => x.UnitPrice is not null);
    }
}

/// <summary>
/// Turns the terms a person writes into the ones the plan keeps: the prices, from major units to the minor units of
/// their currency, with the decimals ms-locations gives it.
/// </summary>
/// <param name="currencies">The currencies of ms-locations.</param>
public sealed class ProviderPlanTermsReader(ICurrencyGrpc currencies)
{
    /// <summary>
    /// Reads the terms.
    /// </summary>
    /// <param name="documentsPerMonth">Documents included in each month.</param>
    /// <param name="timeZone">IANA time zone of the calendar of the provider.</param>
    /// <param name="validFrom">The first day of the contract.</param>
    /// <param name="validUntil">The day the contract ends.</param>
    /// <param name="tiers">The tiers, with their prices in major units.</param>
    /// <param name="alertPercentages">The thresholds announced.</param>
    /// <param name="expiryNoticeDays">The days of notice before the end.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The terms, with the prices in minor units.</returns>
    /// <exception cref="Exceptions.CodeDesignPlusException">Thrown with <c>211</c> when ms-locations does not know a currency.</exception>
    public async Task<ProviderPlanTerms> ReadAsync(long documentsPerMonth, string timeZone, LocalDate validFrom, LocalDate validUntil, List<ProviderPlanTierInput> tiers, List<int>? alertPercentages, int expiryNoticeDays, CancellationToken cancellationToken)
    {
        var digits = new Dictionary<string, short>(StringComparer.Ordinal);
        var priced = new List<ProviderPlanTier>();

        foreach (var tier in tiers ?? [])
        {
            var code = tier.UnitPrice.Currency.ToUpperInvariant();

            if (!digits.TryGetValue(code, out var decimals))
            {
                decimals = await DecimalDigitsOfAsync(code, cancellationToken);
                digits[code] = decimals;
            }

            priced.Add(new ProviderPlanTier(tier.UpTo, (tier.UnitPrice with { Currency = code }).ToMoney(decimals)));
        }

        return new ProviderPlanTerms(documentsPerMonth, timeZone, validFrom, validUntil, priced, alertPercentages ?? [], expiryNoticeDays);
    }

    private async Task<short> DecimalDigitsOfAsync(string code, CancellationToken cancellationToken)
    {
        try
        {
            var currency = await currencies.GetCurrencyAsync(code: code, cancellationToken: cancellationToken);

            ApplicationGuard.IsNull(currency, Errors.CurrencyNotFound);

            return currency.DecimalDigits;
        }
        catch (Grpc.Core.RpcException exception) when (exception.StatusCode is Grpc.Core.StatusCode.NotFound or Grpc.Core.StatusCode.FailedPrecondition or Grpc.Core.StatusCode.InvalidArgument)
        {
            throw ApplicationErrors.Of(Errors.CurrencyNotFound);
        }
    }
}

/// <summary>
/// Handles <see cref="RegisterProviderPlanCommand"/>.
/// </summary>
/// <remarks>
/// A provider has one plan: registering it again is refused (<c>231</c>), and its terms change with
/// <see cref="UpdateProviderPlanCommand"/>. The provider must have an adapter (<c>203</c>).
/// </remarks>
/// <param name="plans">The repository of the plans.</param>
/// <param name="factory">The adapters of the providers.</param>
/// <param name="reader">Reads the terms with their prices in minor units.</param>
/// <param name="user">The context of the user, who signs the plan.</param>
/// <param name="clock">The clock.</param>
public class RegisterProviderPlanCommandHandler(IProviderPlanRepository plans, IElectronicInvoiceProviderFactory factory, ProviderPlanTermsReader reader, IUserContext user, IClock clock) : ICommandHandler<RegisterProviderPlanCommand>
{
    /// <summary>
    /// Registers the plan.
    /// </summary>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public async ValueTask<Unit> Handle(RegisterProviderPlanCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        factory.Get(request.Provider);

        var terms = await reader.ReadAsync(request.DocumentsPerMonth, request.TimeZone, request.ValidFrom, request.ValidUntil, request.OverageTiers, request.AlertPercentages, request.ExpiryNoticeDays, cancellationToken);
        var plan = ProviderPlanAggregate.Register(request.Provider, terms, user.IdUser, clock.GetCurrentInstant());

        var created = await plans.CreateIfAbsentAsync(plan, cancellationToken);

        ApplicationGuard.IsFalse(created, Errors.ProviderPlanAlreadyRegistered.With(request.Provider));

        return Unit.Value;
    }
}

/// <summary>
/// Handles <see cref="UpdateProviderPlanCommand"/>.
/// </summary>
/// <remarks>
/// A provider without a plan is refused (<c>230</c>): it is registered first. The months already counted keep what they
/// recorded; the next round of the watch counts with the new terms.
/// </remarks>
/// <param name="plans">The repository of the plans.</param>
/// <param name="reader">Reads the terms with their prices in minor units.</param>
/// <param name="user">The context of the user, who signs the change.</param>
/// <param name="clock">The clock.</param>
public class UpdateProviderPlanCommandHandler(IProviderPlanRepository plans, ProviderPlanTermsReader reader, IUserContext user, IClock clock) : ICommandHandler<UpdateProviderPlanCommand>
{
    /// <summary>
    /// Replaces the terms of the plan.
    /// </summary>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public async ValueTask<Unit> Handle(UpdateProviderPlanCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);
        ApplicationGuard.IsNullOrEmpty(request.Provider, Errors.InvalidRequest);

        var provider = request.Provider!; // The guard above throws when it is null or empty.
        var id = ProviderPlanAggregate.IdFor(provider);

        ApplicationGuard.IsFalse(await plans.ExistsAsync<ProviderPlanAggregate>(id, cancellationToken), Errors.ProviderPlanNotRegistered.With(provider));

        var terms = await reader.ReadAsync(request.DocumentsPerMonth, request.TimeZone, request.ValidFrom, request.ValidUntil, request.OverageTiers, request.AlertPercentages, request.ExpiryNoticeDays, cancellationToken);
        var now = clock.GetCurrentInstant();

        await plans.UpdateWithRetryAsync(
            () => plans.FindAsync<ProviderPlanAggregate>(id, cancellationToken),
            plan =>
            {
                plan.Update(terms, user.IdUser, now);

                return true;
            },
            cancellationToken);

        return Unit.Value;
    }
}
