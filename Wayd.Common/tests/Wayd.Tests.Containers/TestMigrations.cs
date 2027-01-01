using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Wayd.Tests.Containers;

/// <summary>
/// Migrates a fixture's database from nothing, the way every integration suite builds its schema.
/// </summary>
/// <remarks>
/// Suites migrate their databases side by side on one engine, where a statement can take far longer than it does
/// alone, so the command timeout is raised from SqlClient's 30 seconds for the migration. When the session holding
/// EF's migration lock is lost, EF throws the lock's release error ("not currently held", issue #1649) in place of
/// what lost it; a failure is therefore reported as the first command that failed.
/// </remarks>
public static class TestMigrations
{
    /// <summary>
    /// How long one migration statement may run. Below the test run's hang-dump timeout, so a statement that truly
    /// hangs still fails with its own error rather than a dump.
    /// </summary>
    public static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(3);

    /// <summary>
    /// Applies the migrations to <paramref name="context"/>'s database, up to <paramref name="targetMigration"/>, or
    /// all of them when it is <see langword="null"/>.
    /// </summary>
    /// <param name="context">A context on the database to migrate. Its command timeout is restored afterwards.</param>
    /// <param name="targetMigration">The last migration to apply, by its full id; <see langword="null"/> for all.</param>
    /// <param name="cancellationToken">Cancels the migration.</param>
    /// <exception cref="InvalidOperationException">
    /// A migration command failed. The message names the first that did, and its error is the inner exception.
    /// </exception>
    public static async Task Apply(DbContext context, string? targetMigration = null, CancellationToken cancellationToken = default)
    {
        using var firstError = new FirstCommandError(context);
        var previousTimeout = context.Database.GetCommandTimeout();
        var previousConnectionString = context.Database.GetConnectionString();
        context.Database.SetCommandTimeout(CommandTimeout);
        // EF holds its migration lock on the session, and SqlClient's idle-connection resiliency silently reconnects
        // a broken connection on a new session that does not hold it. The migration then finishes and only the
        // lock's release fails, naming nothing. Without the reconnect, the command that meets the broken session fails.
        context.Database.SetConnectionString(
            new SqlConnectionStringBuilder(previousConnectionString) { ConnectRetryCount = 0 }.ConnectionString);
        try
        {
            await context.Database.MigrateAsync(targetMigration, cancellationToken);
        }
        catch (Exception ex) when (firstError.Error is { } first)
        {
            throw new InvalidOperationException(
                $"Migrating database '{context.Database.GetDbConnection().Database}' failed. The first command to fail ran for "
                + $"{first.Duration.TotalSeconds:F1}s and threw {first.Exception.GetType().Name}: {first.Exception.Message}"
                + $"{Environment.NewLine}Command:{Environment.NewLine}{first.Command.CommandText}"
                + (ReferenceEquals(first.Exception, ex) ? "" : $"{Environment.NewLine}EF then threw {ex.GetType().Name}: {ex.Message}"),
                first.Exception);
        }
        finally
        {
            context.Database.SetCommandTimeout(previousTimeout);
            // A failed migration can leave the connection open, and changing an open connection's string throws, which
            // would replace the migration's own error. EF's CloseConnectionAsync only undoes one open, so it can leave
            // the connection open too.
            await context.Database.GetDbConnection().CloseAsync();
            context.Database.SetConnectionString(previousConnectionString);
        }
    }

    /// <summary>
    /// Records the first command error EF reports for one context, from its diagnostic events, which need no change to
    /// the context's options.
    /// </summary>
    private sealed class FirstCommandError : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private readonly DbContext _context;
        private readonly IDisposable _allListeners;
        private readonly List<IDisposable> _subscriptions = [];
        private CommandErrorEventData? _error;

        public FirstCommandError(DbContext context)
        {
            _context = context;
            _allListeners = DiagnosticListener.AllListeners.Subscribe(this);
        }

        /// <summary>The first command error on the context, or <see langword="null"/> if none failed.</summary>
        public CommandErrorEventData? Error => Volatile.Read(ref _error);

        /// <summary>Subscribes to EF's listener, for command errors only.</summary>
        public void OnNext(DiagnosticListener listener)
        {
            if (listener.Name != DbLoggerCategory.Name)
                return;

            lock (_subscriptions)
                _subscriptions.Add(listener.Subscribe(this, name => name == RelationalEventId.CommandError.Name));
        }

        /// <summary>Keeps a command error if it is this context's first; other contexts' are ignored.</summary>
        public void OnNext(KeyValuePair<string, object?> value)
        {
            if (value.Value is CommandErrorEventData data && ReferenceEquals(data.Context, _context))
                Interlocked.CompareExchange(ref _error, data, null);
        }

        /// <inheritdoc />
        public void OnCompleted() { }

        /// <inheritdoc />
        public void OnError(Exception error) { }

        /// <summary>Stops listening.</summary>
        public void Dispose()
        {
            _allListeners.Dispose();
            lock (_subscriptions)
            {
                foreach (var subscription in _subscriptions)
                    subscription.Dispose();
                _subscriptions.Clear();
            }
        }
    }
}
