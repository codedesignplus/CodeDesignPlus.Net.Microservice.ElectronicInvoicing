using System.ComponentModel;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// Platform numbering ranges: the numbering resolutions the tax authority authorized to the platform's own issuer.
/// </summary>
/// <remarks>
/// The same operations as the numbering ranges of a tenant, on the platform's own issuer. They do not depend on the
/// tenant of the session and are granted only to whoever runs the platform.
/// </remarks>
/// <param name="mediator">Mediator that sends the commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Rangos de numeración de la plataforma")]
public class PlatformNumberingRangeController(IMediator mediator) : NumberingRangeControllerBase(mediator, true)
{
}
