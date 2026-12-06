using System.ComponentModel;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// Numbering ranges: the numbering resolutions the tax authority (in Colombia, the DIAN) authorized to the issuer of the
/// tenant of the session, with the prefix, the authorized numbers and their validity.
/// </summary>
/// <remarks>
/// A range is registered by hand or brought from the provider. Each document takes its number from the range of its
/// type in force.
/// </remarks>
/// <param name="mediator">Mediator that sends the commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Rangos de numeración de la copropiedad")]
public class NumberingRangeController(IMediator mediator) : NumberingRangeControllerBase(mediator, false)
{
}
