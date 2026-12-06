using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.ElectronicDocument.Commands.RetryElectronicDocument;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.ElectronicDocument.Queries.GetAllElectronicDocuments;
using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.ElectronicDocument.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// The operations on the electronic documents of a scope: the tenant of the session or the platform's issuer.
/// </summary>
/// <remarks>
/// The scope is fixed by the controller on every request, whatever the body says, so a tenant's endpoint can never
/// reach the platform's issuer.
/// </remarks>
/// <param name="mediator">Mediator that sends the commands and queries.</param>
/// <param name="platformIssuer">Whether the controller works with the platform's issuer.</param>
[Description("Documentos electrónicos: operaciones compartidas por la copropiedad y la plataforma")]
public abstract class ElectronicDocumentControllerBase(IMediator mediator, bool platformIssuer) : ControllerBase
{
    /// <summary>
    /// Lists the electronic documents.
    /// </summary>
    /// <remarks>
    /// Filter, sort and page with the query parameters. For example, the documents of a sale, the newest first:
    /// <c>filters=reference~=FAC-2026&amp;orderBy=createdAt&amp;orderType=Descending</c>.
    /// </remarks>
    /// <param name="criteria">Filters, order and paging.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A page of electronic documents.</returns>
    [HttpGet]
    [Description("Consultar los documentos electrónicos")]
    [ProducesResponseType<Pagination<ElectronicDocumentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetElectronicDocuments([FromQuery] C.Criteria criteria, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetAllElectronicDocumentsQuery(criteria) { PlatformIssuer = platformIssuer }, cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Gets an electronic document.
    /// </summary>
    /// <remarks>
    /// The document with its content, its number, its CUFE once the tax authority validates it, the references to its
    /// files and, while it is rejected, who rejected it and why.
    /// </remarks>
    /// <param name="id">The identifier of the electronic document.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The electronic document.</returns>
    [HttpGet("{id:guid}")]
    [Description("Consultar un documento electrónico por id")]
    [ProducesResponseType<ElectronicDocumentDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetElectronicDocumentById(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetElectronicDocumentByIdQuery(id, null, platformIssuer), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Retries an electronic document.
    /// </summary>
    /// <remarks>
    /// Asks the provider about a document that is still waiting, right away, and restarts its retries if they ran out. A
    /// rejected document is not retried here: the process that issued it corrects its content and sends it again.
    /// </remarks>
    /// <param name="id">The identifier of the electronic document.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The electronic document as it stands after the retry.</returns>
    [HttpPost("{id:guid}/retry")]
    [Description("Reintentar el envío de un documento electrónico")]
    [ProducesResponseType<IssuedDocumentDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RetryElectronicDocument(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RetryElectronicDocumentCommand(id, null, null, platformIssuer), cancellationToken);

        return Ok(result);
    }
}
