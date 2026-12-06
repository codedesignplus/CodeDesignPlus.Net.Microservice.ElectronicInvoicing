using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.Commons.EntryPoints.Rest.OpenApi;
using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Documents;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.ElectronicDocument.Commands.ProcessProviderEvent;
using Microsoft.AspNetCore.Authorization;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// Provider events: where the technology providers call when the tax authority answers about a document.
/// </summary>
/// <remarks>
/// Only the providers call here. A call is a notice to look at the document again: its status is always asked to the
/// provider, never taken from the call.
/// </remarks>
/// <param name="mediator">Mediator that sends the commands.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Eventos de los proveedores tecnológicos")]
[ExcludeFromMcp]
public class ProviderEventsController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Receives an event of a provider.
    /// </summary>
    /// <remarks>
    /// Needs no token: the call is authenticated with the header and the secret agreed with the provider. A call that
    /// cannot be trusted, or that arrives while the documents are checked by asking the provider, is discarded and still
    /// answered 200, so the provider stops sending it. When the provider cannot be reached to confirm the status, the
    /// answer is 503 so the provider sends the call again.
    /// </remarks>
    /// <param name="provider">The code of the provider, such as <c>alanube</c>.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The event was received.</returns>
    /// <response code="503">The status of the document could not be confirmed; the provider should send the call again.</response>
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    [HttpPost("{provider}")]
    [Description("Recibir un evento de un proveedor tecnológico")]
    [AllowAnonymous]
    public async Task<IActionResult> Receive(string provider, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);

        var body = await reader.ReadToEndAsync(cancellationToken);
        var headers = Request.Headers.ToDictionary(x => x.Key, x => x.Value.ToString(), StringComparer.OrdinalIgnoreCase);

        try
        {
            await mediator.Send(new ProcessProviderEventCommand(provider, body, headers), cancellationToken);
        }
        catch (CodeDesignPlusException exception) when (TransientFailures.IsTransient(exception))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        return Ok();
    }
}
