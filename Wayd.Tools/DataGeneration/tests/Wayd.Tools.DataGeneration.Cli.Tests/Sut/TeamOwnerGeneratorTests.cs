using AwesomeAssertions;
using Wayd.Tools.DataGeneration.Cli.Generation;

namespace Wayd.Tools.DataGeneration.Cli.Tests.Sut;

/// <summary>
/// The owners given to generated teams, checked against what the teams import accepts: an organization that is in the tree
/// from the owner's first day on.
/// </summary>
public class TeamOwnerGeneratorTests
{
    private static GeneratedOrg Generate(int valueStreams, int teams, StructureMode tiers = StructureMode.Auto) =>
        new OrgGenerator(
            new OrgOptions { ValueStreams = valueStreams, Teams = teams, ValueStreamTier = tiers, ArtTier = tiers },
            new GenerationContext { AsOf = new(2026, 6, 15), Seed = 1234, CompanyAgeYears = 5 }).Generate();

    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 20)]
    [InlineData(10, 60)]
    public void Assign_GivesAnOwnerToEveryTopTeam_AndToNoOther(int valueStreams, int teams)
    {
        // Arrange & Act
        var org = Generate(valueStreams, teams);

        // Assert
        var beneath = org.TeamMemberships.Select(m => m.ChildCode).ToHashSet();
        org.Teams.Where(t => t.OwnerOrganizationCode is not null).Select(t => t.Code)
            .Should().NotBeEmpty().And.BeEquivalentTo(org.Teams.Where(t => !beneath.Contains(t.Code)).Select(t => t.Code));
    }

    [Fact]
    public void Assign_GivesEveryTeamAnOwner_WhenThereAreNoTeamsOfTeams()
    {
        // Arrange & Act
        var org = Generate(2, 8, StructureMode.Off);

        // Assert
        org.TeamMemberships.Should().BeEmpty();
        org.Teams.Should().NotBeEmpty().And.OnlyContain(t => t.OwnerOrganizationCode != null);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 20)]
    [InlineData(10, 60)]
    public void Assign_StartsEachOwnerOnTheFirstDayBothExist(int valueStreams, int teams)
    {
        // Arrange & Act
        var org = Generate(valueStreams, teams);

        // Assert
        var organizations = org.BusinessOrganizations.ToDictionary(o => o.Code);
        org.Teams.Where(t => t.OwnerOrganizationCode is not null).Should().NotBeEmpty().And.AllSatisfy(t =>
        {
            var owner = organizations[t.OwnerOrganizationCode!];
            owner.LevelLabel.Should().Be(BusinessOrganizationGenerator.BusinessUnit);
            owner.EndsOn.Should().BeNull();
            t.OwnerStartsOn.Should().Be(t.ActiveDate > owner.StartsOn ? t.ActiveDate : owner.StartsOn);
        });
    }
}
