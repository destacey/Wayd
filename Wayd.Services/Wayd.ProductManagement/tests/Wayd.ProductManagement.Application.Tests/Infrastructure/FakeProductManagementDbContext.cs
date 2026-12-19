using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.ProductManagement.Domain.Models;
using Wayd.Tests.Shared.Infrastructure;

// The delivery artifact record, not System.Version.
using Version = Wayd.ProductManagement.Domain.Models.Version;

namespace Wayd.ProductManagement.Application.Tests.Infrastructure;

/// <summary>
/// An in-memory <see cref="IProductManagementDbContext"/> so handler tests need no Moq setup per DbSet.
/// </summary>
public class FakeProductManagementDbContext : IProductManagementDbContext, IStatusWorkflowDbContext, IDisposable
{
    private readonly List<Product> _products = [];
    private readonly List<ProductType> _productTypes = [];
    private readonly List<ProductTagCategory> _productTagCategories = [];
    private readonly List<ProductTag> _productTags = [];
    private readonly List<ProductTagAssignment> _productTagAssignments = [];
    private readonly List<ProductDependency> _productDependencies = [];
    private readonly List<ProductTeam> _productTeams = [];
    private readonly List<ProductTeamLink> _productTeamLinks = [];
    private readonly List<Version> _versions = [];
    private readonly List<Release> _releases = [];
    private readonly List<ReleaseVersion> _releaseVersions = [];
    private readonly List<ReleasePackageInclusion> _releasePackageInclusions = [];
    private readonly List<ReleasePackage> _releasePackages = [];
    private readonly List<ReleasePackageComponent> _releasePackageComponents = [];
    private readonly List<DeploymentEnvironment> _deploymentEnvironments = [];
    private readonly List<Deployment> _deployments = [];
    private readonly List<IncidentSeveritySet> _incidentSeveritySets = [];
    private readonly List<IncidentSeverityLevel> _incidentSeverityLevels = [];
    private readonly List<IncidentSeveritySetAssignment> _incidentSeveritySetAssignments = [];
    private readonly List<Incident> _incidents = [];
    private readonly List<IncidentTimelineNote> _incidentTimelineNotes = [];
    private readonly List<IncidentTimelineLinkEntry> _incidentTimelineLinkEntries = [];

    private readonly List<StatusWorkflow> _statusWorkflows = [];
    private readonly List<WorkflowAssignment> _workflowAssignments = [];
    private readonly List<StatusWorkflowScheme> _statusWorkflowSchemes = [];
    private readonly List<RecordType> _recordTypes = [];
    private readonly List<WorkflowAliasName> _workflowAliasNames = [];
    private readonly List<StatusTransition> _statusTransitions = [];

    private readonly List<Employee> _employees = [];
    private readonly List<ExternalEmployeeBlacklistItem> _externalEmployeeBlacklistItems = [];
    private readonly List<ExternalIdentityMapping> _externalIdentityMappings = [];
    private readonly List<OidcProvider> _oidcProviders = [];
    private readonly List<PersonalAccessToken> _personalAccessTokens = [];
    private readonly List<User> _waydUsers = [];
    private readonly List<ScoringModelFamily> _scoringModelFamilies = [];
    private readonly List<ScoringModel> _scoringModels = [];

    public DbSet<Product> Products => _products.AsDbSet();
    public DbSet<ProductType> ProductTypes => _productTypes.AsDbSet();
    public DbSet<ProductTagCategory> ProductTagCategories => _productTagCategories.AsDbSet();
    public DbSet<ProductTag> ProductTags => _productTags.AsDbSet();
    public DbSet<ProductTagAssignment> ProductTagAssignments => _productTagAssignments.AsDbSet();
    public DbSet<ProductDependency> ProductDependencies => _productDependencies.AsDbSet();
    public DbSet<ProductTeam> ProductTeams => _productTeams.AsDbSet();
    public DbSet<ProductTeamLink> ProductTeamLinks => _productTeamLinks.AsDbSet();
    public DbSet<Version> Versions => _versions.AsDbSet();
    public DbSet<Release> Releases => _releases.AsDbSet();
    public DbSet<ReleaseVersion> ReleaseVersions => _releaseVersions.AsDbSet();
    public DbSet<ReleasePackageInclusion> ReleasePackageInclusions => _releasePackageInclusions.AsDbSet();
    public DbSet<ReleasePackage> ReleasePackages => _releasePackages.AsDbSet();
    public DbSet<ReleasePackageComponent> ReleasePackageComponents => _releasePackageComponents.AsDbSet();
    public DbSet<DeploymentEnvironment> DeploymentEnvironments => _deploymentEnvironments.AsDbSet();
    public DbSet<Deployment> Deployments => _deployments.AsDbSet();
    public DbSet<IncidentSeveritySet> IncidentSeveritySets => _incidentSeveritySets.AsDbSet();
    public DbSet<IncidentSeverityLevel> IncidentSeverityLevels => _incidentSeverityLevels.AsDbSet();
    public DbSet<IncidentSeveritySetAssignment> IncidentSeveritySetAssignments =>
        _incidentSeveritySetAssignments.AsDbSet();
    /// <summary>
    /// The incidents with their employee, severity, product and release navigations set from this context's sets,
    /// as EF's relationship fix-up would. A query that forgets to include them therefore passes here; only a
    /// database test catches it.
    /// </summary>
    public DbSet<Incident> Incidents => WithNavigations(_incidents).AsDbSet();
    public DbSet<IncidentTimelineNote> IncidentTimelineNotes => _incidentTimelineNotes.AsDbSet();
    public DbSet<IncidentTimelineLinkEntry> IncidentTimelineLinkEntries =>
        _incidentTimelineLinkEntries.AsDbSet();

    public DbSet<StatusWorkflow> StatusWorkflows => _statusWorkflows.AsDbSet();
    public DbSet<WorkflowAssignment> WorkflowAssignments => _workflowAssignments.AsDbSet();
    public DbSet<StatusWorkflowScheme> StatusWorkflowSchemes => _statusWorkflowSchemes.AsDbSet();
    public DbSet<RecordType> RecordTypes => _recordTypes.AsDbSet();
    public DbSet<WorkflowAliasName> WorkflowAliasNames => _workflowAliasNames.AsDbSet();
    public DbSet<StatusTransition> StatusTransitions => _statusTransitions.AsDbSet();

    public DbSet<Employee> Employees => _employees.AsDbSet();
    public DbSet<ExternalEmployeeBlacklistItem> ExternalEmployeeBlacklistItems => _externalEmployeeBlacklistItems.AsDbSet();
    public DbSet<ExternalIdentityMapping> ExternalIdentityMappings => _externalIdentityMappings.AsDbSet();
    public DbSet<OidcProvider> OidcProviders => _oidcProviders.AsDbSet();
    public DbSet<PersonalAccessToken> PersonalAccessTokens => _personalAccessTokens.AsDbSet();
    public DbSet<User> WaydUsers => _waydUsers.AsDbSet();
    public DbSet<ScoringModelFamily> ScoringModelFamilies => _scoringModelFamilies.AsDbSet();
    public DbSet<ScoringModel> ScoringModels => _scoringModels.AsDbSet();

    public ChangeTracker ChangeTracker => null!;

    public DatabaseFacade Database => throw new NotImplementedException(
        "Database operations are not supported in FakeProductManagementDbContext. Use integration tests with a real DbContext.");

    /// <summary>
    /// How many times the handler saved. Asserted on to catch a handler that mutates without persisting.
    /// </summary>
    public int SaveChangesCallCount { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveChangesCallCount++;

        return Task.FromResult(_products.Count + _productTypes.Count + _versions.Count + _releases.Count);
    }

    // Reload is how handlers discard a failed mutation; nothing here tracks state to reload, so the
    // failure paths need integration coverage rather than a fake that pretends.
    public EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class =>
        throw new NotImplementedException("Entry tracking is not supported in FakeProductManagementDbContext.");

    public EntityEntry Entry(object entity) =>
        throw new NotImplementedException("Entry tracking is not supported in FakeProductManagementDbContext.");

    #region Helper Methods for Test Setup

    public void AddProduct(Product product) => _products.Add(product);
    public void AddProducts(IEnumerable<Product> products) => _products.AddRange(products);

    public void AddProductType(ProductType productType) => _productTypes.Add(productType);
    public void AddProductTypes(IEnumerable<ProductType> productTypes) => _productTypes.AddRange(productTypes);

    public void AddProductTagCategory(ProductTagCategory category) => _productTagCategories.Add(category);
    public void AddProductTag(ProductTag tag) => _productTags.Add(tag);
    public void AddProductTagAssignment(ProductTagAssignment assignment) => _productTagAssignments.Add(assignment);
    public void AddProductTags(IEnumerable<ProductTag> tags) => _productTags.AddRange(tags);

    /// <summary>
    /// Adds a product's dependencies to the set queries read. The fake keeps no relationship between a
    /// product's collection and this set, so a link added through the aggregate is invisible here until added.
    /// </summary>
    public void AddProductDependencies(IEnumerable<ProductDependency> dependencies) => _productDependencies.AddRange(dependencies);

    public void AddProductTeam(ProductTeam team) => _productTeams.Add(team);

    /// <summary>
    /// Adds a product's team links to the set queries read. As with dependencies, a link added through the
    /// aggregate is invisible here until added.
    /// </summary>
    public void AddProductTeamLinks(IEnumerable<ProductTeamLink> links) => _productTeamLinks.AddRange(links);

    public void AddVersion(Version version) => _versions.Add(version);
    public void AddVersions(IEnumerable<Version> versions) => _versions.AddRange(versions);
    public void AddRelease(Release release) => _releases.Add(release);
    public void AddReleases(IEnumerable<Release> releases) => _releases.AddRange(releases);

    // A faked package carries its components in memory, so `.Include(p => p.Components)` is a no-op here
    // and a handler that omits it still passes. ReleasePackageIncludeTests catches the missing Include by
    // reading the handler source.
    public void AddReleasePackage(ReleasePackage package) => _releasePackages.Add(package);
    public void AddReleasePackages(IEnumerable<ReleasePackage> packages) => _releasePackages.AddRange(packages);
    public void AddReleasePackageComponent(ReleasePackageComponent component) => _releasePackageComponents.Add(component);
    public void AddReleasePackageInclusion(ReleasePackageInclusion inclusion) => _releasePackageInclusions.Add(inclusion);
    public void AddReleaseVersion(ReleaseVersion releaseVersion) => _releaseVersions.Add(releaseVersion);

    public void AddDeploymentEnvironment(DeploymentEnvironment environment) => _deploymentEnvironments.Add(environment);
    public void AddDeployment(Deployment deployment) => _deployments.Add(deployment);

    public void AddIncidentSeveritySet(IncidentSeveritySet set)
    {
        _incidentSeveritySets.Add(set);
        _incidentSeverityLevels.AddRange(set.Levels);
    }
    public void AddIncidentSeveritySetAssignment(IncidentSeveritySetAssignment assignment) =>
        _incidentSeveritySetAssignments.Add(assignment);

    public void AddIncident(Incident incident) => _incidents.Add(incident);

    private List<Incident> WithNavigations(List<Incident> incidents)
    {
        foreach (var incident in incidents)
        {
            Set(incident, nameof(Incident.SubmittedBy), Employee(incident.SubmittedByEmployeeId));
            Set(incident, nameof(Incident.ReportedBy), Employee(incident.ReportedByEmployeeId));
            Set(incident, nameof(Incident.Commander), Employee(incident.CommanderEmployeeId));
            Set(incident, nameof(Incident.SeverityLevel),
                _incidentSeverityLevels.FirstOrDefault(l => l.Id == incident.SeverityLevelId));
            foreach (var link in incident.ProductLinks)
                Set(link, nameof(IncidentProductLink.Product), _products.FirstOrDefault(p => p.Id == link.ProductId));
            foreach (var link in incident.ReleaseLinks)
                Set(link, nameof(IncidentReleaseLink.Release), _releases.FirstOrDefault(r => r.Id == link.ReleaseId));
        }

        return incidents;
    }

    private Employee? Employee(Guid? employeeId) =>
        employeeId is Guid id ? _employees.FirstOrDefault(e => e.Id == id) : null;

    private static void Set(object entity, string navigation, object? value) =>
        entity.GetType().GetProperty(navigation)!.SetValue(entity, value);

    public void AddStatusWorkflow(StatusWorkflow workflow) => _statusWorkflows.Add(workflow);
    public void AddWorkflowAssignment(WorkflowAssignment assignment) => _workflowAssignments.Add(assignment);

    // Added directly, because a transition appended by ApplyStatus only reaches the set through
    // BaseDbContext's drain on save, which this fake does not run.
    public void AddStatusTransition(StatusTransition transition) => _statusTransitions.Add(transition);
    public void AddStatusTransitions(IEnumerable<StatusTransition> transitions) => _statusTransitions.AddRange(transitions);

    public void Clear()
    {
        _products.Clear();
        _productTypes.Clear();
        _productTagCategories.Clear();
        _productTags.Clear();
        _productTagAssignments.Clear();
        _versions.Clear();
        _releases.Clear();
        _releaseVersions.Clear();
        _releasePackageInclusions.Clear();
        _releasePackages.Clear();
        _releasePackageComponents.Clear();
        _deploymentEnvironments.Clear();
        _deployments.Clear();
        _incidentSeveritySets.Clear();
        _incidentSeverityLevels.Clear();
        _incidentSeveritySetAssignments.Clear();
        _incidents.Clear();
        _incidentTimelineNotes.Clear();
        _statusWorkflows.Clear();
        _workflowAssignments.Clear();
        _statusTransitions.Clear();
        _employees.Clear();
        SaveChangesCallCount = 0;
    }

    public void Dispose()
    {
        Clear();
        GC.SuppressFinalize(this);
    }

    #endregion
}
