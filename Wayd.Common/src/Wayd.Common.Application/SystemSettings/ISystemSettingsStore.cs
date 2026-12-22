using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.SystemSettings;

/// <summary>
/// Reads and saves system settings sections. Reads are cached; a save clears its section's cache entry.
/// </summary>
public interface ISystemSettingsStore
{
    /// <inheritdoc cref="ISettings{TSection}.Get"/>
    Task<TSection> Get<TSection>(CancellationToken cancellationToken)
        where TSection : class, ISettingsSection<TSection>, new();

    /// <summary>
    /// Replaces the section's values after validating them with the section's validator. Saving the values
    /// already in effect changes nothing and succeeds. Fails when another save of the section got in first.
    /// </summary>
    Task<Result> Save<TSection>(TSection values, EventActor actor, CancellationToken cancellationToken)
        where TSection : class, ISettingsSection<TSection>, new();

    /// <summary>
    /// Applies <paramref name="change"/> to the values stored now, not to a cached read, then validates and saves the
    /// result as <see cref="Save{TSection}"/> does. For a command that changes part of a section: building on a
    /// cached read would put back what another API instance saved since.
    /// </summary>
    /// <param name="change">Returns the section's new values from its current ones.</param>
    /// <param name="actor">Who made the change, recorded in the Activity log.</param>
    /// <param name="cancellationToken">Cancels the read and the save.</param>
    Task<Result> Update<TSection>(Func<TSection, TSection> change, EventActor actor, CancellationToken cancellationToken)
        where TSection : class, ISettingsSection<TSection>, new();
}
