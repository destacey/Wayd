using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels;

/// <summary>
/// Saves a change to a scoring model or one of its versions, answering a collision with another change made from the
/// same reading as <see cref="Conflict"/> rather than letting either overwrite the other.
/// </summary>
/// <remarks>
/// A collision is a stale <c>Revision</c> on the family or the version, or a unique index another save just claimed:
/// two drafts of one family, two current versions, or two criteria with one token.
/// </remarks>
public static class ScoringModelSaves
{
    /// <summary>The error a collision answers with; the API maps it to 409.</summary>
    public const string Conflict = "Someone else changed this scoring model at the same moment. Reload it and try again.";

    /// <summary>Whether a failure is <see cref="Conflict"/>.</summary>
    public static bool IsConflict(string? error) => error == Conflict;

    /// <summary>
    /// Saves, reporting a collision as <see cref="Conflict"/>. Any other failed save is thrown.
    /// </summary>
    public static async Task<Result> Save(IWaydDbContext dbContext, CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || DbUpdateErrors.IsUniqueViolation(ex))
        {
            return Result.Failure(Conflict);
        }
    }
}
