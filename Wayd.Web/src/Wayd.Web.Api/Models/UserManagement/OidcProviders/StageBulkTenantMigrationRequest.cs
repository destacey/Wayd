using Wayd.Common.Application.Identity.Users;

namespace Wayd.Web.Api.Models.UserManagement.OidcProviders;

/// <summary>
/// The users of the provider named in the route to move from one tenant to another.
/// </summary>
public sealed record StageBulkTenantMigrationRequest(
    string SourceTenantId,
    string TargetTenantId,
    IReadOnlyList<string> UserIds);

public sealed class StageBulkTenantMigrationRequestValidator : CustomValidator<StageBulkTenantMigrationRequest>
{
    public StageBulkTenantMigrationRequestValidator()
    {
        // Mirrors StageBulkTenantMigrationCommandValidator: the controller calls IUserService directly, not
        // through the dispatcher, so these rules are what return field-level errors.
        // Stop: a null UserIds must fail NotEmpty before the count predicate dereferences it.
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.SourceTenantId)
            .NotEmpty()
            .Must(id => Guid.TryParse(id, out _))
                .WithMessage("Source tenant id must be a valid GUID.");

        RuleFor(r => r.TargetTenantId)
            .NotEmpty()
            .Must(id => Guid.TryParse(id, out _))
                .WithMessage("Target tenant id must be a valid GUID.");

        RuleFor(r => r)
            .Must(r => !string.Equals(r.SourceTenantId, r.TargetTenantId, StringComparison.OrdinalIgnoreCase))
                .WithMessage("Target tenant must differ from the source tenant.")
            .WithName(nameof(StageBulkTenantMigrationRequest.TargetTenantId));

        RuleFor(r => r.UserIds)
            .NotEmpty()
                .WithMessage("At least one user must be selected.")
            .Must(ids => ids.Count <= StageBulkTenantMigrationCommandValidator.MaxUserIds)
                .WithMessage($"At most {StageBulkTenantMigrationCommandValidator.MaxUserIds} users can be migrated in one action.");
    }
}
