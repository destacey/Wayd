using System.Data.Common;
using AwesomeAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Wayd.Tests.Containers;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// A fixture whose migration fails takes its whole suite with it, so the failure has to name the statement behind it.
/// </summary>
public sealed class TestMigrationsTests
{
    [Fact]
    public async Task Apply_WhenAStatementFails_ReportsTheStatementAndItsError()
    {
        // Arrange
        await using var database = await SqlServerTestDatabase.Create("test-migrations", TestContext.Current.CancellationToken);
        await using var context = new FailingContext(database.ConnectionString);

        // Act
        var apply = () => TestMigrations.Apply(context, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        await apply.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*{FailingMigration.Error}*{FailingMigration.Statement}*");
    }

    [Fact]
    public async Task Apply_WhenTheFailureLeavesTheConnectionOpen_StillReportsTheStatementAndItsError()
    {
        // Arrange
        await using var database = await SqlServerTestDatabase.Create("test-migrations", TestContext.Current.CancellationToken);
        await using var context = new FailingContext(database.ConnectionString, new LeaveConnectionOpen());

        // Act
        var apply = () => TestMigrations.Apply(context, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        await apply.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*{FailingMigration.Error}*{FailingMigration.Statement}*");
    }

    [Fact]
    public async Task Apply_WhenACommitFailsAndLosesTheConnection_ReportsTheCommit()
    {
        // Arrange
        await using var database = await SqlServerTestDatabase.Create("test-migrations", TestContext.Current.CancellationToken);
        var failCommit = new LoseConnectionOnCommit();
        await using var context = new CommittingContext(database.ConnectionString, failCommit);

        // Act
        var apply = () => TestMigrations.Apply(context, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        await apply.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*transaction commit*{LoseConnectionOnCommit.Error}*not currently held*during migration 1: {nameof(CommittingMigration)}*Connection:*opened*");
        failCommit.ConnectTimeout.Should().Be((int)TestMigrations.CommandTimeout.TotalSeconds, "SqlClient gives a commit the connect timeout");
    }

    [Fact]
    public async Task Apply_WhenEfGotPastAFailedConnection_ReportsTheStatementThatFailedLater()
    {
        // Arrange
        await using var database = await SqlServerTestDatabase.Create("test-migrations", TestContext.Current.CancellationToken);
        // EF finds out that a database is missing by failing to connect to it, then creates it.
        var missing = new SqlConnectionStringBuilder(database.ServerConnectionString) { InitialCatalog = $"{database.Name}-missing" };
        await using var context = new FailingContext(missing.ConnectionString);

        try
        {
            // Act
            var apply = () => TestMigrations.Apply(context, cancellationToken: TestContext.Current.CancellationToken);

            // Assert
            await apply.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage($"*a command, ran*{FailingMigration.Error}*Connection:*failed: Cannot open database*");
        }
        finally
        {
            await context.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task Apply_WhenCancelledAtACommit_ThrowsTheCancellation()
    {
        // Arrange
        await using var database = await SqlServerTestDatabase.Create("test-migrations", TestContext.Current.CancellationToken);
        await using var context = new CommittingContext(database.ConnectionString, new CancelCommit());

        // Act
        var apply = () => TestMigrations.Apply(context, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        await apply.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>Cancels a commit as it starts.</summary>
    private sealed class CancelCommit : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            throw new OperationCanceledException();
    }

    private sealed class CommittingContext(string connectionString, params IInterceptor[] interceptors) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder
                .UseSqlServer(connectionString, sql => sql.MigrationsAssembly(typeof(CommittingMigration).Assembly.FullName))
                .AddInterceptors(interceptors);
    }

    /// <summary>Does to a commit what a stalled engine does: closes the connection, losing EF's lock, and throws.</summary>
    private sealed class LoseConnectionOnCommit : DbTransactionInterceptor
    {
        public const string Error = "the commit's own error";

        private bool _historyTableCreated;

        /// <summary>The connect timeout of the connection the migration committed on.</summary>
        public int? ConnectTimeout { get; private set; }

        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            // EF's first commit creates its history table, before any migration.
            if (!_historyTableCreated)
            {
                _historyTableCreated = true;
                return result;
            }

            var connection = transaction.Connection!;
            ConnectTimeout = connection.ConnectionTimeout;
            await connection.CloseAsync();
            throw new TimeoutException(Error);
        }
    }

    [DbContext(typeof(CommittingContext))]
    [Migration("20260101000000_Committing")]
    private sealed class CommittingMigration : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("SELECT 1;");
    }

    private sealed class FailingContext(string connectionString, params IInterceptor[] interceptors) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder
                .UseSqlServer(connectionString, sql => sql.MigrationsAssembly(typeof(FailingMigration).Assembly.FullName))
                .AddInterceptors(interceptors);
    }

    /// <summary>Opens the connection twice when a command fails, so one close does not close it.</summary>
    private sealed class LeaveConnectionOpen : DbCommandInterceptor
    {
        public override async Task CommandFailedAsync(DbCommand command, CommandErrorEventData eventData, CancellationToken cancellationToken = default)
        {
            await eventData.Context!.Database.OpenConnectionAsync(cancellationToken);
            await eventData.Context.Database.OpenConnectionAsync(cancellationToken);
        }
    }

    [DbContext(typeof(FailingContext))]
    [Migration("20260101000000_Failing")]
    private sealed class FailingMigration : Migration
    {
        public const string Error = "the migration's own error";
        public const string Statement = "THROW 50001, N'the migration''s own error', 1;";

        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Statement);
    }
}
