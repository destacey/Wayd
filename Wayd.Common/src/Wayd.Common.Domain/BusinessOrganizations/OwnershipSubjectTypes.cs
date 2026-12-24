using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;

namespace Wayd.Common.Domain.BusinessOrganizations;

/// <summary>
/// The kinds of record the running application lets a business organization own, contributed by whichever modules offer
/// them.
/// </summary>
/// <remarks>
/// A registry rather than an enum, as <c>KpiSubjectTypes</c> is, so the platform names no module's records. Register once
/// at startup. Idempotent for the same descriptor instance; conflicting registrations for one key throw rather than
/// taking the last writer.
/// </remarks>
public static class OwnershipSubjectTypes
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<string, OwnershipSubjectTypeDescriptor> Descriptors = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Registers a module's subject types. Safe to call more than once with the same descriptors.</summary>
    /// <exception cref="InvalidOperationException">
    /// A different descriptor is already registered under one of the keys.
    /// </exception>
    public static void Register(params OwnershipSubjectTypeDescriptor[] descriptors)
    {
        Guard.Against.Null(descriptors, nameof(descriptors));

        lock (Gate)
        {
            foreach (var descriptor in descriptors)
            {
                Guard.Against.Null(descriptor, nameof(descriptors));

                if (!Descriptors.TryAdd(descriptor.Key, descriptor) && !ReferenceEquals(Descriptors[descriptor.Key], descriptor))
                {
                    throw new InvalidOperationException(
                        $"A different ownership subject type is already registered as '{descriptor.Key}'. Keys are persisted on ownerships and must be unique across modules.");
                }
            }
        }
    }

    /// <summary>Resolves a registered subject type, ignoring case, or fails when the key is unknown.</summary>
    public static Result<OwnershipSubjectTypeDescriptor> Resolve(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return Result.Failure<OwnershipSubjectTypeDescriptor>("A subject type is required.");

        lock (Gate)
        {
            return Descriptors.TryGetValue(key.Trim(), out var descriptor)
                ? Result.Success(descriptor)
                : Result.Failure<OwnershipSubjectTypeDescriptor>($"Records of type '{key.Trim()}' cannot be owned by a business organization.");
        }
    }
}
