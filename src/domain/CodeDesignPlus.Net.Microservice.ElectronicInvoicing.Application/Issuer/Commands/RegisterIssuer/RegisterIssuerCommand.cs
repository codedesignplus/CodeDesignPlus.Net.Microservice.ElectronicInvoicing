using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Providers;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Issuer.Commands.RegisterIssuer;

/// <summary>
/// Registers the issuer with its fiscal data and the provider it issues with.
/// </summary>
/// <param name="Country">The country of the issuer, as an ISO 3166-1 alpha-2 code, such as <c>CO</c>.</param>
/// <param name="TaxIdTypeCode">The type of identification, as a code of the list of the tax authority (see the options of the issuer). In Colombia, <c>31</c> is the NIT.</param>
/// <param name="TaxId">The tax identification number, with its check digit after a hyphen when its type carries one, such as <c>901458213-7</c>.</param>
/// <param name="LegalName">The legal name, as registered with the tax authority, such as <c>Conjunto Residencial Los Almendros P.H.</c>.</param>
/// <param name="PersonTypeCode">The type of person, as a code of the options of the issuer. In Colombia, <c>1</c> is a legal entity and <c>2</c> a natural person.</param>
/// <param name="TaxRegimeCode">The tax regime, as a code of the options of the issuer. In Colombia, <c>48</c> is responsible for VAT and <c>49</c> is not. When the platform manages the fiscal profile of the tenant, the regime in force there is used instead.</param>
/// <param name="TaxResponsibilities">The fiscal responsibilities, as codes of the options of the issuer, such as <c>R-99-PN</c>. When the platform manages the fiscal profile of the tenant, its responsibilities in force replace the ones it manages; the code of no responsibility stays only when there is no other.</param>
/// <param name="Address">The fiscal address of the issuer.</param>
/// <param name="Email">The email of the issuer, where the tax authority and the provider write, such as <c>facturacion@losalmendros.com.co</c>.</param>
/// <param name="Phone">The phone of the issuer, such as <c>6017451200</c>.</param>
/// <param name="TimeZoneId">The time zone of the issuer, as an IANA identifier, such as <c>America/Bogota</c>. The dates of its documents are written in it.</param>
/// <param name="Provider">The technology provider the issuer issues with, as a code of the options of the issuer, such as <c>Alanube</c>. Leave it empty for the default provider of the country.</param>
public record RegisterIssuerCommand(string Country, string TaxIdTypeCode, string TaxId, string LegalName, string PersonTypeCode, string? TaxRegimeCode, List<string> TaxResponsibilities, PostalAddress Address, string Email, string Phone, string TimeZoneId, string? Provider) : ICommand
{
    /// <summary>
    /// Whether it works with the platform's issuer instead of the one of the tenant of the user. The endpoint sets it; the
    /// body of the request cannot.
    /// </summary>
    [Newtonsoft.Json.JsonIgnore]
    public bool PlatformIssuer { get; init; }

    /// <summary>
    /// The fiscal data as the issuer keeps them.
    /// </summary>
    /// <returns>The fiscal data.</returns>
    public IssuerFiscalData ToFiscalData() => new(Country, TaxIdTypeCode, TaxId, LegalName, PersonTypeCode, TaxRegimeCode!, TaxResponsibilities ?? [], Address, Email, Phone, TimeZoneId);
}

/// <summary>
/// Validates <see cref="RegisterIssuerCommand"/>.
/// </summary>
public class Validator : AbstractValidator<RegisterIssuerCommand>
{
    /// <summary>
    /// Declares the rules of the command.
    /// </summary>
    public Validator()
    {
        RuleFor(x => x.Country).NotEmpty().Length(2);
        RuleFor(x => x.TaxIdTypeCode).NotEmpty();
        RuleFor(x => x.TaxId).NotEmpty();
        RuleFor(x => x.LegalName).NotEmpty().MaximumLength(FieldLength.Name);
        RuleFor(x => x.PersonTypeCode).NotEmpty();
        RuleFor(x => x.Address).NotNull();
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Phone).NotEmpty();
        RuleFor(x => x.TimeZoneId).NotEmpty();
    }
}

/// <summary>
/// Handles <see cref="RegisterIssuerCommand"/>.
/// </summary>
/// <param name="issuers">The repository of the issuers.</param>
/// <param name="factory">The adapters of the providers.</param>
/// <param name="grants">The permissions to issue with a test provider.</param>
/// <param name="profiles">The histories of fiscal data managed from outside the issuers.</param>
/// <param name="clock">The clock.</param>
/// <param name="user">The context of the user.</param>
/// <param name="options">The options of the service.</param>
public class RegisterIssuerCommandHandler(IIssuerRepository issuers, IElectronicInvoiceProviderFactory factory, ITestProviderGrantRepository grants, IManagedFiscalProfileRepository profiles, IClock clock, IUserContext user, IOptions<ElectronicInvoicingOptions> options) : ICommandHandler<RegisterIssuerCommand>
{
    /// <summary>
    /// Registers the issuer unless the tenant already has one.
    /// </summary>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public async ValueTask<Unit> Handle(RegisterIssuerCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var tenant = IssuerScope.TenantOf(request.PlatformIssuer, user);

        // The issuer is one per tenant: a second registration is the retry of the first and ends well without repeating.
        if (await issuers.ExistsAsync<IssuerAggregate>(IssuerAggregate.IdFor(tenant), cancellationToken))
        {
            return Unit.Value;
        }

        var granted = options.Value.IsTestProvider(request.Provider) && await TestProviderAccess.IsGrantedAsync(grants, tenant, cancellationToken);

        var provider = IssuerWrites.AllowedProvider(options.Value, factory, request.Country, request.Provider, granted);

        var data = await IssuerFiscalDataOf.ComposeAsync(request.ToFiscalData(), tenant, profiles, clock, options.Value, cancellationToken);

        var issuer = IssuerAggregate.Register(tenant, data, provider.Code, user.IdUser, options.Value.ToCheckDigitRules());

        await issuers.CreateIfAbsentAsync(issuer, cancellationToken);

        return Unit.Value;
    }
}
