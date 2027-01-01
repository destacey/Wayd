using System.Data.Common;
using AwesomeAssertions;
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
