#:package Azure.Identity@1.21.0
#:package Microsoft.Data.SqlClient@7.1.2

// Creates the API's managed identity as db_owner, if it is not one already. Run by the deploy job
// after `azure/login`, from outside the repository so Directory.Packages.props does not apply.
// A SQL login cannot create an Entra user: the signed-in principal must be in the SQL server's
// Entra admin group. Entra can take a moment to show a new identity, and a paused serverless database to resume
// (40613), so login is retried.

using System.Text.RegularExpressions;
using Azure.Core;
using Azure.Identity;
using Microsoft.Data.SqlClient;

var server = Require("SQL_SERVER_FQDN");
var database = Require("SQL_DATABASE_NAME");
var identity = Require("API_IDENTITY_NAME");

if (!Regex.IsMatch(identity, @"^[A-Za-z][A-Za-z0-9-]{0,127}$"))
    throw new InvalidOperationException($"API identity name '{identity}' is not a SQL identifier this script will quote.");

var quoted = identity.Replace("]", "]]", StringComparison.Ordinal);
var literal = identity.Replace("'", "''", StringComparison.Ordinal);
var connectionString =
    $"Server=tcp:{server},1433;Initial Catalog={database};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;";

var credential = new AzureCliCredential();
SqlException? last = null;

for (var attempt = 1; attempt <= 6; attempt++)
{
    var token = await credential.GetTokenAsync(
        new TokenRequestContext(["https://database.windows.net/.default"]),
        CancellationToken.None);

    try
    {
        await using var connection = new SqlConnection(connectionString) { AccessToken = token.Token };
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'{literal}')
                CREATE USER [{quoted}] FROM EXTERNAL PROVIDER;
            IF IS_ROLEMEMBER(N'db_owner', N'{literal}') <> 1
                ALTER ROLE db_owner ADD MEMBER [{quoted}];
            """;
        await command.ExecuteNonQueryAsync();
        Console.WriteLine($"Database user [{identity}] is db_owner on {database}.");
        return;
    }
    catch (SqlException exception) when (exception.Number is 18456 or 40613 or 40615 or 33130 or 33134)
    {
        last = exception;
        Console.WriteLine($"Attempt {attempt} could not connect ({exception.Number}).");
        if (attempt < 6)
            await Task.Delay(TimeSpan.FromSeconds(10));
    }
}

throw new InvalidOperationException(
    "Could not create the API's database user. The deploy service principal must be a member of the SQL " +
    "server's Entra admin group, the identity must exist, and the database must be online. See .iac/wayd/README.md.",
    last);

static string Require(string name) =>
    Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"{name} is not set.");
