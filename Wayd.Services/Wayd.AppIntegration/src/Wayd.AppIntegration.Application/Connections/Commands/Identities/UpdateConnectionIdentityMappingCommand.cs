using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Wayd.AppIntegration.Application.Connections.Queries.Identities;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.AppIntegration.Application.Connections.Commands.Identities;

/// <summary>
/// What an admin decided about one external identity.
/// </summary>
public enum IdentityMappingAction
{
    /// <summary>Point the identity at an employee.</summary>
    Map = 0,

    /// <summary>Mark the identity as one that will never have an employee.</summary>
    Ignore = 1,

    /// <summary>Undo a prior decision, returning the identity to the review queue.</summary>
    Clear = 2,
}

/// <summary>
/// Applies one admin decision to one external identity.
/// </summary>
/// <remarks>
/// Deliberately per-row rather than the whole-list replace the team mappings use. A connection can
/// carry hundreds of identities, and posting every row to change one invites lost updates when two
/// admins work the queue at once.
/// </remarks>
/// <param name="ValidEmployeeIds">
/// Resolved by the caller so the handler never trusts an employee id straight off the wire, matching
/// how team mappings validate.
/// </param>
public sealed record UpdateConnectionIdentityMappingCommand(
    Guid ConnectionId,
    Guid MappingId,
    IdentityMappingAction Action,
    Guid? EmployeeId,
    Guid[] ValidEmployeeIds) : ICommand<IdentityMappingDecision>;

/// <summary>
/// The identity a decision was made about, so the caller can queue the attribution repoint. The
/// repoint is not dispatched here: it can touch tens of thousands of work items, and an admin
/// picking a name from a dropdown must not wait on it.
/// </summary>
/// <remarks>
/// The identity, not the decision: the repoint reads the identity's mapping when it runs, so a later
/// decision is what it applies.
/// </remarks>
/// <param name="Connector">The kind of outside system the identity belongs to.</param>
/// <param name="ExternalId">The external system's identity id.</param>
public sealed record IdentityMappingDecision(Connector Connector, string ExternalId);

public sealed class UpdateConnectionIdentityMappingCommandValidator : CustomValidator<UpdateConnectionIdentityMappingCommand>
{
    public UpdateConnectionIdentityMappingCommandValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(c => c.ConnectionId)
            .NotEmpty();

        RuleFor(c => c.MappingId)
            .NotEmpty();

        RuleFor(c => c.Action)
            .IsInEnum();

        RuleFor(c => c.EmployeeId)
            .NotNull()
            .NotEqual(Guid.Empty)
            .When(c => c.Action == IdentityMappingAction.Map)
            .WithMessage("An employee is required when mapping an identity.");
    }
}

public sealed class UpdateConnectionIdentityMappingCommandHandler(
    IAppIntegrationDbContext appIntegrationDbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUser currentUser,
    ILogger<UpdateConnectionIdentityMappingCommandHandler> logger)
    : ICommandHandler<UpdateConnectionIdentityMappingCommand, IdentityMappingDecision>
{
    private const string AppRequestName = nameof(UpdateConnectionIdentityMappingCommand);

    /// <summary>The message when the mapping keeps changing under the decision.</summary>
    internal const string ConcurrentChangeError = "The identity was changed while your decision was being saved. Refresh and try again.";

    private readonly IAppIntegrationDbContext _appIntegrationDbContext = appIntegrationDbContext;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly ILogger<UpdateConnectionIdentityMappingCommandHandler> _logger = logger;

    public async Task<Result<IdentityMappingDecision>> Handle(UpdateConnectionIdentityMappingCommand request, CancellationToken cancellationToken)
    {
        // Scoped by the connection's outside system as well as id: a mapping of another system must
        // not be reachable by guessing its id through this connection's endpoint.
        var scope = await ConnectionIdentityScope.Resolve(_appIntegrationDbContext, request.ConnectionId, cancellationToken);
        if (scope is null)
            return Result.Failure<IdentityMappingDecision>("External identity mapping not found.");

        // A sync refreshes every identity it meets, so one running now can save this row between the read and the
        // save below. Its row version refuses the later save, and the decision is applied again to the row as the
        // sync left it: the admin's decision is what was asked for, and the sync's change was only automatic.
        try
        {
            return await Decide(request, scope, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The failed save leaves the stale row tracked with the events it raised, and the next read would
            // return it unchanged. Nothing else is staged in this handler's scope.
            _appIntegrationDbContext.ChangeTracker?.Clear();
        }

        try
        {
            return await Decide(request, scope, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            _logger.LogWarning("{AppRequestName}: Connection {ConnectionId} identity {MappingId} changed twice while it was being decided.",
                AppRequestName, request.ConnectionId, request.MappingId);
            return Result.Failure<IdentityMappingDecision>(ConcurrentChangeError);
        }
    }

    /// <summary>Loads the mapping, applies the decision and saves it.</summary>
    private async Task<Result<IdentityMappingDecision>> Decide(
        UpdateConnectionIdentityMappingCommand request,
        ExternalIdentityScope scope,
        CancellationToken cancellationToken)
    {
        var mapping = await _appIntegrationDbContext.ExternalIdentityMappings
            .Where(scope.Includes())
            .FirstOrDefaultAsync(m => m.Id == request.MappingId, cancellationToken);
        if (mapping is null)
            return Result.Failure<IdentityMappingDecision>("External identity mapping not found.");

        var actor = EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId());
        var now = _dateTimeProvider.Now;

        switch (request.Action)
        {
            case IdentityMappingAction.Map:
                if (!request.EmployeeId.HasValue)
                    return Result.Failure<IdentityMappingDecision>("An employee is required when mapping an identity.");

                if (!request.ValidEmployeeIds.Contains(request.EmployeeId.Value))
                {
                    _logger.LogWarning("{AppRequestName}: Invalid employee {EmployeeId} for connection {ConnectionId} mapping {MappingId}.",
                        AppRequestName, request.EmployeeId, request.ConnectionId, request.MappingId);
                    return Result.Failure<IdentityMappingDecision>("The selected employee could not be found.");
                }

                var mapResult = mapping.MapToEmployee(request.EmployeeId.Value, actor, now);
                if (mapResult.IsFailure)
                    return Result.Failure<IdentityMappingDecision>(mapResult.Error);
                break;

            case IdentityMappingAction.Ignore:
                mapping.Ignore(actor, now);
                break;

            case IdentityMappingAction.Clear:
                mapping.ClearDecision(actor, now);
                break;

            default:
                return Result.Failure<IdentityMappingDecision>($"Unsupported identity mapping action '{request.Action}'.");
        }

        await _appIntegrationDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("{AppRequestName}: Connection {ConnectionId} identity {MappingId} set to {Status}.",
            AppRequestName, request.ConnectionId, request.MappingId, mapping.Status);

        return Result.Success(new IdentityMappingDecision(mapping.Connector, mapping.ExternalId));
    }
}
