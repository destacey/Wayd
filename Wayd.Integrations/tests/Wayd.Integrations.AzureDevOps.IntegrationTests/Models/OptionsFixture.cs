using Microsoft.Extensions.Configuration;

namespace Wayd.Integrations.AzureDevOps.IntegrationTests.Models;

public class OptionsFixture : IDisposable
{
    public OptionsFixture()
    {
        var configuration = ConfigurationHelper.GetConfiguration();

        // Live tests: the OrganizationUrl and PersonalAccessToken come from a developer's appsettings.json or
        // user secrets, absent in CI, where the test classes skip. Build the options only when both are present:
        // a throw here would fail the whole collection before any test could skip.
        var section = configuration.GetSection(AzdoOrganizationOptions.SectionName);
        IsConfigured =
            !string.IsNullOrWhiteSpace(section[nameof(AzdoOrganizationOptions.OrganizationUrl)]) &&
            !string.IsNullOrWhiteSpace(section[nameof(AzdoOrganizationOptions.PersonalAccessToken)]);

        if (IsConfigured)
        {
            AzdoOrganizationOptions = new AzdoOrganizationOptions(configuration);
            ProcessServiceData = new ProcessServiceData(configuration);
        }
    }

    /// <summary>
    /// True when the Azure DevOps organization settings (URL + PAT) are configured, so the live integration
    /// tests can run. False in CI / unconfigured environments, where the tests skip.
    /// </summary>
    public bool IsConfigured { get; }

    public AzdoOrganizationOptions AzdoOrganizationOptions { get; } = null!;
    public ProcessServiceData ProcessServiceData { get; } = null!;

    void IDisposable.Dispose()
    {
        GC.SuppressFinalize(this);
    }
}
