using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Employees.Commands;

/// <summary>
/// Releases an employee from its people sync to Wayd's admins, who write its details from then on. Every employee
/// Wayd owns has an access end date, so the release sets one. Whether the employee is active does not change.
/// </summary>
/// <param name="Id">The employee to release.</param>
/// <param name="AccessEndDate">The last day the employee keeps access: today or later.</param>
public sealed record ReleaseEmployeeCommand(Guid Id, LocalDate AccessEndDate) : ICommand;

/// <summary>Requires the employee to release.</summary>
public sealed class ReleaseEmployeeCommandValidator : AbstractValidator<ReleaseEmployeeCommand>
{
    public ReleaseEmployeeCommandValidator()
    {
        RuleFor(c => c.Id)
            .NotEmpty();

        RuleFor(c => c.AccessEndDate)
            .NotEmpty().WithMessage("An access end date is required for an employee no people sync manages.");
    }
}

/// <summary>Releases a synced employee to Wayd's admins, as the current user.</summary>
public sealed class ReleaseEmployeeCommandHandler(
    IWaydDbContext waydDbContext,
    ISystemCalendar systemCalendar,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<ReleaseEmployeeCommandHandler> logger)
    : ICommandHandler<ReleaseEmployeeCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<ReleaseEmployeeCommandHandler> _logger = logger;

    public async Task<Result> Handle(ReleaseEmployeeCommand request, CancellationToken cancellationToken)
    {
        var employee = await _waydDbContext.Employees
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);
        if (employee is null)
            return Result.Failure("Employee not found.");

        var result = employee.Release(
            request.AccessEndDate,
            await _systemCalendar.Today(cancellationToken),
            EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()),
            _dateTimeProvider.Now);
        if (result.IsFailure)
        {
            _logger.LogWarning("Unable to release employee {EmployeeId}: {Error}", request.Id, result.Error);
            return result;
        }

        await _waydDbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
