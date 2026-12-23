using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Application.ModuleManagement.Commands;

/// <summary>Turns a module on or off for the whole organization.</summary>
/// <param name="Name">The module's key.</param>
/// <param name="IsEnabled">Whether the module should be on.</param>
public sealed record SetModuleStateCommand(string Name, bool IsEnabled) : ICommand;

public sealed class SetModuleStateCommandValidator : CustomValidator<SetModuleStateCommand>
{
    public SetModuleStateCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty();
    }
}

/// <summary>
/// Handles <see cref="SetModuleStateCommand"/>: refuses a change <see cref="ModuleRequirements"/> forbids, naming
/// what is in the way, and records the change against the current user.
/// </summary>
public sealed class SetModuleStateCommandHandler(
    IFeatureManagementDbContext dbContext,
    IFeatureFlagCacheInvalidator cacheInvalidator,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<SetModuleStateCommandHandler> logger) : ICommandHandler<SetModuleStateCommand>
{
    private readonly IFeatureManagementDbContext _dbContext = dbContext;
    private readonly IFeatureFlagCacheInvalidator _cacheInvalidator = cacheInvalidator;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<SetModuleStateCommandHandler> _logger = logger;

    public async Task<Result> Handle(SetModuleStateCommand request, CancellationToken cancellationToken)
    {
        var module = Modules.Find(request.Name);
        if (module is null)
            return Result.Failure($"No module is named '{request.Name}'.");

        // Two changes checked at once could each pass and together leave a module on without one it requires.
        await using var unitOfWork = await _dbContext.BeginModuleSwitchChange(cancellationToken);

        var switches = await _dbContext.ModuleSwitches.ToListAsync(cancellationToken);
        var enabled = switches.Where(s => s.IsEnabled).Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var allowed = request.IsEnabled
            ? ModuleRequirements.CanTurnOn(module, enabled)
            : ModuleRequirements.CanTurnOff(module, enabled);
        if (allowed.IsFailure)
            return allowed;

        var actor = EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId());
        var timestamp = _dateTimeProvider.Now;

        var moduleSwitch = switches.FirstOrDefault(s => string.Equals(s.Name, module.Name, StringComparison.OrdinalIgnoreCase));
        bool changed;
        if (moduleSwitch is null)
        {
            _dbContext.ModuleSwitches.Add(ModuleSwitch.Seed(module, request.IsEnabled, actor, timestamp));
            changed = true;
        }
        else
        {
            changed = request.IsEnabled
                ? moduleSwitch.TurnOn(actor, timestamp)
                : moduleSwitch.TurnOff(actor, timestamp);
        }

        if (!changed)
            return Result.Success();

        await _dbContext.SaveChangesAsync(cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);
        _cacheInvalidator.InvalidateCache();

        _logger.LogInformation("Module {ModuleName} turned {State}.", module.Name, request.IsEnabled ? "on" : "off");

        return Result.Success();
    }
}
