using CSharpFunctionalExtensions;

namespace Wayd.Common.Domain.ModuleManagement;

/// <summary>
/// Decides whether a module may change state, from what the modules declare they require. Every change to a
/// module's state passes through here, so the Modules page, the API and first-run setup refuse the same things.
/// </summary>
/// <remarks>
/// Each method reads the modules from <see cref="Modules.All"/> unless given <c>declared</c>, which exists so the
/// rules can be checked against modules the code does not yet declare.
/// </remarks>
public static class ModuleRequirements
{
    /// <summary>
    /// Whether <paramref name="module"/> may be turned on while the modules in <paramref name="enabled"/> are on;
    /// a failure names each required module that is off.
    /// </summary>
    public static Result CanTurnOn(ModuleDefinition module, IReadOnlySet<string> enabled, IReadOnlyList<ModuleDefinition>? declared = null)
    {
        declared ??= Modules.All;
        var missing = module.RequiredModules
            .Where(r => !enabled.Contains(r))
            .Select(r => Find(declared, r)?.DisplayName ?? r)
            .ToList();

        return missing.Count == 0
            ? Result.Success()
            : Result.Failure($"{module.DisplayName} requires {Join(missing)}, which {(missing.Count == 1 ? "is" : "are")} off. Turn {(missing.Count == 1 ? "it" : "them")} on first.");
    }

    /// <summary>
    /// Whether <paramref name="module"/> may be turned off while the modules in <paramref name="enabled"/> are on;
    /// a failure names each module that is on and requires it.
    /// </summary>
    public static Result CanTurnOff(ModuleDefinition module, IReadOnlySet<string> enabled, IReadOnlyList<ModuleDefinition>? declared = null)
    {
        var dependents = RequiredBy(module, declared)
            .Where(d => enabled.Contains(d.Name))
            .Select(d => d.DisplayName)
            .ToList();

        return dependents.Count == 0
            ? Result.Success()
            : Result.Failure($"{Join(dependents)} {(dependents.Count == 1 ? "requires" : "require")} {module.DisplayName}. Turn {(dependents.Count == 1 ? "it" : "them")} off first.");
    }

    /// <summary>
    /// Whether the modules in <paramref name="selection"/> could be on together, as first-run setup asks; a failure
    /// names each unknown key and each selected module missing something it requires.
    /// </summary>
    public static Result CanBeOnTogether(IReadOnlyCollection<string> selection, IReadOnlyList<ModuleDefinition>? declared = null)
    {
        declared ??= Modules.All;
        var unknown = selection.Where(n => Find(declared, n) is null).ToList();
        if (unknown.Count > 0)
            return Result.Failure($"No module is named {Join([.. unknown.Select(n => $"'{n}'")])}.");

        var enabled = selection.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var errors = selection
            .Select(n => CanTurnOn(Find(declared, n)!, enabled, declared))
            .Where(r => r.IsFailure)
            .Select(r => r.Error)
            .Distinct()
            .ToList();

        return errors.Count == 0 ? Result.Success() : Result.Failure(string.Join(" ", errors));
    }

    /// <summary>The modules that declare <paramref name="module"/> among those they require.</summary>
    public static IReadOnlyList<ModuleDefinition> RequiredBy(ModuleDefinition module, IReadOnlyList<ModuleDefinition>? declared = null) =>
        [.. (declared ?? Modules.All).Where(m => m.RequiredModules.Contains(module.Name, StringComparer.OrdinalIgnoreCase))];

    private static ModuleDefinition? Find(IReadOnlyList<ModuleDefinition> declared, string name) =>
        declared.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));

    private static string Join(IReadOnlyList<string> names) => names.Count switch
    {
        1 => names[0],
        2 => $"{names[0]} and {names[1]}",
        _ => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
    };
}
