using Hangfire.Common;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Infrastructure.BackgroundJobs;

/// <summary>
/// Resolves the type names Hangfire stored with a job, including names of types that have since moved.
/// </summary>
/// <remarks>
/// Hangfire stores every job's method parameter types by name, so a recurring, scheduled or retrying job
/// saved before a type moved names a type that no longer exists, fails to load, and fails on every trigger
/// until someone deletes it by hand. Each moved type that a job method takes keeps its old name here for
/// as long as a stored job may still carry it.
/// </remarks>
internal static class JobTypeResolver
{
    /// <summary>
    /// Old stored names, in Hangfire's <c>"Namespace.Type, Assembly"</c> form, of types that have moved.
    /// </summary>
    private static readonly Dictionary<string, Type> MovedTypes = new(StringComparer.Ordinal)
    {
        ["Wayd.Common.Application.Enums.SyncType, Wayd.Common.Application"] = typeof(SyncType),
    };

    /// <summary>
    /// The type a stored name refers to: its current type when it has moved, otherwise whatever Hangfire's
    /// default resolver finds.
    /// </summary>
    public static Type Resolve(string typeName) =>
        MovedTypes.TryGetValue(typeName, out var type) ? type : TypeHelper.DefaultTypeResolver(typeName);
}
