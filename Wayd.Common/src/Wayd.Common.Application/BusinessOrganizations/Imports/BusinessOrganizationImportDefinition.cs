using System.Globalization;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Enums.Imports;
using Wayd.Common.Domain.FeatureManagement;

namespace Wayd.Common.Application.BusinessOrganizations.Imports;

/// <summary>
/// Creates business organizations, each with its first parent, so a company's tree can be built from one file whose
/// rows are in any order.
/// </summary>
/// <remarks>
/// Applies as one unit and sees the whole file at once: half a tree is worse than none, and a row's parent may be any
/// other row. It only creates; moving, correcting and ending an organization are done to it in the app.
/// </remarks>
public sealed class BusinessOrganizationImportDefinition(
    BusinessOrganizationCommandScope scope,
    IFeatureFlags featureFlags,
    ICurrentUser currentUser,
    IImportPayloadSerializer serializer) : ImportDefinition<ImportBusinessOrganizationDto>(serializer)
{
    public const string ImportKey = "business-organizations";

    private readonly BusinessOrganizationCommandScope _scope = scope;
    private readonly IFeatureFlags _featureFlags = featureFlags;
    private readonly ICurrentUser _currentUser = currentUser;

    public override string Key => ImportKey;
    public override string DisplayName => "Business Organizations";
    public override string PermissionAction => ApplicationAction.Manage;
    public override string PermissionResource => ApplicationResource.BusinessOrganizations;
    public override ImportAtomicity Atomicity => ImportAtomicity.Atomic;

    /// <summary>Each row is checked against the whole tree while it is locked, and the tree is only the top of the company.</summary>
    public override int MaxRows => 2_000;

    public override Task<bool> IsEnabled(CancellationToken cancellationToken) =>
        _featureFlags.IsEnabled(FeatureFlags.Names.BusinessOrganizations, cancellationToken);

    /// <summary>Takes the lock every change to the tree takes, so a move cannot land between the checks and the save.</summary>
    public override async Task<IUnitOfWork?> BeginExclusiveChange(CancellationToken cancellationToken) =>
        await _scope.DbContext.BeginBusinessOrganizationTreeChange(cancellationToken);

    protected override IReadOnlyList<ImportPass<ImportBusinessOrganizationDto>> Steps =>
    [
        new("CreateOrganizations", ImportPassScope.WholeSet, CreateOrganizations),
    ];

    public override async Task<IReadOnlyDictionary<Guid, ImportRecordLink>> DescribeCreatedRecords(
        IReadOnlyCollection<Guid> createdEntityIds,
        CancellationToken cancellationToken) =>
        await _scope.DbContext.BusinessOrganizations
            .AsNoTracking()
            .Where(o => createdEntityIds.Contains(o.Id))
            .Select(o => new { o.Id, o.Key, o.Name })
            .ToDictionaryAsync(
                o => o.Id,
                o => new ImportRecordLink(ImportRecordType.BusinessOrganization, o.Key.ToString(CultureInfo.InvariantCulture), o.Name),
                cancellationToken);

    /// <summary>
    /// Creates each organization once its parent is there, going over the file until no row is left waiting. A rejected
    /// row does not stop the others, so one run reports every row that needs fixing.
    /// </summary>
    private async Task<Result> CreateOrganizations(ImportPassContext<ImportBusinessOrganizationDto> context, CancellationToken cancellationToken)
    {
        var actor = EventActor.Import(_currentUser.GetUserId());
        var timestamp = _scope.Now;

        var tree = await _scope.LoadTree(ownerships: null, cancellationToken);
        if (tree.Organizations.FirstOrDefault(o => o.IsRoot) is not { } root)
            return Result.Failure("The business organization tree has no top yet. It is created when the application starts.");

        var organizations = tree.Organizations.ToDictionary(o => o.Code.Value, StringComparer.OrdinalIgnoreCase);
        var labels = await _scope.DbContext.BusinessOrganizationLevelLabels
            .AsNoTracking()
            .ToDictionaryAsync(l => l.Name, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var rowsByCode = new Dictionary<string, ImportRowItem<ImportBusinessOrganizationDto>>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in context.Rows)
        {
            if (organizations.ContainsKey(row.Data.Code))
                row.Failed($"A business organization already has the code '{row.Data.Code}'.");
            else if (!rowsByCode.TryAdd(row.Data.Code, row))
                row.Failed($"Another row in the file has the code '{row.Data.Code}'.");
            else if (row.Data.LevelLabel is { } name && !(labels.TryGetValue(name, out var label) && label.IsActive))
                row.Failed($"No active level label is named '{name}'.");
        }

        List<BusinessOrganization> created = [];
        List<ImportRowItem<ImportBusinessOrganizationDto>> waiting = [.. context.Accepted];
        int waitingBefore;
        do
        {
            waitingBefore = waiting.Count;
            List<ImportRowItem<ImportBusinessOrganizationDto>> stillWaiting = [];
            foreach (var row in waiting)
            {
                var data = row.Data;
                var parent = data.ParentCode is null ? root : organizations.GetValueOrDefault(data.ParentCode);
                if (parent is null)
                {
                    if (!rowsByCode.TryGetValue(data.ParentCode!, out var parentRow))
                        row.Failed($"No business organization has the parent code '{data.ParentCode}', in Wayd or in the file.");
                    else if (parentRow.IsFailed)
                        row.Failed($"The row of its parent '{data.ParentCode}' was rejected.");
                    else
                        stillWaiting.Add(row);
                    continue;
                }

                var organization = BusinessOrganization.Create(
                    tree, data.Name, new BusinessOrganizationCode(data.Code), data.Description,
                    data.LevelLabel is { } label ? labels[label].Id : null,
                    parent.Id, data.StartsOn, data.EndsOn, actor, timestamp);
                if (organization.IsFailure)
                {
                    row.Failed(organization.Error);
                    continue;
                }

                organizations[data.Code] = organization.Value;
                created.Add(organization.Value);
                row.Created(organization.Value.Id);
            }

            waiting = stillWaiting;
        }
        while (waiting.Count > 0 && waiting.Count < waitingBefore);

        foreach (var row in waiting)
            row.Failed("Its parents lead back to itself, or to rows that do, so it never reaches the top of the tree.");

        if (context.Rows.All(r => !r.IsFailed))
            _scope.DbContext.BusinessOrganizations.AddRange(created);

        return Result.Success();
    }
}
