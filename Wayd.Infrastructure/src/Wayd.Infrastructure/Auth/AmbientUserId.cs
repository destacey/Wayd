namespace Wayd.Infrastructure.Auth;

/// <summary>
/// Per-scope holder for the acting user id used when there is no HTTP user (background jobs, Wolverine
/// handlers). Scoped, so every service resolved in the same DI scope — <see cref="CurrentUser"/> and the
/// handler's <c>WaydDbContext</c> — shares one instance.
/// </summary>
/// <remarks>
/// Why scoped (not AsyncLocal): the identity is set and read within a single DI scope on each side of a
/// dispatch. On the sending side the Hangfire activator seeds it and the dispatcher reads it to stamp the
/// message header — same scope. On the handling side Wolverine's identity middleware seeds it from the
/// header and the handler's DbContext reads it — Wolverine runs the middleware and handler in one scope, so
/// a scoped field is seen by both. The header carries the id across the two scopes; nothing flows through
/// the async context, so an <c>AsyncLocal</c> is unnecessary and, under Wolverine's service-location
/// codegen, unreliable.
/// </remarks>
public sealed class AmbientUserId
{
    private string? _userId;

    /// <summary>The acting user id seeded for this scope, or null when none was.</summary>
    public string? Value => _userId;

    /// <summary>
    /// Seeds the user id for this scope. Ignores an empty id and is idempotent for the same value; throws
    /// on an attempt to change an already-set id, which only in-scope initialization may set.
    /// </summary>
    public void Set(string userId)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return;
        }

        if (!string.IsNullOrEmpty(_userId))
        {
            if (string.Equals(_userId, userId, StringComparison.Ordinal))
            {
                return;
            }

            throw new InvalidOperationException("The ambient user id is already set for this scope and cannot be changed.");
        }

        _userId = userId;
    }
}
