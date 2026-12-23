using System.Text.RegularExpressions;
using AwesomeAssertions;
using Wayd.Tools.DataGeneration.Cli.Csv;
using Wayd.Tools.DataGeneration.Cli.Generation;

namespace Wayd.Tools.DataGeneration.Cli.Tests.Sut;

/// <summary>
/// The generated business organization tree, checked against what the import accepts: it applies whole or not at all, so
/// one row breaking a rule stops a seed.
/// </summary>
public class BusinessOrganizationGeneratorTests
{
    private static readonly DateOnly _asOf = new(2026, 6, 15);

    private static GeneratedOrg Generate(int valueStreams = 3, int companyAgeYears = 5) =>
        new OrgGenerator(
            new OrgOptions { ValueStreams = valueStreams, Teams = Math.Max(18, valueStreams) },
            new GenerationContext { AsOf = _asOf, Seed = 1234, CompanyAgeYears = companyAgeYears }).Generate();

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 5)]
    [InlineData(40, 20)]
    public void Generate_GivesRowsTheImportAccepts(int valueStreams, int companyAgeYears)
    {
        // Arrange & Act
        var rows = Generate(valueStreams, companyAgeYears).BusinessOrganizations;

        // Assert
        var byCode = rows.ToDictionary(r => r.Code);
        byCode.Keys.Should().NotContain("COMPANY", "the top of the tree has it");
        rows.Should().NotBeEmpty().And.AllSatisfy(r =>
        {
            Regex.IsMatch(r.Code, "^[A-Z0-9]{2,10}$").Should().BeTrue(r.Code);
            (r.EndsOn is null || r.EndsOn >= r.StartsOn).Should().BeTrue(r.Code);
            BusinessOrganizationGenerator.LevelLabels.Select(l => l.Name).Should().Contain(r.LevelLabel);
            if (r.ParentCode is not null)
            {
                BusinessOrganizationCsvRow parent = byCode[r.ParentCode];
                parent.StartsOn.Should().BeOnOrBefore(r.StartsOn);
                parent.EndsOn.Should().BeNull();
            }
        });
    }

    [Fact]
    public void Generate_GivesABusinessUnitForEachValueStreamDomain_AndAFunctionForEachPartOutsideDelivery()
    {
        // Arrange
        var org = Generate();

        // Act
        var names = org.BusinessOrganizations.ToLookup(r => r.LevelLabel, r => r.Name);

        // Assert
        names[BusinessOrganizationGenerator.BusinessUnit].Should().BeEquivalentTo(org.Structure.ValueStreams.Select(v => v.Domain).Distinct());
        names[BusinessOrganizationGenerator.Function].Should().Contain(OrgVocabulary.NonDeliveryFunctions.Select(f => f.Function.Department));
    }

    [Fact]
    public void CodeFor_GivesEveryDomainACodeNoOtherOrganizationHas()
    {
        // Arrange
        var fixedCodes = Generate().BusinessOrganizations
            .Where(r => r.LevelLabel != BusinessOrganizationGenerator.BusinessUnit)
            .Select(r => r.Code);

        // Act
        var codes = OrgVocabulary.Domains.Select(BusinessOrganizationGenerator.CodeFor).Concat(fixedCodes);

        // Assert
        codes.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Generate_LeavesOneFunctionEnded_AndOneStillToStart()
    {
        // Arrange & Act
        var rows = Generate().BusinessOrganizations;

        // Assert
        rows.Where(r => r.EndsOn < _asOf).Select(r => r.Name).Should().Equal(BusinessOrganizationGenerator.EndedFunction);
        rows.Where(r => r.StartsOn > _asOf).Select(r => r.Name).Should().Equal(BusinessOrganizationGenerator.PlannedFunction);
    }
}
