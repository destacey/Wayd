using AwesomeAssertions;
using Microsoft.Data.SqlClient;

namespace Wayd.Infrastructure.Tests.Sut.Persistence;

/// <summary>
/// The reference deployment connects to SQL as its managed identity, while development and every other test use a
/// SQL login, so only this test notices when SqlClient can no longer sign in that way.
/// </summary>
public sealed class ManagedIdentitySqlAuthenticationTests
{
    [Fact]
    public void GetProvider_ForAManagedIdentity_FindsOneThatSupportsIt()
    {
        // Arrange
        var method = new SqlConnectionStringBuilder("Authentication=Active Directory Managed Identity").Authentication;

        // Act
        var provider = SqlAuthenticationProvider.GetProvider(method);

        // Assert
        provider.Should().NotBeNull("SqlClient loads it from Microsoft.Data.SqlClient.Extensions.Azure");
        provider!.IsSupported(method).Should().BeTrue();
    }
}
