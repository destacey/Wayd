using AwesomeAssertions;
using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Tests.Infrastructure;
using static Wayd.Common.Application.Tests.Infrastructure.MetricSetTestHarness;

namespace Wayd.Common.Application.Tests.Sut.Metrics;

public sealed class MetricSubjectResolverTests
{
    private readonly MetricSetTestHarness _harness = new();

    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, true, false)]
    public async Task Resolve_ShouldWidenByKpiAdministerAndNarrowByAReadOnlyToken(
        bool subjectAllows, bool holdsAdminister, bool readOnly, bool expected)
    {
        // Arrange
        _harness.SubjectIs(canManage: subjectAllows);
        _harness.Principal.Setup(p => p.HasPermission(KpiSubjectAccessResolver.AdministerPermission, It.IsAny<CancellationToken>())).ReturnsAsync(holdsAdminister);
        _harness.Principal.Setup(p => p.IsReadOnly).Returns(readOnly);

        // Act
        var result = await _harness.Resolver.Resolve(" TEST.metric-sets.gadget ", _harness.SubjectId, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var resolved = result.Value!;
        resolved.SubjectType.Should().Be(Gadget.Key);
        resolved.SubjectId.Should().Be(_harness.SubjectId);
        resolved.Subject.Name.Should().Be("Gadget One");
        resolved.Subject.CanManage.Should().Be(expected);
    }

    [Fact]
    public async Task Resolve_ShouldBeNull_WhenTheSubjectTypeCannotFindOrShowTheRecord()
    {
        // Arrange
        _harness.SubjectIsHidden();

        // Act
        var result = await _harness.Resolver.Resolve(Gadget.Key, _harness.SubjectId, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_ShouldFail_ForAnUnregisteredSubjectType()
    {
        // Act
        var result = await _harness.Resolver.Resolve("test.metric-sets.nothing", _harness.SubjectId, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
    }
}
