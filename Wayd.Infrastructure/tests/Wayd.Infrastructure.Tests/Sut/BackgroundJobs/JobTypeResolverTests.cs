using AwesomeAssertions;
using Hangfire.Common;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Infrastructure.BackgroundJobs;

namespace Wayd.Infrastructure.Tests.Sut.BackgroundJobs;

public sealed class JobTypeResolverTests
{
    [Fact]
    public void Resolve_SyncTypeStoredUnderItsOldName_ReturnsTheCurrentType()
    {
        // Arrange
        const string storedName = "Wayd.Common.Application.Enums.SyncType, Wayd.Common.Application";

        // Act
        var type = JobTypeResolver.Resolve(storedName);

        // Assert
        type.Should().Be(typeof(SyncType));
    }

    [Fact]
    public void Resolve_SyncTypeStoredUnderItsCurrentName_ReturnsIt()
    {
        // Arrange - the form Hangfire writes today, which also shows the old name's form is the one it stored
        var storedName = TypeHelper.SimpleAssemblyTypeSerializer(typeof(SyncType));

        // Act
        var type = JobTypeResolver.Resolve(storedName);

        // Assert
        storedName.Should().Be("Wayd.Common.Domain.Enums.AppIntegrations.SyncType, Wayd.Common.Domain");
        type.Should().Be(typeof(SyncType));
    }

    [Fact]
    public void Resolve_TypeThatNeverMoved_FallsBackToHangfiresResolver()
    {
        // Arrange
        var storedName = TypeHelper.SimpleAssemblyTypeSerializer(typeof(CancellationToken));

        // Act
        var type = JobTypeResolver.Resolve(storedName);

        // Assert
        type.Should().Be(typeof(CancellationToken));
    }
}
