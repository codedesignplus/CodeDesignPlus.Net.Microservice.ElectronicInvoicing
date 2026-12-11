using CodeDesignPlus.Net.Core.Abstractions.Attributes;
using CodeDesignPlus.Net.Exceptions.Extensions;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.NumberingRange;

/// <summary>
/// Corrects a numbering range registered with a wrong value. The type, the prefix and the resolution number are not
/// corrected: they make the range, and a different one is registered as another range.
/// </summary>
/// <param name="Id">The id of the range. The endpoint takes it from the route.</param>
/// <param name="TechnicalKey">The technical key of the resolution, which goes into the CUFE. Null or blank keeps the one it has, since it is never shown.</param>
/// <param name="From">The first authorized number, such as <c>990000000</c>.</param>
/// <param name="To">The last authorized number, such as <c>995000000</c>.</param>
/// <param name="ValidFrom">The first day the resolution is valid, as <c>yyyy-MM-dd</c>.</param>
/// <param name="ValidUntil">The last day the resolution is valid, as <c>yyyy-MM-dd</c>.</param>
public record CorrectNumberingRangeCommand(Guid Id, string? TechnicalKey, [property: NotMoney] long From, [property: NotMoney] long To, LocalDate ValidFrom, LocalDate ValidUntil) : ICommand
{
    /// <summary>
    /// Whether it works with the platform's issuer instead of the one of the tenant of the user. The endpoint sets it; the
    /// body of the request cannot.
    /// </summary>
    [Newtonsoft.Json.JsonIgnore]
    public bool PlatformIssuer { get; init; }
}

/// <summary>
/// Validates <see cref="CorrectNumberingRangeCommand"/>.
/// </summary>
public class CorrectNumberingRangeValidator : AbstractValidator<CorrectNumberingRangeCommand>
{
    /// <summary>
    /// Declares the rules of the command.
    /// </summary>
    public CorrectNumberingRangeValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.TechnicalKey).MaximumLength(FieldLength.Title);
        RuleFor(x => x.From).GreaterThanOrEqualTo(0);
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).WithErrorCode(DomainErrors.NumberingRangeEndsBeforeItStarts.GetCode()).WithMessage(_ => DomainErrors.NumberingRangeEndsBeforeItStarts.GetMessage());
        RuleFor(x => x.ValidUntil).GreaterThanOrEqualTo(x => x.ValidFrom).WithErrorCode(DomainErrors.NumberingRangeValidityIsReversed.GetCode()).WithMessage(_ => DomainErrors.NumberingRangeValidityIsReversed.GetMessage());
    }
}

/// <summary>
/// Handles <see cref="CorrectNumberingRangeCommand"/>.
/// </summary>
/// <remarks>
/// The range must be of the issuer of the scope: one of another issuer or a deleted one is not found (<c>235</c>), as one
/// that does not exist. A correction that changes nothing publishes nothing.
/// <para>
/// The numbers already used come from the documents of the issuer with the type and the prefix of the range, inside the
/// range as it is stored: a caller that numbers its own documents (ms-invoicing) does not move the next number of the
/// range, so only its documents say how far it went. The corrected range must keep them all inside (<c>179</c> and
/// <c>182</c>). A conflict reads the range and the documents again.
/// </para>
/// </remarks>
/// <param name="ranges">The repository of the ranges.</param>
/// <param name="documents">The repository of the documents.</param>
/// <param name="user">The context of the user.</param>
/// <param name="pubsub">The bus where the events are published.</param>
public class CorrectNumberingRangeCommandHandler(INumberingRangeRepository ranges, IElectronicDocumentRepository documents, IUserContext user, IPubSub pubsub) : ICommandHandler<CorrectNumberingRangeCommand>
{
    /// <summary>
    /// Corrects the range.
    /// </summary>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Nothing.</returns>
    public async ValueTask<Unit> Handle(CorrectNumberingRangeCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var tenant = IssuerScope.TenantOf(request.PlatformIssuer, user);

        long? lowestUsed = null;
        long? highestUsed = null;

        await OwnedRange.ChangeAsync(
            ranges,
            pubsub,
            request.Id,
            tenant,
            range => range.Correct(request.TechnicalKey, request.From, request.To, request.ValidFrom, request.ValidUntil, lowestUsed, highestUsed, user.IdUser),
            cancellationToken,
            async range =>
            {
                lowestUsed = await documents.FindLowestConsecutiveAsync(range.IssuerId, range.DocumentType, range.Prefix, range.From, range.To, cancellationToken);
                highestUsed = await documents.FindHighestConsecutiveAsync(range.IssuerId, range.DocumentType, range.Prefix, range.From, range.To, cancellationToken);
            });

        return Unit.Value;
    }
}

/// <summary>
/// Takes a numbering range out of use: it gives no more numbers until it is activated again.
/// </summary>
/// <param name="Id">The id of the range.</param>
public record DeactivateNumberingRangeCommand(Guid Id) : ICommand
{
    /// <summary>
    /// Whether it works with the platform's issuer instead of the one of the tenant of the user. The endpoint sets it.
    /// </summary>
    [Newtonsoft.Json.JsonIgnore]
    public bool PlatformIssuer { get; init; }
}

/// <summary>
/// Validates <see cref="DeactivateNumberingRangeCommand"/>.
/// </summary>
public class DeactivateNumberingRangeValidator : AbstractValidator<DeactivateNumberingRangeCommand>
{
    /// <summary>
    /// Declares the rules of the command.
    /// </summary>
    public DeactivateNumberingRangeValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

/// <summary>
/// Handles <see cref="DeactivateNumberingRangeCommand"/>. A range already inactive ends well and publishes nothing.
/// </summary>
/// <param name="ranges">The repository of the ranges.</param>
/// <param name="user">The context of the user.</param>
/// <param name="pubsub">The bus where the events are published.</param>
public class DeactivateNumberingRangeCommandHandler(INumberingRangeRepository ranges, IUserContext user, IPubSub pubsub) : ICommandHandler<DeactivateNumberingRangeCommand>
{
    /// <summary>
    /// Deactivates the range.
    /// </summary>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Nothing.</returns>
    public async ValueTask<Unit> Handle(DeactivateNumberingRangeCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var tenant = IssuerScope.TenantOf(request.PlatformIssuer, user);

        await OwnedRange.ChangeAsync(ranges, pubsub, request.Id, tenant, range => range.Deactivate(user.IdUser), cancellationToken);

        return Unit.Value;
    }
}

/// <summary>
/// Puts back into use a numbering range that was deactivated.
/// </summary>
/// <param name="Id">The id of the range.</param>
public record ActivateNumberingRangeCommand(Guid Id) : ICommand
{
    /// <summary>
    /// Whether it works with the platform's issuer instead of the one of the tenant of the user. The endpoint sets it.
    /// </summary>
    [Newtonsoft.Json.JsonIgnore]
    public bool PlatformIssuer { get; init; }
}

/// <summary>
/// Validates <see cref="ActivateNumberingRangeCommand"/>.
/// </summary>
public class ActivateNumberingRangeValidator : AbstractValidator<ActivateNumberingRangeCommand>
{
    /// <summary>
    /// Declares the rules of the command.
    /// </summary>
    public ActivateNumberingRangeValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

/// <summary>
/// Handles <see cref="ActivateNumberingRangeCommand"/>. A range already active ends well and publishes nothing.
/// </summary>
/// <param name="ranges">The repository of the ranges.</param>
/// <param name="user">The context of the user.</param>
/// <param name="pubsub">The bus where the events are published.</param>
public class ActivateNumberingRangeCommandHandler(INumberingRangeRepository ranges, IUserContext user, IPubSub pubsub) : ICommandHandler<ActivateNumberingRangeCommand>
{
    /// <summary>
    /// Activates the range.
    /// </summary>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Nothing.</returns>
    public async ValueTask<Unit> Handle(ActivateNumberingRangeCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var tenant = IssuerScope.TenantOf(request.PlatformIssuer, user);

        await OwnedRange.ChangeAsync(ranges, pubsub, request.Id, tenant, range => range.Activate(user.IdUser), cancellationToken);

        return Unit.Value;
    }
}

/// <summary>
/// Changes a numbering range of the issuer of a scope with optimistic concurrency, and publishes what the saved attempt
/// raised.
/// </summary>
internal static class OwnedRange
{
    /// <summary>
    /// Reads the range, refuses it when it is not of the scope, applies the change and publishes its events.
    /// </summary>
    /// <param name="ranges">The repository of the ranges.</param>
    /// <param name="pubsub">The bus where the events are published.</param>
    /// <param name="id">The id of the range.</param>
    /// <param name="tenant">The tenant of the issuer of the scope.</param>
    /// <param name="change">The change; false when there was nothing to change.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="read">What the change needs to read about the range found, before it runs; read again on each attempt.</param>
    /// <exception cref="Exceptions.CodeDesignPlusException">Thrown with <c>235</c> when the range does not exist, is deleted or is of another issuer.</exception>
    public static async Task ChangeAsync(INumberingRangeRepository ranges, IPubSub pubsub, Guid id, Guid tenant, Func<NumberingRangeAggregate, bool> change, CancellationToken cancellationToken, Func<NumberingRangeAggregate, Task>? read = null)
    {
        NumberingRangeAggregate? saved = null;

        await ranges.UpdateWithRetryAsync(
            async () =>
            {
                var range = await ranges.FindAsync<NumberingRangeAggregate>(id, cancellationToken);

                // A range of another issuer is not found, as one that does not exist: its id says nothing to this scope. A
                // deleted one is not found either: correcting or activating it would bring it back.
                ApplicationGuard.IsTrue(range is null || range.IsDeleted || range.Tenant != tenant, Errors.NumberingRangeNotFound);

                if (read is not null)
                {
                    await read(range!);
                }

                return range!;
            },
            range =>
            {
                // A conflict reads again and runs this again: only the attempt that is saved publishes.
                saved = change(range) ? range : null;

                return saved is not null;
            },
            cancellationToken);

        if (saved is not null)
        {
            await pubsub.PublishAsync(saved.GetAndClearEvents(), cancellationToken);
        }
    }
}
