using System.ComponentModel;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// Electronic documents: the invoices, credit and debit notes and point-of-sale tickets of the issuer of the tenant of
/// the session, with their status before the tax authority (in Colombia, the DIAN).
/// </summary>
/// <remarks>
/// The documents are issued by the processes that originate them (a collection, a sale); here they are read, and a
/// document that is still waiting can be retried. The signed XML, the attached document and the PDF of each document are
/// file references (<c>xml</c>, <c>attachedDocument</c>, <c>pdf</c>) that are downloaded from the file storage.
/// </remarks>
/// <param name="mediator">Mediator that sends the commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Documentos electrónicos de la copropiedad")]
public class ElectronicDocumentController(IMediator mediator) : ElectronicDocumentControllerBase(mediator, false)
{
}
