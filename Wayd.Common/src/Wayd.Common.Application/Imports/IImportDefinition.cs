using CSharpFunctionalExtensions;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Enums.Imports;
using Wayd.Common.Domain.Imports;

namespace Wayd.Common.Application.Imports;

/// <summary>
/// Everything the runner, the endpoint and the Settings page need to know about one kind of import.
/// </summary>
/// <remarks>
/// Declared per import type because the values genuinely differ: a strategic-theme row is trivial while a
/// project row resolves several references, so no one global chunk size suits them all.
/// </remarks>
public interface IImportDefinition
{
    /// <summary>Stable key stored on <see cref="ImportProcess.ImportType"/>. Do not rename once shipped.</summary>
    string Key { get; }

    /// <summary>Shown wherever a person sees the import listed.</summary>
    string DisplayName { get; }

    /// <summary>
    /// Whether a bad row keeps the rest of the file out. Per import type, not global: the team-hierarchy
    /// import is all-or-nothing on purpose, because half an imported hierarchy is worse than none.
    /// </summary>
    ImportAtomicity Atomicity { get; }

    /// <summary>
    /// What one group of a <see cref="ImportAtomicity.PerGroup"/> import is, in the singular — "product" —
    /// for the message a row gets when it is kept out because another row in its group was rejected. Null
    /// for any other import.
    /// </summary>
    string? GroupNoun { get; }

    /// <summary>
    /// The group each stored row belongs to, in the order given, for a <see cref="ImportAtomicity.PerGroup"/>
    /// import. Nulls for any other import. Read from the whole file once, at submission, and kept on the row.
    /// </summary>
    /// <param name="rows">Each row's import id — after the positional fallback — and its payload.</param>
    IReadOnlyList<string?> GroupKeysOf(IReadOnlyList<(string ImportId, string Payload)> rows);

    /// <summary>Above this many rows the submission is rejected outright, before anything is persisted.</summary>
    int MaxRows { get; }

    /// <summary>
    /// The same bound for a preflight. A preflight saves the passes a later pass reads back inside one
    /// transaction that is rolled back at the end, so a chunked import cannot release its locks chunk by
    /// chunk the way a real run does, and the file size is the lock time.
    /// </summary>
    int PreflightMaxRows { get; }

    /// <summary>How many rows a chunked pass takes at a time.</summary>
    int ChunkSize { get; }

    /// <summary>
    /// The permission that gates submitting this import — and therefore seeing its history. The mapping is
    /// not uniform (the team-members import is gated on managing memberships rather than on an Import
    /// action), so it is declared here rather than reflected off a controller attribute.
    /// </summary>
    string PermissionAction { get; }
    string PermissionResource { get; }

    /// <summary>
    /// Whether the area this import writes to is switched on. Off, the import cannot be submitted, resumed,
    /// retried or applied; its past runs stay readable.
    /// </summary>
    Task<bool> IsEnabled(CancellationToken cancellationToken);

    /// <summary>
    /// Opens the unit of work a chunk's checks and save must share, for an import whose rules hold only while nothing
    /// else changes what they read. Null for an import that needs none; the runner then saves the chunk on its own.
    /// </summary>
    /// <remarks>
    /// Not called for a preflight, which is already inside a transaction and applies nothing.
    /// </remarks>
    Task<IUnitOfWork?> BeginExclusiveChange(CancellationToken cancellationToken);

    /// <summary>
    /// Runs one pass over one set of rows and reports what happened to each. Non-generic so the runner can
    /// drive any definition; the row type is the definition's own business.
    /// </summary>
    /// <remarks>
    /// A failed <see cref="Result"/> means the pass itself could not run — the whole attempt stops. Rows
    /// rejected individually come back in <see cref="ImportPassResult"/> and do not stop the run.
    /// </remarks>
    Task<Result<ImportPassResult>> ExecutePass(
        Guid importProcessId,
        int passIndex,
        IReadOnlyList<ImportProcessRow> rows,
        bool isFinalChunk,
        CancellationToken cancellationToken);

    /// <summary>The ordered passes. Index into this is what <c>ExecutePass</c> takes.</summary>
    IReadOnlyList<ImportPassDescriptor> Passes { get; }

    /// <summary>
    /// Serializes a parsed row for storage at submission. Non-generic so an endpoint can store rows without
    /// knowing the definition's row type; the runtime type must be the one the definition declares.
    /// </summary>
    string SerializeRow(object row);

    /// <summary>
    /// Says where to see each record this import's rows created, keyed by the id a row recorded. An id
    /// whose record no longer exists, or which the caller may not see, is left out. Every run of an import is readable by
    /// whoever may submit it, so an import of records that can be private has to apply their read rule here.
    /// </summary>
    /// <param name="createdEntityIds">Ids from <see cref="ImportProcessRow.CreatedEntityId"/>, one page of rows at most.</param>
    Task<IReadOnlyDictionary<Guid, ImportRecordLink>> DescribeCreatedRecords(
        IReadOnlyCollection<Guid> createdEntityIds,
        CancellationToken cancellationToken);
}

/// <summary>The runner's view of a pass: what it is called and whether it may be chunked.</summary>
public sealed record ImportPassDescriptor(string Name, ImportPassScope Scope);

/// <summary>
/// What one pass did to the rows it was given.
/// </summary>
/// <remarks>
/// The runner, not the pass, decides row state: a rejected row is marked failed at once so later passes
/// skip it, but a row is only marked succeeded after the <em>final</em> pass — an employee created by pass
/// one is not finished until the manager and deactivation passes have had their turn.
/// </remarks>
public sealed record ImportPassResult(IReadOnlyList<ImportRowResult> Rows);

public sealed record ImportRowResult(string ImportId, bool Failed, string? Error, Guid? CreatedEntityId, string? Warning);
