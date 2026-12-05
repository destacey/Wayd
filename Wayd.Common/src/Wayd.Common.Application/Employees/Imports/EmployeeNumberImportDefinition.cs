using System.Globalization;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums.Imports;
using Wayd.Common.Models;

namespace Wayd.Common.Application.Employees.Imports;

/// <summary>
/// Changes the numbers of employees already in Wayd, so a people source that matches by number finds them.
/// </summary>
/// <remarks>
/// The file lists changes, not employees: anyone not in it is untouched. It applies whole or not at all, and the
/// one pass sees every row, because what makes a row wrong is often another row: two rows for one employee, or
/// two rows giving the same new number.
/// <para>
/// A new number another employee holds is refused even when the same file renumbers that employee. Employee
/// numbers are unique in the database, so a swap or a chain would depend on the order the updates reach it.
/// </para>
/// <para>
/// Numbers are compared case-insensitively, as the database and the people sync compare them; a row that only
/// changes a number's casing applies.
/// </para>
/// </remarks>
public sealed class EmployeeNumberImportDefinition(
    IWaydDbContext waydDbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUser currentUser,
    IImportPayloadSerializer serializer) : ImportDefinition<ImportEmployeeNumberChangeDto>(serializer)
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ICurrentUser _currentUser = currentUser;

    public const string ImportKey = "employee-numbers";

    public override string Key => ImportKey;
    public override string DisplayName => "Employee Numbers";
    public override string PermissionAction => ApplicationAction.Import;
    public override string PermissionResource => ApplicationResource.Employees;

    public override ImportAtomicity Atomicity => ImportAtomicity.Atomic;

    // An atomic import cannot be split, so the row cap is what actually bounds one run.
    public override int MaxRows => 10_000;

    protected override IReadOnlyList<ImportPass<ImportEmployeeNumberChangeDto>> Steps =>
    [
        new("ChangeEmployeeNumbers", ImportPassScope.WholeSet, ChangeEmployeeNumbers),
    ];

    /// <inheritdoc />
    /// <remarks>Each row changes an employee, so the employee is what it links to.</remarks>
    public override async Task<IReadOnlyDictionary<Guid, ImportRecordLink>> DescribeCreatedRecords(
        IReadOnlyCollection<Guid> createdEntityIds,
        CancellationToken cancellationToken) =>
        await _waydDbContext.Employees
            .AsNoTracking()
            .Where(x => createdEntityIds.Contains(x.Id))
            .Select(x => new { x.Id, x.Key, x.Name })
            .ToDictionaryAsync(
                x => x.Id,
                x => new ImportRecordLink(ImportRecordType.Employee, x.Key.ToString(CultureInfo.InvariantCulture), x.Name.DisplayName),
                cancellationToken);

    private async Task<Result> ChangeEmployeeNumbers(ImportPassContext<ImportEmployeeNumberChangeDto> context, CancellationToken cancellationToken)
    {
        var lookup = await Load(context.Rows, cancellationToken);

        // Every row is checked before any changes, so each failing row is reported, not only the first.
        var targets = new Dictionary<ImportRowItem<ImportEmployeeNumberChangeDto>, Employee>();
        foreach (var row in context.Rows)
        {
            var target = Resolve(row, lookup);
            if (target is not null)
                targets[row] = target;
        }

        foreach (var group in targets.GroupBy(t => t.Value.Id).Where(g => g.Count() > 1))
        {
            foreach (var (row, _) in group)
                row.Failed("Another row in the file changes the same employee's number.");
        }

        foreach (var group in targets.Keys
            .Where(r => !r.IsFailed)
            .GroupBy(r => r.Data.NewEmployeeNumber.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1))
        {
            foreach (var row in group)
                row.Failed("Another row in the file gives the same NewEmployeeNumber.");
        }

        foreach (var (row, employee) in targets.Where(t => !t.Key.IsFailed))
        {
            var newNumber = row.Data.NewEmployeeNumber.Trim();

            if (lookup.HoldersByNumber.TryGetValue(newNumber, out var holderId) && holderId != employee.Id)
            {
                row.Failed("Another employee already has the NewEmployeeNumber.");
                continue;
            }

            if (lookup.BlockedNumbers.Contains(newNumber))
                row.Failed("The NewEmployeeNumber is blocked: it belonged to a record removed as invalid.");
        }

        if (context.Rows.Any(r => r.IsFailed))
            return Result.Success();

        var actor = EventActor.Import(_currentUser.GetUserId());
        var timestamp = _dateTimeProvider.Now;

        foreach (var (row, employee) in targets)
        {
            var previous = employee.EmployeeNumber;

            var changed = employee.ChangeEmployeeNumber(row.Data.NewEmployeeNumber, actor, timestamp);
            if (changed.IsFailure)
            {
                row.Failed(changed.Error);
                continue;
            }

            if (string.Equals(previous, employee.EmployeeNumber, StringComparison.Ordinal))
                row.Warned("The employee already has the NewEmployeeNumber; nothing changed.");

            row.Created(employee.Id);
        }

        return Result.Success();
    }

    /// <summary>
    /// Finds the employee a row names, or rejects the row. A row giving both a number and an email must name one
    /// employee with them.
    /// </summary>
    private static Employee? Resolve(ImportRowItem<ImportEmployeeNumberChangeDto> row, Lookup lookup)
    {
        Employee? byNumber = null;
        if (!string.IsNullOrWhiteSpace(row.Data.CurrentEmployeeNumber)
            && !lookup.EmployeesByNumber.TryGetValue(row.Data.CurrentEmployeeNumber.Trim(), out byNumber))
        {
            row.Failed("No employee has the CurrentEmployeeNumber.");
            return null;
        }

        Employee? byEmail = null;
        if (row.Data.Email is { } email && !lookup.EmployeesByEmail.TryGetValue(email.Value, out byEmail))
        {
            row.Failed("No employee has the Email.");
            return null;
        }

        if (byNumber is not null && byEmail is not null && byNumber.Id != byEmail.Id)
        {
            row.Failed("The CurrentEmployeeNumber and the Email belong to different employees.");
            return null;
        }

        return byNumber ?? byEmail;
    }

    /// <summary>Loads every employee and number the rows refer to, once.</summary>
    private async Task<Lookup> Load(IReadOnlyList<ImportRowItem<ImportEmployeeNumberChangeDto>> rows, CancellationToken cancellationToken)
    {
        var currentNumbers = rows
            .Select(r => r.Data.CurrentEmployeeNumber?.Trim())
            .OfType<string>()
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Compared as EmailAddress instances: Email is a converted value object, so a member of it does not
        // translate to SQL.
        var addresses = rows
            .Select(r => r.Data.Email)
            .OfType<EmailAddress>()
            .DistinctBy(e => e.Value, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var newNumbers = rows
            .Select(r => r.Data.NewEmployeeNumber.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Tracked: these are the employees the import changes.
        var byNumber = await _waydDbContext.Employees
            .Where(e => currentNumbers.Contains(e.EmployeeNumber))
            .ToListAsync(cancellationToken);

        // Any work address the employee is known by. Each address belongs to one employee, as the email
        // table's unique index guarantees, so a match is never ambiguous.
        var byEmail = addresses.Count == 0
            ? []
            : await _waydDbContext.Employees
                .Include(e => e.Emails)
                .Where(e => e.Emails.Any(x => addresses.Contains(x.Email)))
                .ToListAsync(cancellationToken);

        var holders = await _waydDbContext.Employees
            .Where(e => newNumbers.Contains(e.EmployeeNumber))
            .Select(e => new { e.Id, e.EmployeeNumber })
            .ToListAsync(cancellationToken);

        var blocked = await _waydDbContext.ExternalEmployeeBlacklistItems
            .Where(b => newNumbers.Contains(b.ObjectId))
            .Select(b => b.ObjectId)
            .ToListAsync(cancellationToken);

        var employeesByEmail = new Dictionary<string, Employee>(StringComparer.OrdinalIgnoreCase);
        foreach (var employee in byEmail)
        {
            foreach (var address in employee.Emails)
                employeesByEmail.TryAdd(address.Email.Value, employee);
        }

        return new Lookup(
            byNumber.ToDictionary(e => e.EmployeeNumber, StringComparer.OrdinalIgnoreCase),
            employeesByEmail,
            holders.ToDictionary(h => h.EmployeeNumber, h => h.Id, StringComparer.OrdinalIgnoreCase),
            blocked.ToHashSet(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>What the rows refer to, keyed case-insensitively.</summary>
    private sealed record Lookup(
        Dictionary<string, Employee> EmployeesByNumber,
        Dictionary<string, Employee> EmployeesByEmail,
        Dictionary<string, Guid> HoldersByNumber,
        HashSet<string> BlockedNumbers);
}
