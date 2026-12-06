using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Wayd.Tests.Containers;
using Wayd.Web.Api.IntegrationTests.Infrastructure;

namespace Wayd.Web.Api.IntegrationTests.Sut;

/// <summary>
/// First-run setup behind a load balancer: two hosts on one empty database must accept the same setup token, and
/// once one has created the first administrator the other must refuse a second.
/// </summary>
/// <remarks>
/// The collection's database already has users, so these hosts get a database of their own. The token a host issues
/// is only written to the log, which Serilog keeps from the test; the test replaces its stored hash with one for a
/// token it knows, which is what every host validates against.
/// </remarks>
[Collection(SqlServerApiTestCollection.Name)]
public sealed class FirstRunSetupTests(WaydSqlServerApiFactory factory)
{
    private const string Token = "first-run-setup-integration-test-token";

    private readonly WaydSqlServerApiFactory _factory = factory;

    [Fact]
    public async Task TwoHosts_AcceptTheSameToken_AndASecondSetupIsRefused()
    {
        // Arrange — booted one after the other, so only one of them applies the migrations.
        var ct = TestContext.Current.CancellationToken;
        await using var database = await SqlServerTestDatabase.Create("setup", ct);
        await using var first = OnDatabase(database.ConnectionString);
        using var firstClient = first.CreateClient();
        await using var second = OnDatabase(database.ConnectionString);
        using var secondClient = second.CreateClient();
        await ReplaceStoredToken(database.ConnectionString, ct);

        // Act
        using var wrongToken = await Setup(firstClient, "not-the-token", "first@acme.example", ct);
        using var refusedAccount = await Setup(firstClient, Token, "first@acme.example", ct, password: "weak");
        using var accepted = await Setup(secondClient, Token, "first@acme.example", ct);
        using var again = await Setup(firstClient, Token, "second@acme.example", ct);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, wrongToken.StatusCode);
        Assert.Contains("Invalid setup token", await wrongToken.Content.ReadAsStringAsync(ct));

        // Past the token check on the first host: the token was accepted, the password was not.
        Assert.Equal(HttpStatusCode.BadRequest, refusedAccount.StatusCode);
        Assert.DoesNotContain("Invalid setup token", await refusedAccount.Content.ReadAsStringAsync(ct));

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(1, await Count(database.ConnectionString, "[Identity].[Users]", ct));
        Assert.Equal(0, await Count(database.ConnectionString, "[Identity].[BootstrapTokens]", ct));
    }

    private WebApplicationFactory<Program> OnDatabase(string connectionString) =>
        _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("DatabaseSettings:ConnectionString", connectionString);
            builder.UseSetting("HangfireSettings:Storage:ConnectionString", connectionString);
        });

    private static Task<HttpResponseMessage> Setup(HttpClient client, string token, string email, CancellationToken cancellationToken, string password = "Password123!") =>
        client.PostAsJsonAsync("/api/auth/setup", new
        {
            token,
            firstName = "First",
            lastName = "Admin",
            email,
            password,
        }, cancellationToken);

    private static async Task ReplaceStoredToken(string connectionString, CancellationToken cancellationToken)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Token)));

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE [Identity].[BootstrapTokens] SET [TokenHash] = @hash;";
        command.Parameters.AddWithValue("@hash", hash);
        var updated = await command.ExecuteNonQueryAsync(cancellationToken);
        Assert.Equal(1, updated);
    }

    private static async Task<int> Count(string connectionString, string table, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {table};";
        return (int)(await command.ExecuteScalarAsync(cancellationToken))!;
    }
}
