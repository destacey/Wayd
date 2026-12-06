using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Employees.Commands;

/// <summary>
/// Gives an inactive employee Wayd owns its access back, moving its access end date first when one is given.
/// Refused for an employee a people sync manages, and when the employee would be left with no access end date or one
/// that has passed. A linked user follows at the next user sync.
/// </summary>
/// <param name="Id">The employee to activate.</param>
/// <param name="AccessEndDate">The new last day of access, today or later; null keeps the current one.</param>
public sealed record ActivateEmployeeCommand(Guid Id, LocalDate? AccessEndDate) : ICommand;

/// <summary>Requires the employee to activate.</summary>
public sealed class ActivateEmployeeCommandValidator : AbstractValidator<ActivateEmployeeCommand>
{
    public ActivateEmployeeCommandValidator()
    {
        RuleFor(c => c.Id)
            .NotEmpty();
    }
}

/// <summary>Activates an employee Wayd owns, as the current user.</summary>
public sealed class ActivateEmployeeCommandHandler(
    IWaydDbContext waydDbContext,
    ISystemCalendar systemCalendar,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<ActivateEmployeeCommandHandler> logger)
    : ICommandHandler<ActivateEmployeeCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<ActivateEmployeeCommandHandler> _logger = logger;

    public async Task<Result> Handle(ActivateEmployeeCommand request, CancellationToken cancellationToken)
    {
        var employee = await _waydDbContext.Employees
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);
        if (employee is null)
            return Result.Failure("Employee not found.");

        var result = employee.Reactivate(
            request.AccessEndDate,
            await _systemCalendar.Today(cancellationToken),
            EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()),
            _dateTimeProvider.Now);
        if (result.IsFailure)
        {
            _logger.LogWarning("Unable to activate employee {EmployeeId}: {Error}", request.Id, result.Error);
            return result;
        }

        await _waydDbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
