using System.ComponentModel;
using CodeDesignPlus.Net.Exceptions.Guards;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.ProviderPlan;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Quota;
using NodaTime.Text;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Quotas;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// Provider plans: the plan contracted with each technology provider, shared by every issuer that issues with it. Holds
/// the documents included each month, the period of the contract, the price of the documents over the included ones and
/// the calendar of the provider, and shows how a calendar month stands.
/// </summary>
/// <remarks>
/// It does not depend on the tenant of the session and is granted only to whoever runs the platform.
/// </remarks>
/// <param name="mediator">Mediator that sends the commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Planes de los proveedores tecnológicos de la plataforma")]
public class PlatformProviderPlanController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Lists the provider plans
    /// </summary>
    /// <remarks>
    /// Every registered plan, ordered by provider, with its prices in minor units of its currency. Empty when none is
    /// registered.
    /// </remarks>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The provider plans.</returns>
    [HttpGet("plans")]
    [Description("Consultar los planes de los proveedores tecnológicos")]
    [ProducesResponseType<List<ProviderPlanDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProviderPlans(CancellationToken cancellationToken)
    {
        return Ok(await mediator.Send(new GetProviderPlansQuery(), cancellationToken));
    }

    /// <summary>
    /// Gets the plan of a provider
    /// </summary>
    /// <remarks>
    /// The plan as it stands now, with its prices in minor units of its currency. Fails when the provider has no plan.
    /// </remarks>
    /// <param name="provider">The code of the provider.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The provider plan.</returns>
    [HttpGet("plans/{provider}")]
    [Description("Consultar el plan de un proveedor tecnológico")]
    [ProducesResponseType<ProviderPlanDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProviderPlan(string provider, CancellationToken cancellationToken)
    {
        return Ok(await mediator.Send(new GetProviderPlanQuery(provider), cancellationToken));
    }

    /// <summary>
    /// Registers the plan of a provider
    /// </summary>
    /// <remarks>
    /// Registers the plan contracted with a provider that has none. The prices are written in major units, in the currency
    /// the provider quotes them in; every tier uses the same one.
    /// </remarks>
    /// <param name="command">The plan.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The plan was registered.</returns>
    [HttpPost("plans")]
    [Description("Registrar el plan de un proveedor tecnológico")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RegisterProviderPlan([FromBody] RegisterProviderPlanCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Updates the plan of a provider
    /// </summary>
    /// <remarks>
    /// Replaces the terms of the plan, as the provider renewed or changed them. The months already counted keep what they
    /// recorded; the next count uses the new terms.
    /// </remarks>
    /// <param name="provider">The code of the provider.</param>
    /// <param name="command">The new terms of the plan.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The plan was updated.</returns>
    [HttpPut("plans/{provider}")]
    [Description("Actualizar el plan de un proveedor tecnológico")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateProviderPlan(string provider, [FromBody] UpdateProviderPlanCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command with { Provider = provider }, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Gets a month of the plan of a provider
    /// </summary>
    /// <remarks>
    /// Measures the month now: the documents it includes, the ones used, the overage and its estimated cost. Answers 204
    /// when the contract with the provider does not cover the month. Without a provider it measures the only plan
    /// registered, and fails when there is none or there are several.
    /// </remarks>
    /// <param name="provider">The code of the provider. Leave it empty while a single plan is registered.</param>
    /// <param name="month">Any day of the month, as <c>yyyy-MM-dd</c>. Leave it empty for the current month, in the calendar of the provider.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>How the month stands.</returns>
    /// <response code="204">The contract does not cover the month.</response>
    [HttpGet]
    [Description("Consultar un mes del plan de un proveedor tecnológico")]
    [ProducesResponseType<ProviderPlanMonth>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GetMonth([FromQuery] string? provider, [FromQuery] string? month, CancellationToken cancellationToken)
    {
        LocalDate? day = null;

        if (!string.IsNullOrWhiteSpace(month))
        {
            var parsed = LocalDatePattern.Iso.Parse(month);

            InfrastructureGuard.IsFalse(parsed.Success, Infrastructure.Errors.InvalidDate);

            day = parsed.Value;
        }

        var measured = await mediator.Send(new GetProviderPlanMonthQuery(provider, day), cancellationToken);

        if (measured is null)
        {
            return NoContent();
        }

        return Ok(measured);
    }
}
