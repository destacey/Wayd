using AwesomeAssertions;
using Wayd.Tools.DataGeneration.Cli.Generation;
using Wayd.Tools.DataGeneration.Cli.Recipes;

namespace Wayd.Tools.DataGeneration.Cli.Tests.Sut;

/// <summary>
/// Laying one recipe over another. The rule is one line — stated wins, unstated shows through — and every
/// knob has to obey it, because a knob that quietly does not is a value someone set and never received.
/// </summary>
public class RecipeLayeringTests
{
    [Fact]
    public void LayerOver_TakesTheUpperValueWhereItIsStated()
    {
        // Arrange
        var under = new Recipe { Organization = new OrganizationRecipe { Teams = 10 } };
        var over = new Recipe { Organization = new OrganizationRecipe { Teams = 40 } };

        // Act
        var result = over.LayerOver(under);

        // Assert
        result.Organization!.Teams.Should().Be(40);
    }

    [Fact]
    public void LayerOver_LeavesTheLowerValueShowingWhereTheUpperSaysNothing()
    {
        // Arrange — the reason every field is nullable: null is "not stated", not "zero"
        var under = new Recipe { Organization = new OrganizationRecipe { Teams = 10, ValueStreams = 3 } };
        var over = new Recipe { Organization = new OrganizationRecipe { Teams = 40 } };

        // Act
        var result = over.LayerOver(under);

        // Assert
        result.Organization!.ValueStreams.Should().Be(3);
    }

    [Fact]
    public void LayerOver_KeepsTheLowerAreaWhenTheUpperOmitsItEntirely()
    {
        // Arrange
        var under = new Recipe { Ppm = new PpmRecipe { FunctionPortfolios = 4 } };
        var over = new Recipe { Organization = new OrganizationRecipe { Teams = 40 } };

        // Act
        var result = over.LayerOver(under);

        // Assert
        result.Ppm!.FunctionPortfolios.Should().Be(4);
    }

    [Fact]
    public void LayerOver_KeepsTheUpperAreaWhenTheLowerOmitsItEntirely()
    {
        // Arrange
        var under = new Recipe();
        var over = new Recipe { Ppm = new PpmRecipe { FunctionPortfolios = 4 } };

        // Act
        var result = over.LayerOver(under);

        // Assert
        result.Ppm!.FunctionPortfolios.Should().Be(4);
    }

    [Fact]
    public void LayerOver_LetsAnUpperLayerTurnAnAreaOff()
    {
        // Arrange — what replaces a --skip-x flag per area
        var under = new Recipe { Ppm = new PpmRecipe { Enabled = true, FunctionPortfolios = 4 } };
        var over = new Recipe { Ppm = new PpmRecipe { Enabled = false } };

        // Act
        var result = ResolvedRecipe.From(over.LayerOver(under).LayerOver(RecipeLibrary.Defaults()), seed: 1);

        // Assert
        result.GeneratePpm.Should().BeFalse();
    }

    [Fact]
    public void LayerOver_DoesNotLetAnUnstatedEnabledTurnAnAreaBackOn()
    {
        // Arrange — a flags layer states nothing about Enabled unless --skip-ppm was passed, so it must
        // not overwrite a recipe that switched the area off
        var recipe = new Recipe { Ppm = new PpmRecipe { Enabled = false } };
        var flags = new Recipe { Ppm = new PpmRecipe { ConcurrentProjectsPerArt = 3 } };

        // Act
        var result = ResolvedRecipe.From(flags.LayerOver(recipe).LayerOver(RecipeLibrary.Defaults()), seed: 1);

        // Assert
        result.GeneratePpm.Should().BeFalse();
    }

    [Fact]
    public void LayerOver_CarriesEveryKnobOfEveryArea()
    {
        // Arrange — the failure this guards is a knob added to the model and forgotten in the layering,
        // which reads as "my recipe set that and nothing happened". Rather than one test per field, this
        // states every knob in the upper layer over a lower layer that states different values, and
        // requires the upper one to win throughout.
        var under = new Recipe
        {
            Timeline = new TimelineRecipe
            {
                AsOf = new DateOnly(2000, 1, 1),
                CompanyAgeYears = 1,
                TeamStructureAgeYears = 1,
                HistoryYears = 1,
                RunwayYears = 1,
            },
            Organization = new OrganizationRecipe
            {
                CompanyType = CompanyType.Enterprise,
                DeliveryRatio = 0.1,
                ValueStreams = 1,
                Teams = 1,
                ValueStreamTier = StructureMode.On,
                ArtTier = StructureMode.On,
                AttritionRate = 0.01,
            },
            Ppm = new PpmRecipe
            {
                FunctionPortfolios = 1,
                ConcurrentProjectsPerArt = 1,
                ConcurrentProgramsPerPortfolio = 1,
                Programs = StructureMode.On,
                DeliverablesPerProject = 2,
            },
            Users = new UsersRecipe { Password = "Under123$" },
            ProductManagement = new ProductManagementRecipe
            {
                VersionIntervalDays = 1,
                ChangeFailureRate = 0.01,
                PackagedArtFraction = 0.01,
                ComponentsPerTeam = 1.3,
                Dependencies = true,
                DependenciesPerComponent = 0.5,
                HardDependencyFraction = 0.01,
                PlatformServices = 1,
            },
            Planning = new PlanningRecipe
            {
                IterationWeeks = 1,
                ObjectivesPerTeam = 1,
                RisksPerTeam = 0.5,
            },
            DemandManagement = new DemandManagementRecipe { RequestsPerMonth = 1 },
            Kpis = new KpisRecipe { KpisPerTeam = 1 },
        };

        var over = new Recipe
        {
            Timeline = new TimelineRecipe
            {
                AsOf = new DateOnly(2026, 6, 15),
                CompanyAgeYears = 9,
                TeamStructureAgeYears = 8,
                HistoryYears = 7,
                RunwayYears = 6,
            },
            Organization = new OrganizationRecipe
            {
                CompanyType = CompanyType.Balanced,
                DeliveryRatio = 0.9,
                ValueStreams = 5,
                Teams = 55,
                ValueStreamTier = StructureMode.Off,
                ArtTier = StructureMode.Off,
                AttritionRate = 0.4,
            },
            Ppm = new PpmRecipe
            {
                FunctionPortfolios = 6,
                ConcurrentProjectsPerArt = 11,
                ConcurrentProgramsPerPortfolio = 4,
                Programs = StructureMode.Off,
                DeliverablesPerProject = 5,
            },
            Users = new UsersRecipe { Password = "Over1234$" },
            ProductManagement = new ProductManagementRecipe
            {
                VersionIntervalDays = 21,
                ChangeFailureRate = 0.3,
                PackagedArtFraction = 0.4,
                ComponentsPerTeam = 6,
                Dependencies = false,
                DependenciesPerComponent = 5,
                HardDependencyFraction = 0.7,
                PlatformServices = 9,
            },
            Planning = new PlanningRecipe
            {
                IterationWeeks = 3,
                ObjectivesPerTeam = 7,
                RisksPerTeam = 2.5,
            },
            DemandManagement = new DemandManagementRecipe { RequestsPerMonth = 30 },
            Kpis = new KpisRecipe { KpisPerTeam = 5 },
        };

        // Act
        var result = ResolvedRecipe.From(over.LayerOver(under), seed: 1);

        // Assert
        result.Context.AsOf.Should().Be(new DateOnly(2026, 6, 15));
        result.Context.CompanyAgeYears.Should().Be(9);
        result.Context.TeamStructureAgeYears.Should().Be(8);
        result.Context.HistoryYears.Should().Be(7);
        result.Context.RunwayYears.Should().Be(6);

        result.Organization.CompanyType.Should().Be(CompanyType.Balanced);
        result.Organization.DeliveryRatio.Should().Be(0.9);
        result.Organization.ValueStreams.Should().Be(5);
        result.Organization.Teams.Should().Be(55);
        result.Organization.ValueStreamTier.Should().Be(StructureMode.Off);
        result.Organization.ArtTier.Should().Be(StructureMode.Off);
        result.Organization.AttritionRate.Should().Be(0.4);

        result.Ppm.FunctionPortfolios.Should().Be(6);
        result.Ppm.ConcurrentProjectsPerArt.Should().Be(11);
        result.Ppm.ConcurrentProgramsPerPortfolio.Should().Be(4);
        result.Ppm.Programs.Should().Be(StructureMode.Off);
        result.Ppm.DeliverablesPerProject.Should().Be(5);

        result.UserPassword.Should().Be("Over1234$");

        result.ProductManagement.VersionIntervalDays.Should().Be(21);
        result.ProductManagement.ChangeFailureRate.Should().Be(0.3);
        result.ProductManagement.PackagedArtFraction.Should().Be(0.4);
        result.ProductManagement.ComponentsPerTeam.Should().Be(6);
        result.ProductManagement.Dependencies.Should().BeFalse();
        result.ProductManagement.DependenciesPerComponent.Should().Be(5);
        result.ProductManagement.HardDependencyFraction.Should().Be(0.7);
        result.ProductManagement.PlatformServices.Should().Be(9);

        result.Planning.IterationWeeks.Should().Be(3);
        result.Planning.ObjectivesPerTeam.Should().Be(7);
        result.Planning.RisksPerTeam.Should().Be(2.5);

        result.DemandManagement.RequestsPerMonth.Should().Be(30);

        result.Kpis.KpisPerTeam.Should().Be(5);
    }

    [Fact]
    public void LayerOver_LetsEveryKnobOfTheLowerLayerShowThrough()
    {
        // Arrange — the mirror of the above, and the half that catches a knob wired as "always take the
        // upper value" rather than "take it when stated"
        var under = new Recipe
        {
            Timeline = new TimelineRecipe
            {
                AsOf = new DateOnly(2026, 6, 15),
                CompanyAgeYears = 9,
                TeamStructureAgeYears = 8,
                HistoryYears = 7,
                RunwayYears = 6,
            },
            Organization = new OrganizationRecipe
            {
                CompanyType = CompanyType.Balanced,
                DeliveryRatio = 0.9,
                ValueStreams = 5,
                Teams = 55,
                ValueStreamTier = StructureMode.Off,
                ArtTier = StructureMode.Off,
                AttritionRate = 0.4,
            },
            Ppm = new PpmRecipe
            {
                FunctionPortfolios = 6,
                ConcurrentProjectsPerArt = 11,
                ConcurrentProgramsPerPortfolio = 4,
                Programs = StructureMode.Off,
                DeliverablesPerProject = 5,
            },
            Users = new UsersRecipe { Password = "Over1234$" },
            ProductManagement = new ProductManagementRecipe
            {
                VersionIntervalDays = 21,
                ChangeFailureRate = 0.3,
                PackagedArtFraction = 0.4,
                ComponentsPerTeam = 6,
                Dependencies = false,
                DependenciesPerComponent = 5,
                HardDependencyFraction = 0.7,
                PlatformServices = 9,
            },
            Planning = new PlanningRecipe
            {
                IterationWeeks = 3,
                ObjectivesPerTeam = 7,
                RisksPerTeam = 2.5,
            },
            DemandManagement = new DemandManagementRecipe { RequestsPerMonth = 30 },
            Kpis = new KpisRecipe { KpisPerTeam = 5 },
        };

        // Act — an upper layer that states nothing at all, which is what an unflagged run looks like
        var result = ResolvedRecipe.From(new Recipe().LayerOver(under), seed: 1);

        // Assert
        result.Context.AsOf.Should().Be(new DateOnly(2026, 6, 15));
        result.Context.CompanyAgeYears.Should().Be(9);
        result.Context.TeamStructureAgeYears.Should().Be(8);
        result.Context.HistoryYears.Should().Be(7);
        result.Context.RunwayYears.Should().Be(6);

        result.Organization.CompanyType.Should().Be(CompanyType.Balanced);
        result.Organization.DeliveryRatio.Should().Be(0.9);
        result.Organization.ValueStreams.Should().Be(5);
        result.Organization.Teams.Should().Be(55);
        result.Organization.ValueStreamTier.Should().Be(StructureMode.Off);
        result.Organization.ArtTier.Should().Be(StructureMode.Off);
        result.Organization.AttritionRate.Should().Be(0.4);

        result.Ppm.FunctionPortfolios.Should().Be(6);
        result.Ppm.ConcurrentProjectsPerArt.Should().Be(11);
        result.Ppm.ConcurrentProgramsPerPortfolio.Should().Be(4);
        result.Ppm.Programs.Should().Be(StructureMode.Off);
        result.Ppm.DeliverablesPerProject.Should().Be(5);

        result.UserPassword.Should().Be("Over1234$");

        result.ProductManagement.VersionIntervalDays.Should().Be(21);
        result.ProductManagement.ChangeFailureRate.Should().Be(0.3);
        result.ProductManagement.PackagedArtFraction.Should().Be(0.4);
        result.ProductManagement.ComponentsPerTeam.Should().Be(6);
        result.ProductManagement.Dependencies.Should().BeFalse();
        result.ProductManagement.DependenciesPerComponent.Should().Be(5);
        result.ProductManagement.HardDependencyFraction.Should().Be(0.7);
        result.ProductManagement.PlatformServices.Should().Be(9);

        result.Planning.IterationWeeks.Should().Be(3);
        result.Planning.ObjectivesPerTeam.Should().Be(7);
        result.Planning.RisksPerTeam.Should().Be(2.5);

        result.DemandManagement.RequestsPerMonth.Should().Be(30);

        result.Kpis.KpisPerTeam.Should().Be(5);
    }

    [Fact]
    public void From_AnchorsOnTodayWhenNoLayerPinsAsOf()
    {
        // Arrange — the one knob a recipe may leave open, so an unpinned run still straddles now
        var recipe = RecipeLibrary.Defaults();

        // Act — bracketed by the clock, because reading UtcNow again in the assertion would disagree
        // with the resolver's own reading on a run that crosses UTC midnight
        var before = DateOnly.FromDateTime(DateTime.UtcNow);
        var result = ResolvedRecipe.From(recipe, seed: 1);
        var after = DateOnly.FromDateTime(DateTime.UtcNow);

        // Assert
        result.Context.AsOf.Should().BeOneOf(before, after);
    }

    [Fact]
    public void From_RefusesToDisableTheOrganization()
    {
        // Arrange — every other area is generated over the organization, so a run without it produces
        // nothing. Accepting the value and generating the organization anyway would be exactly the
        // "stated value does nothing" failure the format's strictness exists to prevent.
        var recipe = new Recipe { Organization = new OrganizationRecipe { Enabled = false } };

        // Act
        var act = () => ResolvedRecipe.From(recipe.LayerOver(RecipeLibrary.Defaults()), seed: 1);

        // Assert — and it points at the built-in that does what they probably meant
        act.Should().Throw<RecipeException>()
            .WithMessage("*organization.enabled*")
            .WithMessage("*org-only*");
    }
}
