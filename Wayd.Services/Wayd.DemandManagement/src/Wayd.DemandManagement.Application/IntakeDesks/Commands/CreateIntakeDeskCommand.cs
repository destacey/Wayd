using Wayd.Common.Domain.Enums.DemandManagement;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.DemandManagement;
using Wayd.DemandManagement.Domain.Models;

namespace Wayd.DemandManagement.Application.IntakeDesks.Commands;

/// <summary>
/// Creates an intake desk with its initial members. The Manage permission is checked by the endpoint.
/// </summary>
/// <remarks>
/// No desk is seeded, so this is how a company sets up the review it will staff. It is also
/// how a desk gets its first Desk Admins.
/// </remarks>
/// <param name="Name">What its members and administrators call the desk.</param>
/// <param name="Description">The requester-facing description of what kind of ask to bring here.</param>
/// <param name="Visibility">How much of a request on the desk reaches people outside it.</param>
/// <param name="IsRequesterSelectable">Whether a requester can pick the desk.</param>
/// <param name="IsOpen">Whether the desk accepts new requests.</param>
/// <param name="RequesterMayAddParticipants">On a private desk, whether the requester may add participants themselves.</param>
/// <param name="Members">The employees named on the desk, each with their role.</param>
/// <param name="EstimationScaleId">The active estimation scale its requests are estimated on, or null for none.</param>
public sealed record CreateIntakeDeskCommand(
    string Name,
    string Description,
    IntakeDeskVisibility Visibility,
    bool IsRequesterSelectable,
    bool IsOpen,
    bool RequesterMayAddParticipants,
    IReadOnlyList<IntakeDeskMemberDetails> Members,
    Guid? EstimationScaleId = null) : ICommand<ObjectIdAndKey>;

public sealed class CreateIntakeDeskCommandValidator : CustomValidator<CreateIntakeDeskCommand>
{
    public CreateIntakeDeskCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(128);
        RuleFor(c => c.Description).NotEmpty().MaximumLength(1024);
        RuleFor(c => c.Visibility).IsInEnum();
        RuleFor(c => c.Members).NotNull()
            .Must(members => members.Select(m => m.EmployeeId).Distinct().Count() == members.Count)
            .WithMessage("An employee can hold only one role on a desk.");
        RuleFor(c => c.EstimationScaleId).NotEqual(Guid.Empty);
        RuleForEach(c => c.Members).ChildRules(member =>
        {
            member.RuleFor(m => m.EmployeeId).NotEmpty();
            member.RuleFor(m => m.Role).IsInEnum();
        });
    }
}

public sealed class CreateIntakeDeskCommandHandler(
    IDemandManagementDbContext dbContext,
    ICurrentPrincipal currentPrincipal,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CreateIntakeDeskCommand, ObjectIdAndKey>
{
    private readonly IDemandManagementDbContext _dbContext = dbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    public async Task<Result<ObjectIdAndKey>> Handle(CreateIntakeDeskCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (await _dbContext.IntakeDesks.AnyAsync(d => d.Name == name, cancellationToken))
            return Result.Failure<ObjectIdAndKey>("A desk with this name already exists.");

        var memberIds = request.Members.Select(m => m.EmployeeId).Distinct().ToArray();
        var activeMembers = await _dbContext.Employees
            .CountAsync(e => memberIds.Contains(e.Id) && e.IsActive, cancellationToken);
        if (activeMembers != memberIds.Length)
            return Result.Failure<ObjectIdAndKey>("Every member must be an active employee.");

        var scale = request.EstimationScaleId is { } scaleId
            ? await _dbContext.DemandEstimationScales.AsNoTracking().Include(s => s.Versions)
                .FirstOrDefaultAsync(s => s.Id == scaleId, cancellationToken)
            : null;
        if (request.EstimationScaleId is not null && scale is null)
            return Result.Failure<ObjectIdAndKey>(ChangeIntakeDeskEstimationScaleCommandHandler.EstimationScaleNotFoundError);

        var employeeId = await _currentPrincipal.GetEmployeeId(cancellationToken);
        var actor = EventActor.User(_currentUser.GetUserId(), employeeId);
        var now = _dateTimeProvider.Now;
        var desk = IntakeDesk.Create(
            name,
            request.Description,
            request.Visibility,
            request.IsRequesterSelectable,
            request.IsOpen,
            request.RequesterMayAddParticipants,
            request.Members,
            actor,
            now);

        if (scale is not null)
        {
            var estimated = desk.ChangeEstimationScale(scale, current: null, [], ScaleChangeEstimateHandling.Keep, actor, now);
            if (estimated.IsFailure)
                return Result.Failure<ObjectIdAndKey>(estimated.Error);
        }

        _dbContext.IntakeDesks.Add(desk);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new ObjectIdAndKey(desk.Id, desk.Key);
    }
}
