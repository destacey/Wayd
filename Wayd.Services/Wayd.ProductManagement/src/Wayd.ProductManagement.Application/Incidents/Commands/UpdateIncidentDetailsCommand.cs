using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Events;
using Wayd.ProductManagement.Domain.Models;

namespace Wayd.ProductManagement.Application.Incidents.Commands;

public sealed record UpdateIncidentDetailsCommand(
    Guid Id,
    string Title,
    string? Symptoms,
    string? Remediation,
    string? RootCause,
    Guid SeverityLevelId,
    Instant NoticedAt,
    Instant? StartedAt,
    Instant? RecoveredAt,
    IReadOnlyList<Guid> ProductIds,
    Guid ReportedByEmployeeId,
    Guid? CommanderEmployeeId = null,
    IReadOnlyList<Guid>? ReleaseIds = null) : ICommand, IRequireLinkedEmployee;

public sealed class UpdateIncidentDetailsCommandValidator : AbstractValidator<UpdateIncidentDetailsCommand>
{
    public UpdateIncidentDetailsCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Title).NotEmpty().MaximumLength(256);
        RuleFor(c => c.Symptoms).MaximumLength(4096);
        RuleFor(c => c.Remediation).MaximumLength(4096);
        RuleFor(c => c.RootCause).MaximumLength(4096);
        RuleFor(c => c.SeverityLevelId).NotEmpty();
        // An omitted noticedAt binds to the default instant, which would date the incident to 1970.
        RuleFor(c => c.NoticedAt).NotEqual(default(Instant)).WithMessage("When the incident was noticed is required.");
        RuleFor(c => c.ProductIds).NotNull();
        RuleFor(c => c.ReportedByEmployeeId).NotEmpty();
        RuleFor(c => c.CommanderEmployeeId)
            .Must(id => id != Guid.Empty)
            .When(c => c.CommanderEmployeeId is not null);
    }
}

public sealed class UpdateIncidentDetailsCommandHandler(
    IProductManagementDbContext productManagementDbContext,
    ICurrentUser currentUser,
    ICurrentPrincipal currentPrincipal,
    IDateTimeProvider dateTimeProvider,
    ILogger<UpdateIncidentDetailsCommandHandler> logger)
    : ICommandHandler<UpdateIncidentDetailsCommand>
{
    private readonly IProductManagementDbContext _productManagementDbContext = productManagementDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<UpdateIncidentDetailsCommandHandler> _logger = logger;

    public async Task<Result> Handle(UpdateIncidentDetailsCommand request, CancellationToken cancellationToken)
    {
        var incident = await _productManagementDbContext.Incidents
            .Include(i => i.ProductLinks)
            .Include(i => i.ReleaseLinks)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (incident is null)
        {
            _logger.LogInformation("Incident {IncidentId} not found.", request.Id);
            return Result.Failure("Incident not found.");
        }

        var severity = await IncidentReferenceValidation.ValidateSeverityLevelInSelectedSet(
            _productManagementDbContext, request.SeverityLevelId, cancellationToken);
        if (severity.IsFailure)
        {
            return severity;
        }

        var products = await IncidentReferenceValidation.ValidateProductsExist(
            _productManagementDbContext, request.ProductIds, cancellationToken);
        if (products.IsFailure)
        {
            return products;
        }

        var releases = await IncidentReferenceValidation.ValidateReleasesExist(
            _productManagementDbContext, request.ReleaseIds ?? [], cancellationToken);
        if (releases.IsFailure)
        {
            return releases;
        }

        var reportedBy = await IncidentReferenceValidation.ValidateEmployeeExists(
            _productManagementDbContext, request.ReportedByEmployeeId, "Who reported the incident was not found.", cancellationToken);
        if (reportedBy.IsFailure)
        {
            return reportedBy;
        }

        var commander = await IncidentReferenceValidation.ValidateEmployeeExists(
            _productManagementDbContext, request.CommanderEmployeeId, "The commander was not found.", cancellationToken);
        if (commander.IsFailure)
        {
            return commander;
        }

        var employeeId = await _currentPrincipal.GetEmployeeId(cancellationToken);
        if (employeeId is null)
        {
            return Result.Failure("A linked employee is required.");
        }

        var actor = EventActor.User(_currentUser.GetUserId(), employeeId.Value);
        var timestamp = _dateTimeProvider.Now;
        var previousReportedBy = incident.ReportedByEmployeeId;
        var previousCommander = incident.CommanderEmployeeId;
        var createdByWayd = incident.TeamsChat?.CreatedByWayd ?? false;

        var updated = incident.UpdateDetails(
            request.Title,
            request.Symptoms,
            request.RootCause,
            request.SeverityLevelId,
            request.NoticedAt,
            request.StartedAt,
            request.RecoveredAt,
            request.ProductIds,
            actor,
            timestamp,
            request.ReleaseIds,
            request.ReportedByEmployeeId,
            setCommander: true,
            request.CommanderEmployeeId,
            request.Remediation);

        if (updated.IsFailure)
        {
            return updated;
        }

        if (IncidentTeamsMembership.SkippedBecauseMembersCannotBeAdded(
            createdByWayd,
            incident.ReportedByEmployeeId != previousReportedBy,
            incident.CommanderEmployeeId != previousCommander))
        {
            _logger.LogInformation(
                "Incident {IncidentKey}: {Reason}",
                incident.Key,
                IncidentTeamsMembership.MembersNotAdded);
        }

        await _productManagementDbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
