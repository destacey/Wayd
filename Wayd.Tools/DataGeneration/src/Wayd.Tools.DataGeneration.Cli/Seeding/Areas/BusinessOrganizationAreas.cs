using Wayd.Tools.DataGeneration.Cli.Csv;
using Wayd.Tools.DataGeneration.Cli.Generation;

namespace Wayd.Tools.DataGeneration.Cli.Seeding.Areas;

/// <summary>The stable names the business organization areas are known by, so dependencies read as references.</summary>
public static class BusinessOrganizationArea
{
    public const string FeatureFlag = "business-organizations.feature-flag";
    public const string OrganizationTypes = "business-organizations.organization-types";
    public const string Organizations = "business-organizations.organizations";

    /// <summary>The feature flag every business organization endpoint is gated on.</summary>
    public const string FeatureFlagName = "business-organizations";
}

/// <summary>
/// Switches business organizations on. Their endpoints answer 404 while the flag is off, and the flag is seeded off.
/// </summary>
public sealed class BusinessOrganizationFeatureFlagArea() : SeedArea(BusinessOrganizationArea.FeatureFlag)
{
    public override bool ShouldRun(SeedContext context) => context.Org.BusinessOrganizations.Count > 0;

    public override async Task Run(SeedContext context, CancellationToken cancellationToken)
    {
        var enabled = await context.Client.EnsureFeatureFlagEnabled(BusinessOrganizationArea.FeatureFlagName, cancellationToken);

        context.Log(enabled
            ? $"Enabled the '{BusinessOrganizationArea.FeatureFlagName}' feature flag."
            : $"The '{BusinessOrganizationArea.FeatureFlagName}' feature flag is already enabled.");
    }
}

/// <summary>
/// Creates the organization types the tree names. Types are settings rather than an import, and the import creates none of
/// them: it rejects a type it cannot find.
/// </summary>
public sealed class BusinessOrganizationTypesArea() : SeedArea(
    BusinessOrganizationArea.OrganizationTypes, BusinessOrganizationArea.FeatureFlag)
{
    public override bool ShouldRun(SeedContext context) => context.Org.BusinessOrganizations.Count > 0;

    public override async Task Run(SeedContext context, CancellationToken cancellationToken)
    {
        context.Log($"Ensuring {BusinessOrganizationGenerator.OrganizationTypes.Count} business organization types exist...");

        await context.Client.EnsureBusinessOrganizationTypes(BusinessOrganizationGenerator.OrganizationTypes, cancellationToken);
    }
}

/// <summary>Loads the tree in one file, beneath the top that the application creates when it first starts.</summary>
public sealed class BusinessOrganizationsArea() : SeedArea(
    BusinessOrganizationArea.Organizations, BusinessOrganizationArea.OrganizationTypes)
{
    public override bool ShouldRun(SeedContext context) => context.Org.BusinessOrganizations.Count > 0;

    public override async Task Run(SeedContext context, CancellationToken cancellationToken)
    {
        context.Log($"Importing {context.Org.BusinessOrganizations.Count} business organizations...");

        var run = await context.Client.ImportBusinessOrganizations(CsvFile.ToBytes(context.Org.BusinessOrganizations), cancellationToken);
        context.Publish(Name, run.CreatedIdsByImportId);
    }
}
