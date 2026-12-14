using CodeDesignPlus.Net.Exceptions.Extensions;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Providers;
using Microsoft.Extensions.Options;
using CodeDesignPlus.Net.Core.Abstractions.Attributes;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.NumberingRange;

/// <summary>
/// Registers by hand a numbering resolution the tax authority authorized to the issuer.
/// </summary>
/// <param name="DocumentType">The type of document the resolution numbers.</param>
/// <param name="ResolutionNumber">The number of the resolution, such as <c>18764000001234</c>.</param>
/// <param name="TechnicalKey">The technical key of the resolution, which goes into the CUFE of the invoices. Optional; the point of sale does not use it.</param>
/// <param name="Prefix">The authorized prefix, up to four letters or digits, such as <c>FEAL</c>.</param>
/// <param name="From">The first authorized number, such as <c>1</c>.</param>
/// <param name="To">The last authorized number, such as <c>5000</c>.</param>
/// <param name="ValidFrom">The first day the resolution is valid, as <c>yyyy-MM-dd</c>.</param>
/// <param name="ValidUntil">The last day the resolution is valid, as <c>yyyy-MM-dd</c>.</param>
public record RegisterNumberingRangeCommand(ElectronicDocumentType DocumentType, string ResolutionNumber, string? TechnicalKey, string Prefix, [property: NotMoney] long From, [property: NotMoney] long To, LocalDate ValidFrom, LocalDate ValidUntil) : ICommand<Guid>
{
    /// <summary>
    /// Whether it works with the platform's issuer instead of the one of the tenant of the user. The endpoint sets it; the
    /// body of the request cannot.
    /// </summary>
    [Newtonsoft.Json.JsonIgnore]
    public bool PlatformIssuer { get; init; }
}

/// <summary>
/// Validates <see cref="RegisterNumberingRangeCommand"/>.
/// </summary>
public class RegisterNumberingRangeValidator : AbstractValidator<RegisterNumberingRangeCommand>
{
    /// <summary>
    /// Declares the rules of the command.
    /// </summary>
    public RegisterNumberingRangeValidator()
    {
        RuleFor(x => x.DocumentType).IsInEnum();
        RuleFor(x => x.ResolutionNumber).NotEmpty().MaximumLength(FieldLength.Name);
        RuleFor(x => x.TechnicalKey).MaximumLength(FieldLength.Title);
        RuleFor(x => x.Prefix).Must(NumberingRangeAggregate.IsValidPrefix).WithErrorCode(DomainErrors.PrefixIsInvalid.GetCode()).WithMessage(_ => DomainErrors.PrefixIsInvalid.GetMessage());
        RuleFor(x => x.From).GreaterThanOrEqualTo(0);
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From);
        RuleFor(x => x.ValidUntil).GreaterThanOrEqualTo(x => x.ValidFrom);
    }
}

/// <summary>
/// Handles <see cref="RegisterNumberingRangeCommand"/>.
/// </summary>
/// <remarks>
/// The id derives from the issuer, the type, the prefix and the resolution: registering it again ends well and keeps its
/// next number. When the provider of the issuer numbers, the range is kept as an informative mirror. Only the request
/// that saves it publishes <see cref="NumberingRangeRegisteredDomainEvent"/>.
/// </remarks>
/// <param name="ranges">The repository of the ranges.</param>
/// <param name="issuers">The repository of the issuers.</param>
/// <param name="factory">The adapters of the providers.</param>
/// <param name="user">The context of the user.</param>
/// <param name="pubsub">The bus where the events are published.</param>
public class RegisterNumberingRangeCommandHandler(INumberingRangeRepository ranges, IIssuerRepository issuers, IElectronicInvoiceProviderFactory factory, IUserContext user, IPubSub pubsub) : ICommandHandler<RegisterNumberingRangeCommand, Guid>
{
    /// <summary>
    /// Registers the range unless it already exists.
    /// </summary>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The id of the range.</returns>
    public async ValueTask<Guid> Handle(RegisterNumberingRangeCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var tenant = IssuerScope.TenantOf(request.PlatformIssuer, user);

        var issuer = await issuers.FindAsync<IssuerAggregate>(IssuerAggregate.IdFor(tenant), cancellationToken);

        ApplicationGuard.IsNull(issuer, Errors.IssuerNotFound);

        var id = NumberingRangeAggregate.IdFor(issuer.Id, request.DocumentType, request.Prefix, request.ResolutionNumber);

        if (await ranges.ExistsAsync<NumberingRangeAggregate>(id, cancellationToken))
        {
            return id;
        }

        var source = factory.Get(issuer.Provider).Capabilities.Numbering == NumberingMode.ByPlatform ? NumberingSource.Platform : NumberingSource.Provider;
        var data = new NumberingResolution(request.DocumentType, request.ResolutionNumber, request.TechnicalKey, request.Prefix, request.From, request.To, request.ValidFrom, request.ValidUntil);

        var range = NumberingRangeAggregate.Create(tenant, issuer.Id, data, source, user.IdUser);

        if (await ranges.CreateIfAbsentAsync(range, cancellationToken))
        {
            await pubsub.PublishAsync(range.GetAndClearEvents(), cancellationToken);
        }

        return id;
    }
}

/// <summary>
/// Brings from the provider the numbering resolution of a prefix and registers it for a type of document.
/// </summary>
/// <param name="DocumentType">The type of document the resolution numbers; the provider does not say it.</param>
/// <param name="Prefix">The prefix of the resolution in the provider, such as <c>FEAL</c>.</param>
public record SyncNumberingRangeCommand(ElectronicDocumentType DocumentType, string Prefix) : ICommand<Guid>
{
    /// <summary>
    /// Whether it works with the platform's issuer instead of the one of the tenant of the user. The endpoint sets it; the
    /// body of the request cannot.
    /// </summary>
    [Newtonsoft.Json.JsonIgnore]
    public bool PlatformIssuer { get; init; }
}

/// <summary>
/// Validates <see cref="SyncNumberingRangeCommand"/>.
/// </summary>
public class SyncNumberingRangeValidator : AbstractValidator<SyncNumberingRangeCommand>
{
    /// <summary>
    /// Declares the rules of the command.
    /// </summary>
    public SyncNumberingRangeValidator()
    {
        RuleFor(x => x.DocumentType).IsInEnum();
        RuleFor(x => x.Prefix).Must(NumberingRangeAggregate.IsValidPrefix).WithErrorCode(DomainErrors.PrefixIsInvalid.GetCode()).WithMessage(_ => DomainErrors.PrefixIsInvalid.GetMessage());
    }
}

/// <summary>
/// Handles <see cref="SyncNumberingRangeCommand"/>.
/// </summary>
/// <param name="ranges">The repository of the ranges.</param>
/// <param name="issuers">The repository of the issuers.</param>
/// <param name="factory">The adapters of the providers.</param>
/// <param name="user">The context of the user.</param>
/// <param name="pubsub">The bus where the events are published.</param>
/// <remarks>
/// A range created or changed publishes <see cref="NumberingRangeRegisteredDomainEvent"/>; one the provider has as it was
/// publishes nothing.
/// </remarks>
public class SyncNumberingRangeCommandHandler(INumberingRangeRepository ranges, IIssuerRepository issuers, IElectronicInvoiceProviderFactory factory, IUserContext user, IPubSub pubsub) : ICommandHandler<SyncNumberingRangeCommand, Guid>
{
    /// <summary>
    /// Creates the range or refreshes it with what the provider says, keeping its next number.
    /// </summary>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The id of the range.</returns>
    public async ValueTask<Guid> Handle(SyncNumberingRangeCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var tenant = IssuerScope.TenantOf(request.PlatformIssuer, user);

        var issuer = await issuers.FindAsync<IssuerAggregate>(IssuerAggregate.IdFor(tenant), cancellationToken);

        ApplicationGuard.IsNull(issuer, Errors.IssuerNotFound);

        var provider = factory.FindProvisioning(issuer.Provider);

        ApplicationGuard.IsNull(provider, Errors.ProviderCannotProvisionIssuers);

        var resolutions = await provider.GetNumberingRangesAsync(ProviderIssuer.From(issuer), cancellationToken);
        var found = resolutions.FirstOrDefault(x => string.Equals(x.Prefix, request.Prefix, StringComparison.Ordinal));

        ApplicationGuard.IsNull(found, Errors.ProviderResolutionNotFound);

        var data = new NumberingResolution(request.DocumentType, found.ResolutionNumber, found.TechnicalKey, found.Prefix, found.From, found.To, found.ValidFrom, found.ValidUntil);
        var id = NumberingRangeAggregate.IdFor(issuer.Id, request.DocumentType, found.Prefix, found.ResolutionNumber);
        var source = provider.Capabilities.Numbering == NumberingMode.ByPlatform ? NumberingSource.Platform : NumberingSource.Provider;

        NumberingRangeAggregate? saved = null;

        await ranges.UpdateWithRetryAsync(
            async () => await ranges.FindAsync<NumberingRangeAggregate>(id, cancellationToken) ?? NumberingRangeAggregate.Create(tenant, issuer.Id, data, source, user.IdUser),
            range =>
            {
                // A conflict reads again and runs this again: only the attempt that is saved publishes.
                saved = range.Version == 0 || range.Refresh(data, user.IdUser) ? range : null;

                return saved is not null;
            },
            cancellationToken);

        if (saved is not null)
        {
            await pubsub.PublishAsync(saved.GetAndClearEvents(), cancellationToken);
        }

        return id;
    }
}

/// <summary>
/// The numbering ranges of the issuer of the tenant of the user.
/// </summary>
/// <param name="DocumentType">Only the ranges of this type; null for all.</param>
public record GetNumberingRangesQuery(ElectronicDocumentType? DocumentType) : IQuery<List<NumberingRangeDto>>
{
    /// <summary>
    /// Whether it works with the platform's issuer instead of the one of the tenant of the user. The endpoint sets it; the
    /// body of the request cannot.
    /// </summary>
    [Newtonsoft.Json.JsonIgnore]
    public bool PlatformIssuer { get; init; }
}

/// <summary>
/// Handles <see cref="GetNumberingRangesQuery"/>.
/// </summary>
/// <remarks>
/// The next number and the numbers left count the ones already used, by this service or by its callers: a caller that
/// numbers its own documents (ms-invoicing) does not move the next number of the range, so the highest consecutive its
/// documents carry inside the range says how far it went. The same for the ranges of the tenants and of the platform.
/// </remarks>
/// <param name="ranges">The repository of the ranges.</param>
/// <param name="documents">The repository of the documents.</param>
/// <param name="user">The context of the user.</param>
public class GetNumberingRangesQueryHandler(INumberingRangeRepository ranges, IElectronicDocumentRepository documents, IUserContext user) : IQueryHandler<GetNumberingRangesQuery, List<NumberingRangeDto>>
{
    /// <summary>
    /// Reads the ranges.
    /// </summary>
    /// <param name="request">The query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ranges, the inactive ones too, by type and then the earliest validity first.</returns>
    public async ValueTask<List<NumberingRangeDto>> Handle(GetNumberingRangesQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var tenant = IssuerScope.TenantOf(request.PlatformIssuer, user);

        var found = await ranges.FindAllAsync(tenant, request.DocumentType, cancellationToken);
        var dtos = new List<NumberingRangeDto>(found.Count);

        // One read of the index per range: an issuer has a handful of ranges.
        foreach (var range in found)
        {
            var highestUsed = await documents.FindHighestConsecutiveAsync(range.IssuerId, range.DocumentType, range.Prefix, range.From, range.To, cancellationToken);

            dtos.Add(NumberingRangeDto.Of(range, highestUsed));
        }

        return [.. dtos.OrderBy(x => x.DocumentType).ThenBy(x => x.ValidFrom)];
    }
}

/// <summary>
/// What the service shows of a numbering range.
/// </summary>
public class NumberingRangeDto
{
    /// <summary>
    /// The identifier of the numbering range.
    /// </summary>
    /// <example>0b8e4d2a-6c1f-4a7e-b3d9-8f2c5e1a7d64</example>
    public Guid Id { get; set; }

    /// <summary>
    /// The type of document it numbers.
    /// </summary>
    public ElectronicDocumentType DocumentType { get; set; }

    /// <summary>
    /// The number of the resolution.
    /// </summary>
    /// <example>18764000001234</example>
    public string ResolutionNumber { get; set; } = null!;

    /// <summary>
    /// Whether it has its technical key. The key itself is never shown.
    /// </summary>
    /// <example>true</example>
    public bool HasTechnicalKey { get; set; }

    /// <summary>
    /// The prefix.
    /// </summary>
    /// <example>FEAL</example>
    public string Prefix { get; set; } = null!;

    /// <summary>
    /// The first number.
    /// </summary>
    /// <example>1</example>
    [NotMoney]
    public long From { get; set; }

    /// <summary>
    /// The last number.
    /// </summary>
    /// <example>5000</example>
    [NotMoney]
    public long To { get; set; }

    /// <summary>
    /// The next number to give: one past the last number used, by this service or by its callers.
    /// </summary>
    /// <example>188</example>
    [NotMoney]
    public long Next { get; set; }

    /// <summary>
    /// The last number already used, by this service or by its callers; null when none was used. A correction cannot leave
    /// the last number of the range below it.
    /// </summary>
    /// <example>187</example>
    [NotMoney]
    public long? LastUsed { get; set; }

    /// <summary>
    /// How many numbers are left after the last one used.
    /// </summary>
    /// <example>4813</example>
    [NotMoney]
    public long Remaining { get; set; }

    /// <summary>
    /// The first day of the validity.
    /// </summary>
    /// <example>2026-01-15</example>
    public LocalDate ValidFrom { get; set; }

    /// <summary>
    /// The last day of the validity.
    /// </summary>
    /// <example>2028-01-15</example>
    public LocalDate ValidUntil { get; set; }

    /// <summary>
    /// Who gives the numbers.
    /// </summary>
    public NumberingSource Source { get; set; }

    /// <summary>
    /// Whether it is in use. An inactive range gives no numbers until it is activated again.
    /// </summary>
    /// <example>true</example>
    public bool IsActive { get; set; }

    /// <summary>
    /// The range as the service shows it.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <param name="highestUsed">The highest consecutive of the range a document carries, or null when none does.</param>
    /// <returns>The DTO.</returns>
    public static NumberingRangeDto Of(NumberingRangeAggregate range, long? highestUsed) => new()
    {
        Id = range.Id,
        DocumentType = range.DocumentType,
        ResolutionNumber = range.ResolutionNumber,
        HasTechnicalKey = !string.IsNullOrWhiteSpace(range.TechnicalKey),
        Prefix = range.Prefix,
        From = range.From,
        To = range.To,
        Next = range.NextAfter(highestUsed),
        LastUsed = range.LastUsed(highestUsed),
        Remaining = range.RemainingAfter(highestUsed),
        ValidFrom = range.ValidFrom,
        ValidUntil = range.ValidUntil,
        Source = range.Source,
        IsActive = range.IsActive
    };
}

/// <summary>
/// The round of the daily watch: announces the ranges that run out of numbers or of validity.
/// </summary>
public record WatchNumberingRangesCommand : ICommand<int>;

/// <summary>
/// Handles <see cref="WatchNumberingRangesCommand"/>.
/// </summary>
/// <remarks>
/// Each range is looked at on the calendar of its issuer; a range whose issuer or time zone cannot be found fails with
/// <c>233</c>. A range already announced is not announced again until it is refreshed. Every range is tried; the round
/// throws at the end if any failed. The numbers left of a range this service
/// numbers count also the ones its callers gave (they do not move its next number): from the highest consecutive a
/// document of the range carries.
/// </remarks>
/// <param name="ranges">The repository of the ranges.</param>
/// <param name="documents">The repository of the documents.</param>
/// <param name="issuers">The repository of the issuers.</param>
/// <param name="pubsub">The bus.</param>
/// <param name="clock">The clock.</param>
/// <param name="options">The options of the service.</param>
/// <param name="logger">The logger.</param>
public class WatchNumberingRangesCommandHandler(INumberingRangeRepository ranges, IElectronicDocumentRepository documents, IIssuerRepository issuers, IPubSub pubsub, IClock clock, IOptions<ElectronicInvoicingOptions> options, ILogger<WatchNumberingRangesCommandHandler> logger) : ICommandHandler<WatchNumberingRangesCommand, int>
{
    /// <summary>
    /// Runs the watch.
    /// </summary>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>How many alerts were raised.</returns>
    /// <exception cref="InvalidOperationException">Thrown at the end when any range failed.</exception>
    public async ValueTask<int> Handle(WatchNumberingRangesCommand request, CancellationToken cancellationToken)
    {
        var now = clock.GetCurrentInstant();
        var alerts = options.Value.NumberingAlerts;

        // Every active range: which day it is, and so whether a range already ended, is known only on the calendar of its
        // issuer (Kappali pendings/793).
        var watched = await ranges.FindWatchedAsync(cancellationToken);
        var zones = new Dictionary<Guid, DateTimeZone>();
        var raised = 0;
        var failed = 0;

        foreach (var range in watched)
        {
            try
            {
                if (!zones.TryGetValue(range.IssuerId, out var zone))
                {
                    var issuer = await issuers.FindAsync<IssuerAggregate>(range.IssuerId, cancellationToken);

                    // Without its issuer, the range has no calendar to say which day it is: it fails, and is counted and
                    // logged with the others, instead of being looked at on a calendar that is not its own.
                    zone = issuer is null ? null : DateTimeZoneProviders.Tzdb.GetZoneOrNull(issuer.TimeZoneId);

                    ApplicationGuard.IsNull(zone, Errors.TenantTimeZoneNotResolved);

                    zones[range.IssuerId] = zone!;
                }

                var today = now.InZone(zone).Date;

                // An ended range raises nothing (CheckRunningOut says so too): its numbers are not counted.
                if (today > range.ValidUntil)
                {
                    continue;
                }

                var highestUsed = range.Source == NumberingSource.Platform ? await documents.FindHighestConsecutiveAsync(range.IssuerId, range.DocumentType, range.Prefix, range.From, range.To, cancellationToken) : null;
                NumberingRangeAggregate? saved = null;

                await ranges.UpdateWithRetryAsync(
                    () => ranges.FindAsync<NumberingRangeAggregate>(range.Id, cancellationToken),
                    fresh =>
                    {
                        saved = null;
                        fresh.GetAndClearEvents();

                        if (!fresh.CheckRunningOut(today, alerts.RemainingPercentage, alerts.DaysBeforeExpiry, highestUsed))
                        {
                            return false;
                        }

                        saved = fresh;

                        return true;
                    },
                    cancellationToken);

                var events = saved?.GetAndClearEvents() ?? [];

                if (events.Count > 0)
                {
                    raised += events.Count;

                    await pubsub.PublishAsync(events, cancellationToken);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failed++;

                logger.LogError(exception, "The watch of numbering range {RangeId} failed.", range.Id);
            }
        }

        if (failed > 0)
        {
            throw new InvalidOperationException($"The watch of {failed} of {watched.Count} numbering ranges failed.");
        }

        return raised;
    }
}
