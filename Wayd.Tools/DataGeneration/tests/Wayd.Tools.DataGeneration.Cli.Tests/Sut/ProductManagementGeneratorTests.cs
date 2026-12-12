using System.Globalization;
using AwesomeAssertions;
using Wayd.Tools.DataGeneration.Cli.Generation;
using Wayd.Tools.DataGeneration.Cli.Recipes;

namespace Wayd.Tools.DataGeneration.Cli.Tests.Sut;

/// <summary>
/// The generated catalog and delivery history, checked against the rules each Product Management import
/// enforces. Every import is atomic, so one row breaking one of these fails a whole file at seed time —
/// far from the generator code that produced it.
/// </summary>
public class ProductManagementGeneratorTests
{
    private static readonly DateOnly _asOf = new(2026, 6, 15);

    private static readonly HashSet<string> _releasableTypes =
        new(["Product", "Application", "Service", "Tool", "Library"], StringComparer.OrdinalIgnoreCase);

    private static GenerationContext Context(int seed = 1234, DateOnly? asOf = null) =>
        new() { AsOf = asOf ?? _asOf, Seed = seed };

    private static GeneratedProductManagement Generate(
        ProductManagementOptions? options = null, OrgOptions? orgOptions = null, int seed = 1234, DateOnly? asOf = null)
    {
        var context = Context(seed, asOf);
        var org = new OrgGenerator(orgOptions ?? new OrgOptions { ValueStreams = 3, Teams = 18 }, context).Generate();

        return new ProductManagementGenerator(org.Structure, options ?? new ProductManagementOptions(), context).Generate();
    }

    private static readonly GeneratedProductManagement _default = Generate();

    [Fact]
    public void Generate_ProducesEveryKindOfRecord()
    {
        // Arrange & Act
        var data = _default;

        // Assert — an empty set here is a seed that skips an area and demonstrates nothing
        data.Environments.Should().NotBeEmpty();
        data.Products.Should().NotBeEmpty();
        data.Versions.Should().NotBeEmpty();
        data.ReleasePackages.Should().NotBeEmpty();
        data.Releases.Should().NotBeEmpty();
        data.Deployments.Should().NotBeEmpty();
    }

    [Fact]
    public void Generate_NamesEveryProductUniquelyAndEveryParentWithinTheFile()
    {
        // Arrange — a parent must be a row in the same file, and names are what the rows are keyed by
        var data = _default;
        var names = data.Products.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var orphans = data.Products.Where(p => p.ParentName is not null && !names.Contains(p.ParentName)).ToList();

        // Assert
        names.Should().HaveCount(data.Products.Count);
        orphans.Should().BeEmpty();
    }

    [Fact]
    public void Generate_UsesOnlyTheTypesStatusesAndTagsWaydSeeds()
    {
        // Arrange — each is resolved by name, and a name the environment does not hold fails the row
        string[] types = ["Product Line", "Product", "Service", "Application", "Tool", "Library"];
        string[] statuses = ["Concept", "Active", "Sunset", "Retired"];
        string[] tags = ["Platform|web", "Platform|ios", "Platform|android", "Platform|desktop", "Platform|cli", "Platform|server"];

        // Act
        var products = _default.Products;

        // Assert
        products.Should().NotBeEmpty().And.OnlyContain(p => types.Contains(p.ProductTypeName));
        products.Should().NotBeEmpty().And.OnlyContain(p => statuses.Contains(p.Status));
        products.SelectMany(p => (p.Tags ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries))
            .Should().NotBeEmpty().And.OnlyContain(t => tags.Contains(t));
    }

    [Fact]
    public void Generate_CutsVersionsOnlyAgainstReleasableProducts()
    {
        // Arrange
        var typeByName = _default.Products.ToDictionary(p => p.Name, p => p.ProductTypeName, StringComparer.OrdinalIgnoreCase);

        // Act
        var unreleasable = _default.Versions.Where(v => !_releasableTypes.Contains(typeByName[v.ProductName])).ToList();

        // Assert
        unreleasable.Should().BeEmpty();
    }

    [Fact]
    public void Generate_NumbersEachVersionOncePerProduct()
    {
        // Arrange & Act
        var duplicates = _default.Versions
            .GroupBy(v => v.Handle, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        // Assert
        duplicates.Should().BeEmpty();
    }

    [Fact]
    public void Generate_DatesEveryVersionConsistentlyWithToday()
    {
        // Arrange — the dates decide the status, so a released date ahead of today claims a version shipped
        // on a day that has not happened
        var versions = _default.Versions;

        // Act & Assert
        versions.Should().NotBeEmpty().And.OnlyContain(v => v.ReleasedDate == null || v.CutDate == null || v.ReleasedDate >= v.CutDate);
        versions.Should().NotBeEmpty().And.OnlyContain(v => v.TargetDate == null || v.CutDate == null || v.TargetDate >= v.CutDate);
        versions.Should().NotBeEmpty().And.OnlyContain(v => v.ReleasedDate == null || v.ReleasedDate <= _asOf);
        versions.Should().NotBeEmpty().And.OnlyContain(v => v.CutDate == null || v.CutDate <= _asOf);
        versions.Where(v => v.CutDate == null).Should().NotBeEmpty().And.OnlyContain(v => v.TargetDate >= _asOf);
    }

    [Fact]
    public void Generate_PutsNothingBeforeTheCompanyExisted()
    {
        // Arrange
        var foundedOn = Context().FoundedOn;

        // Act & Assert
        _default.Versions.Should().NotBeEmpty().And.OnlyContain(v => (v.CutDate ?? v.TargetDate) >= foundedOn);
        _default.Deployments.Should().NotBeEmpty().And.OnlyContain(d => DateOnly.FromDateTime(d.StartedAt.UtcDateTime) >= foundedOn);
    }

    [Fact]
    public void Generate_GivesEveryPackageAManifestOfDistinctExistingProducts()
    {
        // Arrange
        var data = _default;
        var products = data.Products.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var lines = data.ReleasePackageComponents.ToLookup(c => c.PackageVersion, StringComparer.OrdinalIgnoreCase);

        // Act & Assert — a package needs at least one line, and names a product at most once
        data.ReleasePackages.Select(p => p.Version).Should().OnlyHaveUniqueItems();
        data.ReleasePackages.Should().NotBeEmpty().And.OnlyContain(p => lines[p.Version].Any());
        data.ReleasePackages.Should().NotBeEmpty().And.OnlyContain(p =>
            lines[p.Version].Select(l => l.ProductName).Distinct(StringComparer.OrdinalIgnoreCase).Count() == lines[p.Version].Count());
        data.ReleasePackageComponents.Should().NotBeEmpty().And.OnlyContain(c => products.Contains(c.ProductName));
    }

    [Fact]
    public void Generate_LinksEveryManifestLineToAVersionRecord()
    {
        // Arrange — a line naming a version that was never cut is stored as bare text, and a release then
        // cannot see that the version ships inside the package
        var handles = _default.Versions.Select(v => v.Handle).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var unlinked = _default.ReleasePackageComponents
            .Where(c => !handles.Contains(VersionModel.HandleFor(c.ProductName, c.VersionNumber)))
            .ToList();

        // Assert
        unlinked.Should().BeEmpty();
    }

    [Fact]
    public void Generate_ReleasesOnlyWhatHasShipped()
    {
        // Arrange — the import refuses a released date while anything the release carries has not shipped
        var data = _default;
        var versions = data.Versions.ToDictionary(v => v.Handle, StringComparer.OrdinalIgnoreCase);
        var packages = data.ReleasePackages.ToDictionary(p => p.Version, StringComparer.OrdinalIgnoreCase);
        var contents = data.ReleaseContents.ToLookup(c => c.ReleaseVersion, StringComparer.OrdinalIgnoreCase);

        // Act
        var premature = data.Releases
            .Where(r => r.ReleasedDate is not null)
            .Where(r => contents[r.Version].Any(c => c.Kind == "Version"
                ? versions[c.VersionHandle!].ReleasedDate is null
                : packages[c.PackageVersion!].ReleasedDate is null))
            .Select(r => r.Version)
            .ToList();

        // Assert
        premature.Should().BeEmpty();
        data.Releases.Should().NotBeEmpty().And.OnlyContain(r => r.ReleasedDate == null || r.ReleasedDate <= _asOf);
    }

    [Fact]
    public void Generate_NeverAnnouncesAVersionBothDirectlyAndInsideAPackage()
    {
        // Arrange
        var data = _default;
        var manifests = data.ReleasePackageComponents
            .ToLookup(c => c.PackageVersion, c => VersionModel.HandleFor(c.ProductName, c.VersionNumber), StringComparer.OrdinalIgnoreCase);

        // Act
        var doubled = data.ReleaseContents
            .GroupBy(c => c.ReleaseVersion, StringComparer.OrdinalIgnoreCase)
            .Where(release =>
            {
                var packaged = release.Where(c => c.Kind == "Package").SelectMany(c => manifests[c.PackageVersion!]).ToHashSet(StringComparer.OrdinalIgnoreCase);
                return release.Any(c => c.Kind == "Version" && packaged.Contains(c.VersionHandle!));
            })
            .Select(release => release.Key)
            .ToList();

        // Assert
        doubled.Should().BeEmpty();
        data.Releases.Select(r => r.Version).Should().OnlyHaveUniqueItems();
        data.ReleaseContents.Select(c => $"{c.ReleaseVersion}|{c.PackageVersion}|{c.VersionHandle}").Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Generate_RecordsEveryDeploymentTheImportAccepts()
    {
        // Arrange
        var data = _default;
        var environments = data.Environments.ToDictionary(e => e.Name, StringComparer.OrdinalIgnoreCase);
        var versions = data.Versions.Select(v => v.Handle).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var packages = data.ReleasePackages.Select(p => p.Version).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act & Assert
        data.Deployments.Should().NotBeEmpty().And.OnlyContain(d => (d.VersionHandle == null) != (d.PackageVersion == null));
        data.Deployments.Should().NotBeEmpty().And.OnlyContain(d => d.VersionHandle == null || versions.Contains(d.VersionHandle));
        data.Deployments.Should().NotBeEmpty().And.OnlyContain(d => d.PackageVersion == null || packages.Contains(d.PackageVersion));
        data.Deployments.Should().NotBeEmpty().And.OnlyContain(d => environments.ContainsKey(d.EnvironmentName));
        data.Deployments.Should().NotBeEmpty().And.OnlyContain(d => (d.Outcome == null) == (d.CompletedAt == null));
        data.Deployments.Should().NotBeEmpty().And.OnlyContain(d => d.CompletedAt == null || d.CompletedAt >= d.StartedAt);
        data.Deployments.Should().NotBeEmpty().And.OnlyContain(d => (d.Outcome == "RolledBack") == (d.RolledBackAt != null));
        data.Deployments.Should().NotBeEmpty().And.OnlyContain(d => d.RolledBackAt == null || d.RolledBackAt >= d.CompletedAt);
        data.Deployments.Select(d => d.ImportId).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Generate_SendsOnlyFinishedDeploymentsToARetiredEnvironment()
    {
        // Arrange — a retired environment accepts history, never a deployment still in flight
        var retired = _default.Environments.Where(e => !e.IsActive).Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var inFlight = _default.Deployments.Where(d => retired.Contains(d.EnvironmentName) && d.Outcome == null).ToList();

        // Assert
        inFlight.Should().BeEmpty();
    }

    [Theory]
    [InlineData(1234, "2026-06-15")]
    [InlineData(7, "2026-06-19")]
    [InlineData(99, "2026-06-20")]
    [InlineData(2024, "2026-11-25")]
    public void Generate_StampsNothingAfterTheAsOfDayBegan(int seed, string asOfText)
    {
        // Arrange — a run at 00:01 UTC on the as-of day imports these a minute after it began
        var asOf = DateOnly.Parse(asOfText, CultureInfo.InvariantCulture);
        var startOfToday = new DateTimeOffset(asOf.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var data = Generate(seed: seed, asOf: asOf);

        // Act
        var moments = data.Deployments
            .SelectMany(d => new[] { d.StartedAt, d.CompletedAt, d.RolledBackAt })
            .Concat(data.Versions.SelectMany(v => new[] { v.CutAt, v.ReleasedAt }))
            .Concat(data.ReleasePackages.Select(p => p.ReleasedAt))
            .OfType<DateTimeOffset>()
            .ToList();

        // Assert
        moments.Should().NotBeEmpty().And.OnlyContain(m => m <= startOfToday);
    }

    [Fact]
    public void Generate_ReleasesAVersionOnTheDayProductionFirstReceivesIt()
    {
        // Arrange — deployment frequency is read from production, so a version shipped with no production
        // deployment would release something the metrics never saw
        var data = _default;
        var production = data.Environments.Where(e => e.Category == "Production").Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var firstProduction = data.Deployments
            .Where(d => d.VersionHandle != null && production.Contains(d.EnvironmentName))
            .GroupBy(d => d.VersionHandle!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => DateOnly.FromDateTime(g.Min(d => d.StartedAt).UtcDateTime), StringComparer.OrdinalIgnoreCase);

        // Act
        var mismatched = data.Versions
            .Where(v => firstProduction.TryGetValue(v.Handle, out var deployed) && deployed != v.ReleasedDate)
            .Select(v => v.Handle)
            .ToList();

        // Assert
        firstProduction.Should().NotBeEmpty();
        mismatched.Should().BeEmpty();
    }

    [Fact]
    public void Generate_RecordsAPackageAsShippedWhenItsProductionDeploymentCompleted()
    {
        // Arrange — the released moment is what a CI/CD system would report for the pipeline run that
        // shipped the package, so it must be a completion that production actually recorded
        var data = Generate(new ProductManagementOptions { PackagedArtFraction = 1 });
        var production = data.Environments.Where(e => e.Category == "Production").Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var completions = data.Deployments
            .Where(d => d.PackageVersion != null && production.Contains(d.EnvironmentName) && d.Outcome != "Failed")
            .ToLookup(d => d.PackageVersion!, d => d.CompletedAt, StringComparer.OrdinalIgnoreCase);

        // Act
        var shipped = data.ReleasePackages.Where(p => p.ReleasedDate is not null).ToList();

        // Assert
        shipped.Should().NotBeEmpty();
        shipped.Should().NotBeEmpty().And.OnlyContain(p => p.ReleasedAt != null && completions[p.Version].Contains(p.ReleasedAt));
        data.ReleasePackages.Where(p => p.ReleasedDate is null).Should().NotBeEmpty().And.OnlyContain(p => p.ReleasedAt == null);
    }

    [Fact]
    public void Generate_RecordsAVersionAsShippedWhenProductionReceivedIt()
    {
        // Arrange — a version deployed on its own ships when its first production deployment completed;
        // the import records that moment, so it must be one production actually recorded
        var data = _default;
        var production = data.Environments.Where(e => e.Category == "Production").Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var firstCompletion = data.Deployments
            .Where(d => d.VersionHandle != null && production.Contains(d.EnvironmentName) && d.Outcome is not null && d.Outcome != "Failed")
            .GroupBy(d => d.VersionHandle!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Min(d => d.CompletedAt), StringComparer.OrdinalIgnoreCase);

        // Act
        var deployed = data.Versions.Where(v => firstCompletion.ContainsKey(v.Handle)).ToList();

        // Assert
        deployed.Should().NotBeEmpty();
        deployed.Should().NotBeEmpty().And.OnlyContain(v => v.ReleasedAt == firstCompletion[v.Handle]);
    }

    [Fact]
    public void Generate_GivesEveryCutAndReleasedVersionItsMoments_InOrder()
    {
        // Arrange — the import refuses a released moment before the cut moment
        var data = _default;

        // Act
        var versions = data.Versions;

        // Assert
        versions.Should().NotBeEmpty().And.OnlyContain(v => (v.CutDate == null) == (v.CutAt == null));
        versions.Should().NotBeEmpty().And.OnlyContain(v => (v.ReleasedDate == null) == (v.ReleasedAt == null));
        versions.Should().NotBeEmpty().And.OnlyContain(v => v.CutAt == null || DateOnly.FromDateTime(v.CutAt.Value.UtcDateTime) == v.CutDate);
        versions.Should().NotBeEmpty().And.OnlyContain(v => v.CutAt == null || v.ReleasedAt == null || v.ReleasedAt >= v.CutAt);
    }

    [Fact]
    public void Generate_FailsProductionAtRoughlyTheRequestedRate()
    {
        // Arrange — the rate the delivery metrics page reports: failed and rolled back over every finished
        // production deployment. A larger org, so the average is not at the mercy of a few teams.
        var data = Generate(orgOptions: new OrgOptions { ValueStreams = 4, Teams = 40 });
        var production = data.Environments.Where(e => e.Category == "Production").Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var finished = data.Deployments.Where(d => production.Contains(d.EnvironmentName) && d.Outcome != null).ToList();

        // Act
        var rate = finished.Count(d => d.Outcome != "Succeeded") / (double)finished.Count;

        // Assert
        rate.Should().BeInRange(0.07, 0.17);
    }

    [Fact]
    public void Generate_ImprovesDeliveryAcrossTheHistory()
    {
        // Arrange — the point of the trend: a flat line demonstrates nothing on the metrics page
        var data = Generate(orgOptions: new OrgOptions { ValueStreams = 4, Teams = 40 });
        var production = data.Environments.Where(e => e.Category == "Production").Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var midpoint = new DateTimeOffset(_asOf.AddYears(-1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var finished = data.Deployments.Where(d => production.Contains(d.EnvironmentName) && d.Outcome != null).ToList();

        var earlier = finished.Where(d => d.StartedAt < midpoint).ToList();
        var later = finished.Where(d => d.StartedAt >= midpoint).ToList();

        // Act
        static double FailureRate(IReadOnlyList<DeploymentModel> deployments) =>
            deployments.Count(d => d.Outcome != "Succeeded") / (double)deployments.Count;

        // Assert
        later.Count(d => d.Outcome != "Failed").Should().BeGreaterThan(earlier.Count(d => d.Outcome != "Failed"));
        FailureRate(later).Should().BeLessThan(FailureRate(earlier));
    }

    [Fact]
    public void Generate_ShipsNoPackagesWhenNoArtIsPackaged()
    {
        // Arrange & Act
        var data = Generate(new ProductManagementOptions { PackagedArtFraction = 0 });

        // Assert
        data.ReleasePackages.Should().BeEmpty();
        data.Deployments.Should().NotBeEmpty().And.OnlyContain(d => d.PackageVersion == null);
    }

    [Fact]
    public void Generate_DeploysOnlyPackagesWhenEveryArtIsPackaged()
    {
        // Arrange — a service riding a train reaches production inside its package, never on its own, or
        // one change would be counted twice
        var data = Generate(new ProductManagementOptions { PackagedArtFraction = 1 });
        var typeByName = data.Products.ToDictionary(p => p.Name, p => p.ProductTypeName, StringComparer.OrdinalIgnoreCase);

        // Act
        var serviceDeployments = data.Deployments
            .Where(d => d.VersionHandle is { } handle && typeByName[handle.Split('|')[0]] == "Service")
            .ToList();

        // Assert
        data.ReleasePackages.Should().NotBeEmpty();
        serviceDeployments.Should().BeEmpty();
    }

    [Fact]
    public void Generate_ProducesAnEmptyCatalogForAnOrgWithNoArts()
    {
        // Arrange — a hand-built structure can have value streams and no ARTs, and a packaged share above
        // zero must not demand at least one ART from none
        var org = new OrgStructure([new ValueStreamNode("Payments", null, null, null, [])]);

        // Act
        var data = new ProductManagementGenerator(org, new ProductManagementOptions { PackagedArtFraction = 0.5 }, Context()).Generate();

        // Assert
        data.ReleasePackages.Should().BeEmpty();
        data.Versions.Should().BeEmpty();
        data.Incidents.Should().BeEmpty();
    }

    [Fact]
    public void Generate_ProducesTheSameDataForTheSameSeedAndDate()
    {
        // Arrange & Act
        var first = Generate(seed: 99);
        var second = Generate(seed: 99);

        // Assert
        second.Deployments.Select(d => d.ImportId).Should().Equal(first.Deployments.Select(d => d.ImportId));
        second.Versions.Select(v => v.Handle).Should().Equal(first.Versions.Select(v => v.Handle));
        second.Products.Select(p => p.Teams).Should().Equal(first.Products.Select(p => p.Teams));
        second.Incidents.Select(i => i.ImportId).Should().Equal(first.Incidents.Select(i => i.ImportId));
        second.Incidents.Select(i => i.NoticedAt).Should().Equal(first.Incidents.Select(i => i.NoticedAt));
    }

    [Fact]
    public void Generate_NamesTheTeamsOnEachProductByCode_ForTheImportsTeamsColumn()
    {
        // Arrange
        var context = Context();
        var org = new OrgGenerator(new OrgOptions { ValueStreams = 3, Teams = 18 }, context).Generate();
        var codes = org.Teams.Select(t => t.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var products = new ProductManagementGenerator(org.Structure, new ProductManagementOptions(), context).Generate().Products;

        // Assert — some products carry teams and some carry none; every entry is a code the teams import creates
        products.Should().Contain(p => p.Teams != null).And.Contain(p => p.Teams == null);
        products.SelectMany(p => (p.Teams ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries))
            .Should().NotBeEmpty().And.OnlyContain(code => codes.Contains(code));
    }

    [Fact]
    public void Generate_StaysWithinTheSingleFileImportsForALargeOrganization()
    {
        // Arrange — products and environments are posted as one file each, and the product tree cannot be
        // split, so these have to fit under the 10,000-row cap on their own
        var data = Generate(orgOptions: new OrgOptions { ValueStreams = 6, Teams = 60 });

        // Act & Assert
        data.Products.Should().HaveCountLessThan(10_000);
        data.Environments.Should().HaveCountLessThan(10_000);
    }

    [Fact]
    public void Generate_BuildsOneIncidentForEveryStatusAndSeverity()
    {
        // Arrange — the default catalog, so the sample has product lines and released releases to draw from
        var context = Context();
        var org = new OrgGenerator(new OrgOptions { ValueStreams = 3, Teams = 18 }, context).Generate();
        string[] statuses = ["Open", "Responding", "Resolved", "Closed", "Canceled"];
        string[] severities = ["SEV-1", "SEV-2", "SEV-3", "SEV-4"];

        // Act
        var data = new ProductManagementGenerator(org.Structure, new ProductManagementOptions(), context).Generate();
        var incidents = data.Incidents;

        // Assert — one cell of the status-by-severity grid, on a few components rather than the whole catalog
        incidents.Should().HaveCount(statuses.Length * severities.Length);
        incidents.Select(i => i.Status).Should().NotBeEmpty().And.OnlyContain(status => statuses.Contains(status));
        incidents.GroupBy(i => i.Status).Should().NotBeEmpty().And.OnlyContain(group => group.Count() == severities.Length);
        incidents.Select(i => i.Severity).Should().NotBeEmpty().And.OnlyContain(severity => severities.Contains(severity));
        incidents.GroupBy(i => i.Severity).Should().NotBeEmpty().And.OnlyContain(group => group.Count() == statuses.Length);
        incidents.Select(i => i.ImportId).Should().OnlyHaveUniqueItems();

        var lines = data.Products.Where(p => p.ProductTypeName == "Product Line").Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var attached = incidents.Select(i => i.ProductName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        attached.Should().NotBeEmpty();
        attached.Count.Should().BeLessThan(data.Products.Count);
        attached.Count.Should().BeLessThanOrEqualTo(lines.Count);
        string[] componentTypes = ["Service", "Application", "Tool", "Library"];
        incidents.Select(i => i.ProductName).Select(name => data.Products.Single(p => p.Name == name).ProductTypeName)
            .Should().NotBeEmpty().And.OnlyContain(type => componentTypes.Contains(type));

        var current = org.Structure.ValueStreams
            .SelectMany(stream => stream.Arts)
            .SelectMany(art => art.Teams)
            .SelectMany(team => team.MemberEmployeeNumbers)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var incident in incidents)
        {
            var product = data.Products.Single(p => p.Name == incident.ProductName);
            var teamCodes = (product.Teams ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries);
            var members = org.Structure.ValueStreams
                .SelectMany(stream => stream.Arts)
                .SelectMany(art => art.Teams)
                .Where(team => teamCodes.Contains(team.TeamCode, StringComparer.OrdinalIgnoreCase))
                .SelectMany(team => team.MemberEmployeeNumbers);

            current.Should().Contain(incident.CommanderEmployeeNumber);
            members.Should().Contain(incident.CommanderEmployeeNumber);
            org.Structure.TenureOf(incident.CommanderEmployeeNumber)!.LeftOn.Should().BeNull();

            var release = data.Releases.Single(r => r.Version == incident.ReleaseVersion);
            release.ReleasedDate.Should().NotBeNull().And.BeOnOrBefore(_asOf);
            lines.Should().Contain(release.ProductName);
            ReleaseContains(data, release.Version, incident.ProductName).Should().BeTrue();

            var later = data.Releases.Where(r =>
                r.ProductName == release.ProductName && r.ReleasedDate > release.ReleasedDate);
            later.Should().NotContain(r => ReleaseContainsStaffedComponent(data, r.Version));
        }

        incidents.Select(i => i.NoticedAt).Should().OnlyHaveUniqueItems();
        incidents.Should().NotBeEmpty().And.OnlyContain(i => i.NoticedAt < new DateTimeOffset(_asOf, TimeOnly.MinValue, TimeSpan.Zero));
        incidents.Where(i => i.Status is "Open" or "Canceled").Should().NotBeEmpty().And.OnlyContain(i => i.StartedAt == null && i.RecoveredAt == null);
        incidents.Where(i => i.Status == "Responding").Should().NotBeEmpty().And.OnlyContain(i => i.StartedAt >= i.NoticedAt && i.RecoveredAt == null);
        incidents.Where(i => i.Status is "Resolved" or "Closed")
            .Should().NotBeEmpty().And.OnlyContain(i => i.StartedAt >= i.NoticedAt && i.RecoveredAt >= i.StartedAt);
    }

    [Fact]
    public void Generate_BuildsTheIncidentGridForTheStartupRecipe()
    {
        // Arrange — one product line and a year of history, the shape most likely to have nothing to attach
        var resolved = ResolvedRecipe.From(RecipeLibrary.Resolve("startup"), seed: 7);

        // Act
        var incidents = GeneratedDataset.From(resolved).ProductManagement!.Incidents;

        // Assert
        incidents.Should().HaveCount(20);
        incidents.Select(i => i.ProductName).Distinct().Should().ContainSingle();
        incidents.Select(i => i.Status).Distinct().Should().BeEquivalentTo(["Open", "Responding", "Resolved", "Closed", "Canceled"]);
    }

    private static bool ReleaseContains(GeneratedProductManagement data, string releaseVersion, string productName) =>
        ComponentNames(data, releaseVersion).Contains(productName, StringComparer.OrdinalIgnoreCase);

    private static bool ReleaseContainsStaffedComponent(GeneratedProductManagement data, string releaseVersion)
    {
        var staffed = data.Products
            .Where(p => p.ProductTypeName is "Service" or "Application" or "Tool" or "Library")
            .Where(p => p.Status is "Active" or "Sunset")
            .Where(p => !string.IsNullOrEmpty(p.Teams))
            .Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return ComponentNames(data, releaseVersion).Any(staffed.Contains);
    }

    private static IEnumerable<string> ComponentNames(GeneratedProductManagement data, string releaseVersion)
    {
        foreach (var content in data.ReleaseContents.Where(c =>
            string.Equals(c.ReleaseVersion, releaseVersion, StringComparison.OrdinalIgnoreCase)))
        {
            if (content.VersionHandle is { } handle)
            {
                var split = handle.Split('|', 2);
                if (split.Length == 2)
                    yield return split[0];
            }

            if (content.PackageVersion is not { } package)
                continue;

            foreach (var component in data.ReleasePackageComponents.Where(c =>
                string.Equals(c.PackageVersion, package, StringComparison.OrdinalIgnoreCase)))
            {
                yield return component.ProductName;
            }
        }
    }
}
