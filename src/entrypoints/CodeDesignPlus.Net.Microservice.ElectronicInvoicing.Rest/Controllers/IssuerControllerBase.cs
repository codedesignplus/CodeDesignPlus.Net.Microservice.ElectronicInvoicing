using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Issuer.Commands;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Issuer.Commands.RegisterIssuer;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Issuer.Commands.UpdateIssuer;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Issuer.Queries.GetIssuer;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Issuer.Queries.GetIssuerOptions;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Controllers;

/// <summary>
/// The operations on an issuer: its fiscal data, its provider, its mandate and its enablement. Each controller that
/// derives from it fixes the scope: the tenant of the session or the platform's issuer.
/// </summary>
/// <remarks>
/// The scope is fixed by the controller on every command, whatever the body says, so a tenant's endpoint can never
/// reach the platform's issuer.
/// </remarks>
/// <param name="mediator">Mediator that sends the commands and queries.</param>
/// <param name="platformIssuer">Whether the controller works with the platform's issuer.</param>
[Description("Emisor de factura electrónica: operaciones compartidas por la copropiedad y la plataforma")]
public abstract class IssuerControllerBase(IMediator mediator, bool platformIssuer) : ControllerBase
{
    /// <summary>
    /// Gets the issuer.
    /// </summary>
    /// <remarks>
    /// The issuer with its fiscal data, its status, what its provider can do and how many documents its quota has left.
    /// Answers 204 when no issuer is registered yet.
    /// </remarks>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The issuer.</returns>
    /// <response code="204">No issuer is registered yet.</response>
    [HttpGet]
    [Description("Consultar el emisor")]
    [ProducesResponseType<IssuerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GetIssuer(CancellationToken cancellationToken)
    {
        var issuer = await mediator.Send(new GetIssuerQuery(null, platformIssuer), cancellationToken);

        return issuer is null ? NoContent() : Ok(issuer);
    }

    /// <summary>
    /// Gets the options of the issuer form.
    /// </summary>
    /// <remarks>
    /// The lists of the tax authority of the country (types of identification, of person, tax regimes and fiscal
    /// responsibilities), the version of the mandate in force and the providers the issuer may choose. It answers before
    /// the issuer is registered, so a form can be filled from it.
    /// </remarks>
    /// <param name="country">The country, as an ISO 3166-1 alpha-2 code. Leave it empty for the country of the deployment.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The options of the form.</returns>
    [HttpGet("options")]
    [Description("Consultar las opciones del formulario del emisor")]
    [ProducesResponseType<IssuerOptionsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetIssuerOptions([FromQuery] string? country, CancellationToken cancellationToken)
    {
        return Ok(await mediator.Send(new GetIssuerOptionsQuery(country, platformIssuer), cancellationToken));
    }

    /// <summary>
    /// Registers the issuer.
    /// </summary>
    /// <remarks>
    /// Registers the company with its fiscal data and the provider it will issue with. Sending it again once the issuer
    /// exists changes nothing, so it can be retried safely after a network failure.
    /// </remarks>
    /// <param name="command">The fiscal data and the provider.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The issuer was registered.</returns>
    [HttpPost]
    [Description("Registrar el emisor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RegisterIssuer([FromBody] RegisterIssuerCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command with { PlatformIssuer = platformIssuer }, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Updates the issuer.
    /// </summary>
    /// <remarks>
    /// Replaces the fiscal data of the issuer. Once the issuer exists in its provider, the provider receives the new data
    /// first.
    /// </remarks>
    /// <param name="command">The new fiscal data.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The issuer was updated.</returns>
    [HttpPut]
    [Description("Actualizar el emisor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateIssuer([FromBody] UpdateIssuerCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command with { PlatformIssuer = platformIssuer }, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Chooses the provider of the issuer.
    /// </summary>
    /// <remarks>
    /// Changes the technology provider the issuer will issue with. It can only change before the issuer is created in a
    /// provider.
    /// </remarks>
    /// <param name="command">The provider.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The provider was chosen.</returns>
    [HttpPut("provider")]
    [Description("Elegir el proveedor del emisor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChooseProvider([FromBody] ChooseIssuerProviderCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command with { PlatformIssuer = platformIssuer }, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Accepts the mandate.
    /// </summary>
    /// <remarks>
    /// Records that the user of the session accepted, on behalf of the issuer, the mandate that lets the provider issue
    /// in its name, with the version accepted and, optionally, the signed document.
    /// </remarks>
    /// <param name="command">The version of the mandate and the signed document.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The mandate was accepted.</returns>
    [HttpPost("mandate")]
    [Description("Aceptar el mandato del emisor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AcceptMandate([FromBody] AcceptIssuerMandateCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command with { PlatformIssuer = platformIssuer }, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Creates the issuer in its provider.
    /// </summary>
    /// <remarks>
    /// Creates the company in the technology provider, with the person the provider registers as its user. The issuer
    /// needs its fiscal data and the accepted mandate first. Sending it again once the issuer exists in the provider
    /// changes nothing.
    /// </remarks>
    /// <param name="command">The person the provider registers as the user of the issuer.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The issuer was created in its provider.</returns>
    [HttpPost("provision")]
    [Description("Crear el emisor en su proveedor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Provision([FromBody] ProvisionIssuerCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command with { PlatformIssuer = platformIssuer }, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Starts the enablement tests.
    /// </summary>
    /// <remarks>
    /// Starts the tests the tax authority asks for before an issuer may issue, with the identifier of the test set it
    /// gave. With providers that run the test set themselves, the documents of the set are sent right away.
    /// </remarks>
    /// <param name="command">The test set.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The enablement tests started.</returns>
    [HttpPost("testing")]
    [Description("Iniciar las pruebas de habilitación del emisor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> StartTesting([FromBody] StartIssuerTestingCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command with { PlatformIssuer = platformIssuer }, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Enables the issuer.
    /// </summary>
    /// <remarks>
    /// Lets the issuer issue in an environment of the tax authority: tests, enablement or production.
    /// </remarks>
    /// <param name="command">The environment.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The issuer was enabled.</returns>
    [HttpPost("enable")]
    [Description("Habilitar el emisor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Enable([FromBody] EnableIssuerCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command with { PlatformIssuer = platformIssuer }, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Suspends the issuer.
    /// </summary>
    /// <remarks>
    /// The issuer stops issuing until it is enabled again. What it already issued stays as it is.
    /// </remarks>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The issuer was suspended.</returns>
    [HttpPost("suspend")]
    [Description("Suspender el emisor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Suspend(CancellationToken cancellationToken)
    {
        await mediator.Send(new SuspendIssuerCommand { PlatformIssuer = platformIssuer }, cancellationToken);

        return NoContent();
    }
}
