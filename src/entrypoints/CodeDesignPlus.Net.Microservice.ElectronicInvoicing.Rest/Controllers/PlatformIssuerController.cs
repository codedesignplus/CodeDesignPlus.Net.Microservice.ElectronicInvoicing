using System.ComponentModel;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// Platform issuer: the company that runs the platform as it issues electronic documents for what it sells, with its
/// fiscal data, its technology provider, its mandate and its enablement before the tax authority.
/// </summary>
/// <remarks>
/// The same operations as the issuer of a tenant, on the platform's own issuer. They do not depend on the tenant of the
/// session and are granted only to whoever runs the platform.
/// </remarks>
/// <param name="mediator">Mediator that sends the commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Emisor de factura electrónica de la plataforma")]
public class PlatformIssuerController(IMediator mediator) : IssuerControllerBase(mediator, true)
{
}
