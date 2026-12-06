using System.ComponentModel;
using CodeDesignPlus.Net.Exceptions.Guards;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Quota;
using NodaTime.Text;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Quotas;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// Provider plan: the plan contracted with the technology provider, shared by every issuer of the platform. Shows how a
/// calendar month stands: the documents it includes, the ones used, the overage and its estimated cost.
/// </summary>
/// <remarks>
/// It does not depend on the tenant of the session and is granted only to whoever runs the platform.
/// </remarks>
/// <param name="mediator">Mediator that sends the queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Plan del proveedor tecnológico de la plataforma")]
public class PlatformProviderPlanController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Gets a month of the provider plan.
    /// </summary>
    /// <remarks>
    /// Measures the month now. Answers 204 when the contract with the provider does not cover the month.
    /// </remarks>
    /// <param name="month">Any day of the month, as <c>yyyy-MM-dd</c>. Leave it empty for the current month, in the time zone of the plan.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>How the month stands.</returns>
    /// <response code="204">The contract does not cover the month.</response>
    [HttpGet]
    [Description("Consultar un mes del plan del proveedor tecnológico")]
    [ProducesResponseType<ProviderPlanMonth>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GetMonth([FromQuery] string? month, CancellationToken cancellationToken)
    {
        LocalDate? day = null;

        if (!string.IsNullOrWhiteSpace(month))
        {
            var parsed = LocalDatePattern.Iso.Parse(month);

            InfrastructureGuard.IsFalse(parsed.Success, Infrastructure.Errors.InvalidDate);

            day = parsed.Value;
        }

        var measured = await mediator.Send(new GetProviderPlanMonthQuery(day), cancellationToken);

        if (measured is null)
        {
            return NoContent();
        }

        return Ok(measured);
    }
}
