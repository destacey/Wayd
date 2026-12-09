using Wayd.Common.Application.Persistence;
using Wayd.Common.Application.Validators;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Models;

namespace Wayd.Common.Application.Employees.Commands;

public sealed record CreateEmployeeCommand : ICommand<ObjectIdAndKey>
{
    public CreateEmployeeCommand(PersonName name, string employeeNumber, Instant? hireDate, EmailAddress email, string? jobTitle, string? department, string? officeLocation, Guid? managerId, string? employeeType, LocalDate? accessEndDate)
    {
        Name = name;
        EmployeeNumber = employeeNumber;
        HireDate = hireDate;
        Email = email;
        JobTitle = jobTitle;
        Department = department;
        OfficeLocation = officeLocation;
        ManagerId = managerId;
        EmployeeType = employeeType;
        AccessEndDate = accessEndDate;
    }

    /// <summary>The employee's name.</summary>
    public PersonName Name { get; }

    /// <summary>The employee number, unique across employees; at most 64 characters.</summary>
    public string EmployeeNumber { get; }

    /// <summary>When the employee was hired, or null when unknown.</summary>
    public Instant? HireDate { get; }

    /// <summary>The employee's primary work email address.</summary>
    public EmailAddress Email { get; }

    /// <summary>The employee's job title, or null for none.</summary>
    public string? JobTitle { get; }

    /// <summary>The employee's department, or null for none.</summary>
    public string? Department { get; }

    /// <summary>The employee's office location, or null for none.</summary>
    public string? OfficeLocation { get; }

    /// <summary>The id of the employee's manager, who must exist; null for none.</summary>
    public Guid? ManagerId { get; }

    /// <summary>The working relationship, as the admin describes it: free text, such as Advisor or Contractor.</summary>
    public string? EmployeeType { get; }

    /// <summary>
    /// The last day the employee keeps access. Required: no people sync manages this employee, so nothing
    /// else will ever end its access.
    /// </summary>
    public LocalDate? AccessEndDate { get; }
}

public sealed class CreateEmployeeCommandValidator : CustomValidator<CreateEmployeeCommand>
{
    private readonly IWaydDbContext _waydDbContext;

    public CreateEmployeeCommandValidator(IWaydDbContext waydDbContext)
    {
        _waydDbContext = waydDbContext;

        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(e => e.Name)
            .NotNull()
            .SetValidator(new PersonNameValidator());

        // 64, not the column's 256: a people sync that later adopts the employee uses the number as its external id.
        RuleFor(e => e.EmployeeNumber)
            .NotEmpty()
            .MaximumLength(64)
            .MustAsync(BeUniqueEmployeeNumber).WithMessage("The EmployeeId already exists.");

        RuleFor(e => e.Email)
            .NotNull()
            .SetValidator(new EmailAddressValidator());

        RuleFor(e => e.JobTitle)
            .MaximumLength(256);

        RuleFor(e => e.Department)
            .MaximumLength(256);

        RuleFor(e => e.OfficeLocation)
            .MaximumLength(256);

        RuleFor(e => e.EmployeeType)
            .MaximumLength(128);

        RuleFor(e => e.AccessEndDate)
            .NotNull().WithMessage("An access end date is required for an employee no people sync manages.");
    }

    public async Task<bool> BeUniqueEmployeeNumber(string employeeNumber, CancellationToken cancellationToken)
    {
        return await _waydDbContext.Employees.AllAsync(x => x.EmployeeNumber != employeeNumber, cancellationToken);
    }
}

public sealed class CreateEmployeeCommandHandler : ICommandHandler<CreateEmployeeCommand, ObjectIdAndKey>
{
    private readonly IWaydDbContext _waydDbContext;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ISystemCalendar _systemCalendar;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<CreateEmployeeCommandHandler> _logger;

    public CreateEmployeeCommandHandler(IWaydDbContext waydDbContext, IDateTimeProvider dateTimeProvider, ISystemCalendar systemCalendar, ICurrentUser currentUser, ILogger<CreateEmployeeCommandHandler> logger)
    {
        _waydDbContext = waydDbContext;
        _dateTimeProvider = dateTimeProvider;
        _systemCalendar = systemCalendar;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<ObjectIdAndKey>> Handle(CreateEmployeeCommand request, CancellationToken cancellationToken)
    {
        // An end already past would have the employee deactivated by the next access check.
        if (request.AccessEndDate < await _systemCalendar.Today(cancellationToken))
            return Result.Failure<ObjectIdAndKey>("The access end date cannot be in the past.");

        if (request.ManagerId.HasValue
            && await _waydDbContext.Employees.AllAsync(e => e.Id != request.ManagerId.Value, cancellationToken))
        {
            _logger.LogWarning("Wayd Request: Unable to find manager {ManagerId} while creating employee {EmployeeNumber}", request.ManagerId.Value, request.EmployeeNumber);
            return Result.Failure<ObjectIdAndKey>("Manager not found.");
        }

        var employee = Employee.Create(
            request.Name,
            request.EmployeeNumber,
            request.HireDate,
            request.Email,
            request.JobTitle,
            request.Department,
            request.OfficeLocation,
            request.ManagerId,
            true,
            request.EmployeeType,
            EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()),
            _dateTimeProvider.Now,
            accessEndDate: request.AccessEndDate
            );

        await _waydDbContext.Employees.AddAsync(employee, cancellationToken);

        await _waydDbContext.SaveChangesAsync(cancellationToken);

        return new ObjectIdAndKey(employee.Id, employee.Key);
    }
}
