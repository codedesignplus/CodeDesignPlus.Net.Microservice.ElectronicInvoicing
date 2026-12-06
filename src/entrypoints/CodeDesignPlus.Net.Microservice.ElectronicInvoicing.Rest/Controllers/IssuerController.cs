using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Issuer.Commands;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// Issuer: the company of the tenant of the session as it issues electronic documents, with its fiscal data, its
/// technology provider, the mandate it signs and its enablement before the tax authority (in Colombia, the DIAN).
/// </summary>
/// <remarks>
/// The usual order is: register the issuer, accept the mandate, create it in the provider, run the enablement tests
/// with the test set of the tax authority and enable it. Each step can be read back with the issuer.
/// </remarks>
/// <param name="mediator">Mediator that sends the commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Emisor de factura electrónica de la copropiedad")]
public class IssuerController(IMediator mediator) : IssuerControllerBase(mediator, false)
{
    private readonly IMediator mediator = mediator;

    /// <summary>
    /// Synchronizes the fiscal profile of the issuer.
    /// </summary>
    /// <remarks>
    /// Aligns the issuer now with the tax regime and the fiscal responsibilities its tenant must follow, first in the
    /// provider and then here. It only applies to the issuer of a tenant: the platform's issuer edits its own.
    /// </remarks>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The fiscal profile was synchronized.</returns>
    [HttpPost("sync-fiscal-profile")]
    [Description("Sincronizar el perfil fiscal del emisor de la copropiedad")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SyncFiscalProfile(CancellationToken cancellationToken)
    {
        await mediator.Send(new SyncIssuerFiscalProfileCommand(), cancellationToken);

        return NoContent();
    }
}
