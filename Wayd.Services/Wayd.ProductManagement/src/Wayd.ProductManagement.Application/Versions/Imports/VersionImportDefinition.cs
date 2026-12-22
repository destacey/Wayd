using System.Globalization;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NodaTime;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Enums.Imports;
using Wayd.Common.Domain.Enums.ProductManagement;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.ModuleManagement;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.ProductManagement.Application.Versions.Dtos;
using Wayd.ProductManagement.Domain;

// The delivery artifact record, not System.Version.
using Version = Wayd.ProductManagement.Domain.Models.Version;

namespace Wayd.ProductManagement.Application.Versions.Imports;

/// <summary>
/// Imports versions, each planned against its product and then walked to the state its dates describe by
/// replaying the real lifecycle transitions.
/// </summary>
/// <remarks>
/// There is no status column. A version's status follows from what happened to it: a row with no dates is
/// planned, a cut moment makes it ready, and a released moment makes it released. Replaying the transitions
/// rather than assigning a status is what gives an imported version the same status history a hand-entered
/// one would have.
/// <para>
/// Unlike a PPM program, a version needs no finalize pass. Nothing about a released version has to exist
/// first — <c>Version.MarkReleased</c> has no precondition that the version was ever cut, which the domain
/// documents as the case historical import depends on.
/// </para>
/// <para>
/// Per group, keyed on the product: the file's history for a product lands whole or not at all, never with a
/// gap where one version was refused. No version row reads another — a number is unique per product, checked
/// across the file at submission and against the database here — so the pass carries on past a rejection
/// and reports every refused version in the product, not only the first.
/// </para>
/// </remarks>
public sealed class VersionImportDefinition(
    IProductManagementDbContext productManagementDbContext,
    IStatusResolver statusResolver,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    IFeatureFlags featureFlags,
    ILogger<VersionImportDefinition> logger,
    IImportPayloadSerializer serializer) : ImportDefinition<ImportVersionDto>(serializer)
{
    public const string ImportKey = "product-management.versions";

    private readonly IProductManagementDbContext _productManagementDbContext = productManagementDbContext;
    private readonly IStatusResolver _statusResolver = statusResolver;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly IFeatureFlags _featureFlags = featureFlags;
    private readonly ILogger<VersionImportDefinition> _logger = logger;

    public override string Key => ImportKey;

    /// <inheritdoc />
    public override async Task<IReadOnlyDictionary<Guid, ImportRecordLink>> DescribeCreatedRecords(
        IReadOnlyCollection<Guid> createdEntityIds,
        CancellationToken cancellationToken) =>
        await _productManagementDbContext.Versions
            .AsNoTracking()
            .Where(x => createdEntityIds.Contains(x.Id))
            .Select(x => new { x.Id, x.Key, Name = x.Number })
            .ToDictionaryAsync(
                x => x.Id,
                x => new ImportRecordLink(ImportRecordType.Version, x.Key.ToString(CultureInfo.InvariantCulture), x.Name),
                cancellationToken);
    public override string DisplayName => "Versions";
    public override string PermissionAction => ApplicationAction.Import;
    public override string PermissionResource => ApplicationResource.Delivery;

    public override ImportAtomicity Atomicity => ImportAtomicity.PerGroup;
    public override string? GroupNoun => "product";

    // Saving chunk by chunk makes a larger file possible, but a run at that size is not yet proven end to
    // end.
    public override int MaxRows => 10_000;

    // Formatted the one way a Guid formats by default, so two rows naming a product in different casing still
    // land in the same group.
    protected override string? GroupKey(ImportVersionDto row) => row.ProductId.ToString();

    /// <inheritdoc />
    public override Task<bool> IsEnabled(CancellationToken cancellationToken) =>
        _featureFlags.IsEnabled(Modules.Names.ProductManagement, cancellationToken);

    protected override IReadOnlyList<ImportPass<ImportVersionDto>> Steps =>
    [
        new("CreateVersions", ImportPassScope.Chunked, CreateVersions),
    ];

    private async Task<Result> CreateVersions(ImportPassContext<ImportVersionDto> context, CancellationToken cancellationToken)
    {
        var timestamp = _dateTimeProvider.Now;

        // One import run is one actor: the events say "the import", not "this person recorded every
        // shipment by hand", while still recording who set it running.
        var actor = EventActor.Import(_currentUser.GetUserId());

        var productsById = await ResolveProducts(context, cancellationToken);
        var takenKeys = await ResolveTakenKeys(context, cancellationToken);

        var statuses = await ResolveStatuses(cancellationToken);
        if (statuses.IsFailure)
            return Result.Failure(statuses.Error);

        foreach (var row in context.Accepted)
        {
            var data = row.Data;

            if (!productsById.TryGetValue(data.ProductId, out var product))
            {
                row.Failed($"No product was found with id '{data.ProductId}'.");
                continue;
            }

            // Checked here as well as by the aggregate so the message names the product rather than
            // surfacing as a generic refusal from Create.
            if (!product.IsReleasable)
            {
                row.Failed($"Versions cannot be cut against product '{product.Name}', whose type is not releasable.");
                continue;
            }

            // Unlike products — where a repeated name is ordinary — a product holding two versions with
            // the same number is a mistake, so re-running a file is refused rather than silently
            // duplicating shipments.
            var key = VersionKey(data.ProductId, data.Number);
            if (takenKeys.Contains(key))
            {
                row.Failed($"Product '{product.Name}' already has a version numbered '{data.Number}'.");
                continue;
            }

            var created = Version.Create(
                product.Id,
                Normalize(data.Number),
                data.Name,
                data.TargetDate,
                data.Sequence,
                product.IsReleasable,
                statuses.Value.Initial,
                product.Name,
                actor,
                timestamp);
            if (created.IsFailure)
            {
                row.Failed($"Could not plan version '{data.Number}' for product '{product.Name}': {created.Error}");
                continue;
            }

            var walked = Walk(created.Value, data, statuses.Value, product.Name, actor, timestamp);
            if (walked.IsFailure)
            {
                row.Failed(walked.Error);
                continue;
            }

            await _productManagementDbContext.Versions.AddAsync(created.Value, cancellationToken);

            // Taken within the file as well as against the database: rows are applied before anything is
            // saved, so a repeat would otherwise reach the save undetected.
            takenKeys.Add(key);
            row.Created(created.Value.Id);
        }

        return Result.Success();
    }

    /// <summary>
    /// Walks a freshly planned version to the state its dates describe, in the order the events actually
    /// happen.
    /// </summary>
    /// <remarks>
    /// Each step is the same domain method a person's click would reach, so the status history reads as
    /// though the version were recorded as it went rather than in one sitting. Notes are applied last:
    /// <c>UpdateDetails</c> is an edit rather than a lifecycle step, and a withdrawn or released version
    /// still accepts one.
    /// </remarks>
    private static Result Walk(
        Version version,
        ImportVersionDto data,
        VersionStatuses statuses,
        string productName,
        EventActor actor,
        Instant timestamp)
    {
        if (data.CutAt is not null)
        {
            var cut = version.Cut(data.CutAt.Value, statuses.Ready, productName, actor, timestamp);
            if (cut.IsFailure)
                return Result.Failure($"Could not cut version '{data.Number}' for product '{productName}': {cut.Error}");
        }

        if (data.ReleasedAt is not null)
        {
            var released = version.MarkReleased(data.ReleasedAt.Value, statuses.Released, productName, actor, timestamp);
            if (released.IsFailure)
                return Result.Failure($"Could not release version '{data.Number}' for product '{productName}': {released.Error}");
        }

        if (!string.IsNullOrWhiteSpace(data.Notes))
        {
            var notes = version.UpdateDetails(
                Normalize(data.Number), data.Name, data.Notes, data.Sequence, actor, timestamp);
            if (notes.IsFailure)
                return Result.Failure($"Could not set notes on version '{data.Number}' for product '{productName}': {notes.Error}");
        }

        return Result.Success();
    }

    /// <summary>Resolves the products the file names, with the releasability their type decides.</summary>
    private async Task<Dictionary<Guid, ResolvedProduct>> ResolveProducts(
        ImportPassContext<ImportVersionDto> context, CancellationToken cancellationToken)
    {
        var productIds = context.Rows.Select(r => r.Data.ProductId).Distinct().ToList();

        return await _productManagementDbContext.Products
            .Where(p => productIds.Contains(p.Id))
            .Join(
                _productManagementDbContext.ProductTypes,
                p => p.ProductTypeId,
                t => t.Id,
                (p, t) => new ResolvedProduct(p.Id, p.Name, t.IsReleasable))
            .ToDictionaryAsync(p => p.Id, p => p, cancellationToken);
    }

    /// <summary>The (product, number) pairs the file names that already exist.</summary>
    private async Task<HashSet<string>> ResolveTakenKeys(
        ImportPassContext<ImportVersionDto> context, CancellationToken cancellationToken)
    {
        var productIds = context.Rows.Select(r => r.Data.ProductId).Distinct().ToList();

        return (await _productManagementDbContext.Versions
                .Where(v => productIds.Contains(v.ProductId))
                .Select(v => new { v.ProductId, v.Number })
                .ToListAsync(cancellationToken))
            .Select(v => VersionKey(v.ProductId, v.Number))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Resolves the three statuses a version can reach during an import, once for the whole run.</summary>
    private async Task<Result<VersionStatuses>> ResolveStatuses(CancellationToken cancellationToken)
    {
        // Product Management assigns workflows organization-wide, so the scope is null.
        var initial = await _statusResolver.Initial(ProductWorkflowOwners.Version.Key, scopeId: null, cancellationToken);
        if (initial.IsFailure)
        {
            _logger.LogError("Unable to resolve the initial version status. Error message: {Error}", initial.Error);
            return Result.Failure<VersionStatuses>(initial.Error);
        }

        var ready = await _statusResolver.ForAlias(
            ProductWorkflowOwners.Version.Key, scopeId: null, (int)ProductStatusAlias.Ready, cancellationToken);
        if (ready.IsFailure)
        {
            _logger.LogError("Unable to resolve the ready version status. Error message: {Error}", ready.Error);
            return Result.Failure<VersionStatuses>(ready.Error);
        }

        var released = await _statusResolver.ForAlias(
            ProductWorkflowOwners.Version.Key, scopeId: null, (int)ProductStatusAlias.Released, cancellationToken);
        if (released.IsFailure)
        {
            _logger.LogError("Unable to resolve the released version status. Error message: {Error}", released.Error);
            return Result.Failure<VersionStatuses>(released.Error);
        }

        return Result.Success(new VersionStatuses(initial.Value, ready.Value, released.Value));
    }

    /// <summary>A product the file names, with what its type permits.</summary>
    private sealed record ResolvedProduct(Guid Id, string Name, bool IsReleasable);

    /// <summary>The statuses an imported version can pass through.</summary>
    private sealed record VersionStatuses(StatusRef Initial, StatusRef Ready, StatusRef Released);

    /// <summary>Identifies a version: the number alone is only unique within its product.</summary>
    private static string VersionKey(Guid productId, string number) => $"{productId} {Normalize(number)}";

    private static string Normalize(string value) => value.Trim();
}
