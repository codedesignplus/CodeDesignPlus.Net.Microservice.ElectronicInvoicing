using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Quotas;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Issuer.Commands.UpdateIssuer;

/// <summary>
/// Replaces the fiscal data of the issuer.
/// </summary>
/// <param name="Country">The country of the issuer, as an ISO 3166-1 alpha-2 code, such as <c>CO</c>.</param>
/// <param name="TaxIdTypeCode">The type of identification, as a code of the list of the tax authority (see the options of the issuer). In Colombia, <c>31</c> is the NIT.</param>
/// <param name="TaxId">The tax identification number, with its check digit after a hyphen when its type carries one, such as <c>901458213-7</c>.</param>
/// <param name="LegalName">The legal name, as registered with the tax authority, such as <c>Conjunto Residencial Los Almendros P.H.</c>.</param>
/// <param name="PersonTypeCode">The type of person, as a code of the options of the issuer. In Colombia, <c>1</c> is a legal entity and <c>2</c> a natural person.</param>
/// <param name="TaxRegimeCode">The tax regime, as a code of the options of the issuer, such as <c>48</c>. Leave it empty to keep the one the issuer has. When the platform manages the fiscal profile of the tenant, the regime in force there is used instead.</param>
/// <param name="TaxResponsibilities">The fiscal responsibilities, as codes of the options of the issuer, such as <c>R-99-PN</c>. When the platform manages the fiscal profile of the tenant, its responsibilities in force replace the ones it manages; the code of no responsibility stays only when there is no other.</param>
/// <param name="Address">The fiscal address of the issuer.</param>
/// <param name="Email">The email of the issuer, where the tax authority and the provider write, such as <c>facturacion@losalmendros.com.co</c>.</param>
/// <param name="Phone">The phone of the issuer, such as <c>6017451200</c>.</param>
/// <param name="TimeZoneId">The time zone of the issuer, as an IANA identifier, such as <c>America/Bogota</c>. The dates of its documents are written in it.</param>
public record UpdateIssuerCommand(string Country, string TaxIdTypeCode, string TaxId, string LegalName, string PersonTypeCode, string? TaxRegimeCode, List<string> TaxResponsibilities, PostalAddress Address, string Email, string Phone, string TimeZoneId) : ICommand
{
    /// <summary>
    /// Whether it works with the platform's issuer instead of the one of the tenant of the user. The endpoint sets it; the
    /// body of the request cannot.
    /// </summary>
    [Newtonsoft.Json.JsonIgnore]
    public bool PlatformIssuer { get; init; }
}

/// <summary>
/// Validates <see cref="UpdateIssuerCommand"/>.
/// </summary>
public class Validator : AbstractValidator<UpdateIssuerCommand>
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
        RuleFor(x => x.Address).NotNull();
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Phone).NotEmpty();
        RuleFor(x => x.TimeZoneId).NotEmpty();
    }
}

/// <summary>
/// Handles <see cref="UpdateIssuerCommand"/>.
/// </summary>
/// <param name="issuers">The repository of the issuers.</param>
/// <param name="pubsub">The bus.</param>
/// <param name="availability">Says whether the issuer can issue, for whoever listens.</param>
/// <param name="factory">The adapters of the providers.</param>
/// <param name="profiles">The histories of fiscal data managed from outside the issuers.</param>
/// <param name="clock">The clock.</param>
/// <param name="user">The context of the user.</param>
/// <param name="options">The options of the service, with the rules of the check digit.</param>
public class UpdateIssuerCommandHandler(IIssuerRepository issuers, IPubSub pubsub, IIssuingAvailabilityAnnouncer availability, IElectronicInvoiceProviderFactory factory, IManagedFiscalProfileRepository profiles, IClock clock, IUserContext user, IOptions<ElectronicInvoicingOptions> options) : ICommandHandler<UpdateIssuerCommand>
{
    /// <summary>
    /// Replaces the fiscal data, in the provider first when the issuer exists there.
    /// </summary>
    /// <remarks>
    /// An issuer that already exists in a provider that keeps issuers sends them there before keeping them, so its
    /// documents never carry data the provider does not have; if the provider refuses them, nothing changes.
    /// </remarks>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="CodeDesignPlus.Net.Exceptions.CodeDesignPlusException">Thrown with <c>202</c> without issuer, or with the refusal of the provider (for example <c>318</c>).</exception>
    public async ValueTask<Unit> Handle(UpdateIssuerCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var tenant = IssuerScope.TenantOf(request.PlatformIssuer, user);
        var settings = options.Value;

        var current = await issuers.FindAsync<IssuerAggregate>(IssuerAggregate.IdFor(tenant), cancellationToken);

        ApplicationGuard.IsNull(current, Errors.IssuerNotFound);

        var asked = new IssuerFiscalData(request.Country, request.TaxIdTypeCode, request.TaxId, request.LegalName, request.PersonTypeCode, request.TaxRegimeCode ?? current.TaxRegimeCode, request.TaxResponsibilities ?? [], request.Address, request.Email, request.Phone, request.TimeZoneId);
        var data = await IssuerFiscalDataOf.ComposeAsync(asked, tenant, profiles, clock, settings, cancellationToken);

        // Checked on the issuer as it was read, so a refused change never reaches the provider.
        current.UpdateFiscalData(data, user.IdUser, settings.ToCheckDigitRules());

        if (!string.IsNullOrWhiteSpace(current.ProviderIssuerId) && factory.FindProvisioning(current.Provider) is { } provisioning)
        {
            await provisioning.UpdateIssuerAsync(ProviderIssuer.From(current), cancellationToken);
        }

        await IssuerWrites.UpdateAsync(issuers, pubsub, availability, tenant, x => x.UpdateFiscalData(data, user.IdUser, settings.ToCheckDigitRules()), cancellationToken);

        return Unit.Value;
    }
}
