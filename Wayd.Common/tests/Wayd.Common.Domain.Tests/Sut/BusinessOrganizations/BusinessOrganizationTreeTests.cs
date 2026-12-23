using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Tests.Data;

namespace Wayd.Common.Domain.Tests.Sut.BusinessOrganizations;

public sealed class BusinessOrganizationTreeTests
{
    private static readonly EventActor _actor = EventActor.User("user-1", null);
    private static readonly LocalDate _july = new(2026, 7, 1);
    private static readonly LocalDate _october = new(2026, 10, 1);

    private readonly BusinessTree _data = new();

    private CSharpFunctionalExtensions.Result<BusinessOrganization> CreateBeneath(BusinessOrganization parent, LocalDate startsOn, LocalDate? endsOn = null) =>
        BusinessOrganization.Create(_data.Tree, "New", new BusinessOrganizationCode("NEW"), null, null, parent.Id, startsOn, endsOn, _actor, BusinessTree.Now);

    [Fact]
    public void ReadsTheShapeOfEachDay()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        var apac = _data.Add("APAC");
        var sales = _data.Add("SALES", emea);
        sales.Move(_data.Tree, apac.Id, _july, _actor, BusinessTree.Now);

        // Act & Assert
        _data.Tree.AncestorsOn(sales, _july.PlusDays(-1)).Should().Equal(_data.Root, emea);
        _data.Tree.AncestorsOn(sales, _july).Should().Equal(_data.Root, apac);
        _data.Tree.AncestorsOn(sales, BusinessTree.Start.PlusDays(-1)).Should().BeEmpty();
        _data.Tree.ChildrenOn(_data.Root, _july).Should().Equal(apac, emea);
        _data.Tree.ChildrenOn(emea, _july).Should().BeEmpty();
        _data.Tree.ParentOn(_data.Root, _july).Should().BeNull();
    }

    [Fact]
    public void AllowsSevenLevelsCountingTheRoot_AndNoEighth()
    {
        // Arrange
        var chain = _data.AddChain("L", BusinessOrganizationTree.MaxLevels - 1);

        // Act
        var result = CreateBeneath(chain[^1], _july);

        // Assert
        BusinessOrganizationTree.MaxLevels.Should().Be(7);
        result.Error.Should().Be("The tree would have 8 levels on 2026-07-01. It can have at most 7, counting the root.");
    }

    [Fact]
    public void AMove_CountsTheLevelsItBringsWithIt()
    {
        // Arrange — four beneath the root, and three to move: four levels down fits, five does not
        var above = _data.AddChain("A", 4);
        var moving = _data.AddChain("M", 3);

        // Act
        var tooDeep = moving[0].Move(_data.Tree, above[3].Id, _july, _actor, BusinessTree.Now);
        var fits = moving[0].Move(_data.Tree, above[2].Id, _july, _actor, BusinessTree.Now);

        // Assert
        tooDeep.Error.Should().Contain("8 levels on 2026-07-01");
        fits.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void AChangeMadeNow_IsCheckedOnTheDayOfALaterMove()
    {
        // Arrange — EMEA moves down four levels in October; until then it is right beneath the root
        var above = _data.AddChain("A", 4);
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES", emea);
        emea.Move(_data.Tree, above[3].Id, _october, _actor, BusinessTree.Now);

        // Act
        var stillThere = CreateBeneath(sales, _july);
        var goneByThen = CreateBeneath(sales, _july, _october.PlusDays(-1));

        // Assert
        stillThere.Error.Should().Contain("8 levels on 2026-10-01");
        goneByThen.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void ACorrection_IsCheckedForDepthAndLoops()
    {
        // Arrange
        var above = _data.AddChain("A", 4);
        var moving = _data.AddChain("M", 3);
        var period = moving[0].ParentPeriods[0].Id;

        // Act
        var tooDeep = moving[0].CorrectParentPeriod(_data.Tree, period, above[3].Id, BusinessTree.Start, _actor, BusinessTree.Now);
        var loop = moving[0].CorrectParentPeriod(_data.Tree, period, moving[2].Id, BusinessTree.Start, _actor, BusinessTree.Now);

        // Assert
        tooDeep.Error.Should().Contain("8 levels");
        loop.Error.Should().Contain("cannot be its parent");
    }

    [Fact]
    public void AMove_CannotPutAnOrganizationBeneathItself()
    {
        // Arrange
        var chain = _data.AddChain("L", 3);

        // Act
        var itself = chain[0].Move(_data.Tree, chain[0].Id, _july, _actor, BusinessTree.Now);
        var beneath = chain[0].Move(_data.Tree, chain[2].Id, _july, _actor, BusinessTree.Now);

        // Assert
        itself.Error.Should().Be("An organization cannot be its own parent.");
        beneath.Error.Should().Be("L3 is beneath L1 on 2026-07-01, so it cannot be its parent.");
    }

    [Fact]
    public void AMove_CannotMakeALoopThatOnlyExistsLater()
    {
        // Arrange — APAC goes beneath EMEA in October
        var emea = _data.Add("EMEA");
        var apac = _data.Add("APAC");
        apac.Move(_data.Tree, emea.Id, _october, _actor, BusinessTree.Now);

        // Act
        var result = emea.Move(_data.Tree, apac.Id, _july, _actor, BusinessTree.Now);

        // Assert
        result.Error.Should().Be("APAC is beneath EMEA on 2026-10-01, so it cannot be its parent.");
        emea.ParentPeriods.Should().ContainSingle();
    }

    [Fact]
    public void AParent_MustBeInTheTreeForTheWholePeriod()
    {
        // Arrange
        var emea = _data.Add("EMEA", start: _july, end: _october);

        // Act
        var tooEarly = CreateBeneath(emea, _july.PlusDays(-1), _october);
        var tooLate = CreateBeneath(emea, _july, _october.PlusDays(1));
        var openEnded = CreateBeneath(emea, _july);
        var exactly = CreateBeneath(emea, _july, _october);

        // Assert
        tooEarly.Error.Should().Be("EMEA is not in the tree for the whole time from 2026-06-30 to 2026-10-01, so it cannot be the parent then.");
        tooLate.IsFailure.Should().BeTrue();
        openEnded.Error.Should().Contain("from 2026-07-01 on");
        exactly.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void TheRoot_TakesAChildFromAnyDay()
    {
        // Act
        var result = CreateBeneath(_data.Root, new LocalDate(1950, 1, 1));

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void IsParentOfAny_CountsPastAndPlannedChildren()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        var apac = _data.Add("APAC");
        var sales = _data.Add("SALES", emea);
        sales.Move(_data.Tree, apac.Id, _october, _actor, BusinessTree.Now);

        // Act & Assert
        _data.Tree.IsParentOfAny(emea.Id).Should().BeTrue();
        _data.Tree.IsParentOfAny(apac.Id).Should().BeTrue();
        _data.Tree.IsParentOfAny(sales.Id).Should().BeFalse();
    }
}
