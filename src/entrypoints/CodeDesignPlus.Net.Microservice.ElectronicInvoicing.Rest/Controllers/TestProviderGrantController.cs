using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.TestProvider;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// Test provider grants: the permission of a tenant to issue with a test provider, one that never sends to the tax
/// authority. Its documents have no fiscal validity.
/// </summary>
/// <remarks>
/// Granted only to whoever runs the platform, so no tenant can give itself the permission. The tenant is named by its
/// identifier; these operations do not depend on the tenant of the session.
/// </remarks>
/// <param name="mediator">Mediator that sends the commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Permisos para emitir con el proveedor de pruebas")]
public class TestProviderGrantController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Gets the test provider grant of a tenant.
    /// </summary>
    /// <remarks>
    /// The permission as it stands now. A tenant that never had one gets a permission that is not granted.
    /// </remarks>
    /// <param name="tenant">The identifier of the tenant.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The test provider grant.</returns>
    [HttpGet("{tenant:guid}")]
    [Description("Consultar el permiso de proveedor de pruebas de una copropiedad")]
    [ProducesResponseType<TestProviderGrantDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGrant(Guid tenant, CancellationToken cancellationToken)
    {
        return Ok(await mediator.Send(new GetTestProviderGrantQuery(tenant), cancellationToken));
    }

    /// <summary>
    /// Grants a tenant the test provider.
    /// </summary>
    /// <remarks>
    /// Lets the issuer of the tenant issue with a test provider. Granting it again changes nothing.
    /// </remarks>
    /// <param name="tenant">The identifier of the tenant.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The test provider was granted.</returns>
    [HttpPut("{tenant:guid}")]
    [Description("Conceder el proveedor de pruebas a una copropiedad")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Grant(Guid tenant, CancellationToken cancellationToken)
    {
        await mediator.Send(new GrantTestProviderCommand(tenant), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Revokes the test provider of a tenant.
    /// </summary>
    /// <remarks>
    /// The issuer of the tenant stops issuing with a test provider. What it already issued stays as it is.
    /// </remarks>
    /// <param name="tenant">The identifier of the tenant.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The test provider was revoked.</returns>
    [HttpDelete("{tenant:guid}")]
    [Description("Revocar el proveedor de pruebas de una copropiedad")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Revoke(Guid tenant, CancellationToken cancellationToken)
    {
        await mediator.Send(new RevokeTestProviderCommand(tenant), cancellationToken);

        return NoContent();
    }
}
