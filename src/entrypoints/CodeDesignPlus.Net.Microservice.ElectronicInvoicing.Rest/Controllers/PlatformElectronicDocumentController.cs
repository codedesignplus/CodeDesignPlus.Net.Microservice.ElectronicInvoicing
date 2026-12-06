using System.ComponentModel;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// Electronic documents of the platform: the invoices the company that runs the platform issues for what it sells, with
/// their status before the tax authority (in Colombia, the DIAN).
/// </summary>
/// <remarks>
/// The same operations as the electronic documents of a tenant, on the platform's own issuer. They do not depend on the
/// tenant of the session and are granted only to whoever runs the platform.
/// </remarks>
/// <param name="mediator">Mediator that sends the commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Documentos electrónicos de la plataforma")]
public class PlatformElectronicDocumentController(IMediator mediator) : ElectronicDocumentControllerBase(mediator, true)
{
}
