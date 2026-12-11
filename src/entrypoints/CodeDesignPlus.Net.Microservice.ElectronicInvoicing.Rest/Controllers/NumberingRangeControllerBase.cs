using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.NumberingRange;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.Enums;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// The operations on the numbering ranges of the issuer of a scope: the tenant of the session or the platform's issuer.
/// </summary>
/// <remarks>
/// The scope is fixed by the controller on every request, whatever the body says, so a tenant's endpoint can never
/// reach the platform's issuer.
/// </remarks>
/// <param name="mediator">Mediator that sends the commands and queries.</param>
/// <param name="platformIssuer">Whether the controller works with the platform's issuer.</param>
[Description("Rangos de numeración: operaciones compartidas por la copropiedad y la plataforma")]
public abstract class NumberingRangeControllerBase(IMediator mediator, bool platformIssuer) : ControllerBase
{
    /// <summary>
    /// Lists the numbering ranges.
    /// </summary>
    /// <remarks>
    /// The ranges of the issuer by type of document and then by the start of their validity, each one with its next
    /// number and how many numbers it has left.
    /// </remarks>
    /// <param name="documentType">Only the ranges of this type of document; all of them when it is missing.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The numbering ranges.</returns>
    [HttpGet]
    [Description("Consultar los rangos de numeración")]
    [ProducesResponseType<List<NumberingRangeDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetNumberingRanges([FromQuery] ElectronicDocumentType? documentType, CancellationToken cancellationToken)
    {
        var ranges = await mediator.Send(new GetNumberingRangesQuery(documentType) { PlatformIssuer = platformIssuer }, cancellationToken);

        return Ok(ranges);
    }

    /// <summary>
    /// Registers a numbering range.
    /// </summary>
    /// <remarks>
    /// Registers by hand a resolution of the tax authority. The identifier of the range comes from the issuer, the type,
    /// the prefix and the resolution, so registering the same resolution again changes nothing and keeps its next
    /// number. When the provider of the issuer gives the numbers itself, the range is kept for reference.
    /// </remarks>
    /// <param name="command">The resolution.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The identifier of the numbering range.</returns>
    [HttpPost]
    [Description("Registrar un rango de numeración")]
    [ProducesResponseType<Guid>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RegisterNumberingRange([FromBody] RegisterNumberingRangeCommand command, CancellationToken cancellationToken)
    {
        var id = await mediator.Send(command with { PlatformIssuer = platformIssuer }, cancellationToken);

        return Ok(id);
    }

    /// <summary>
    /// Synchronizes a numbering range from the provider.
    /// </summary>
    /// <remarks>
    /// Brings from the provider the resolution of a prefix and registers it for a type of document; the provider does
    /// not say which type a resolution numbers. Synchronizing it again updates the range with what the provider has.
    /// </remarks>
    /// <param name="command">The type of document and the prefix.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The identifier of the numbering range.</returns>
    [HttpPost("sync")]
    [Description("Sincronizar un rango de numeración desde el proveedor")]
    [ProducesResponseType<Guid>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SyncNumberingRange([FromBody] SyncNumberingRangeCommand command, CancellationToken cancellationToken)
    {
        var id = await mediator.Send(command with { PlatformIssuer = platformIssuer }, cancellationToken);

        return Ok(id);
    }

    /// <summary>
    /// Corrects a numbering range.
    /// </summary>
    /// <remarks>
    /// Corrects a range registered with a wrong value: its technical key, its first and last numbers and its validity.
    /// The type, the prefix and the resolution number are not corrected; a different resolution is registered as another
    /// range. Without a technical key it keeps the one it has. The next number never goes back: it goes up to the new
    /// first number when it was below it, and the correction is refused when the numbers already given do not fit in the
    /// corrected range.
    /// </remarks>
    /// <param name="id">The identifier of the numbering range.</param>
    /// <param name="command">The corrected values.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The numbering range was corrected.</returns>
    [HttpPut("{id}")]
    [Description("Corregir un rango de numeración")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CorrectNumberingRange(Guid id, [FromBody] CorrectNumberingRangeCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command with { Id = id, PlatformIssuer = platformIssuer }, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Deactivates a numbering range.
    /// </summary>
    /// <remarks>
    /// The range gives no more numbers until it is activated again. Deactivating one already inactive changes nothing.
    /// </remarks>
    /// <param name="id">The identifier of the numbering range.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The numbering range is inactive.</returns>
    [HttpPatch("{id}/deactivate")]
    [Description("Desactivar un rango de numeración")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeactivateNumberingRange(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeactivateNumberingRangeCommand(id) { PlatformIssuer = platformIssuer }, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Activates a numbering range.
    /// </summary>
    /// <remarks>
    /// The range gives numbers again, from the next number it had. Activating one already active changes nothing.
    /// </remarks>
    /// <param name="id">The identifier of the numbering range.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The numbering range is active.</returns>
    [HttpPatch("{id}/activate")]
    [Description("Activar un rango de numeración")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ActivateNumberingRange(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new ActivateNumberingRangeCommand(id) { PlatformIssuer = platformIssuer }, cancellationToken);

        return NoContent();
    }
}
