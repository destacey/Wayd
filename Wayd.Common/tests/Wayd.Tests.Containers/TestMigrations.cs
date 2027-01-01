using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Wayd.Tests.Containers;

/// <summary>
/// Migrates a fixture's database from nothing, the way every integration suite builds its schema.
/// </summary>
/// <remarks>
/// Suites migrate their databases side by side on one engine, where a statement can take far longer than it does
/// alone, so the command timeout is raised from SqlClient's 30 seconds for the migration. When the session holding
/// EF's migration lock is lost, EF throws the lock's release error ("not currently held", issue #1649) in place of
/// what lost it; a failure is therefore reported as the first command, commit or connection attempt that failed.
/// </remarks>
public static class TestMigrations
{
    /// <summary>
    /// How long one migration statement or commit may run. On an engine that stays stalled a failure takes this twice,
    /// because EF then reconnects to release its lock, so a whole migration plus two of these must fit within the test
    /// run's hang-dump timeout for the failure to be reported rather than dumped.
    /// </summary>
    public static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Applies the migrations to <paramref name="context"/>'s database, up to <paramref name="targetMigration"/>, or
    /// all of them when it is <see langword="null"/>.
    /// </summary>
    /// <param name="context">A context on the database to migrate. Its command timeout is restored afterwards.</param>
    /// <param name="targetMigration">The last migration to apply, by its full id; <see langword="null"/> for all.</param>
    /// <param name="cancellationToken">Cancels the migration.</param>
    /// <exception cref="InvalidOperationException">
    /// A command, a transaction or a connection attempt failed. The message names the first that did and how the
    /// migration had gone until then, and its error is the inner exception.
    /// </exception>
    public static async Task Apply(DbContext context, string? targetMigration = null, CancellationToken cancellationToken = default)
    {
        using var log = new MigrationLog(context);
        var previousTimeout = context.Database.GetCommandTimeout();
        var previousConnectionString = context.Database.GetConnectionString();
        context.Database.SetCommandTimeout(CommandTimeout);
        // EF holds its migration lock on the session, and SqlClient's idle-connection resiliency silently reconnects
        // a broken connection on a new session that does not hold it. The migration then finishes and only the
        // lock's release fails, naming nothing. Without the reconnect, the command that meets the broken session fails.
        // SqlClient gives a commit the connect timeout, not the command timeout. At the default 15 seconds, a commit on
        // a stalled engine closes the connection, which loses the lock the same way.
        context.Database.SetConnectionString(
            new SqlConnectionStringBuilder(previousConnectionString)
            {
                ConnectRetryCount = 0,
                ConnectTimeout = (int)CommandTimeout.TotalSeconds,
            }.ConnectionString);
        try
        {
            await context.Database.MigrateAsync(targetMigration, cancellationToken);
        }
        catch (Exception ex) when (log.Error is { } first)
        {
            throw new InvalidOperationException(
                $"Migrating database '{context.Database.GetDbConnection().Database}' failed. The first operation to fail, a {first.Operation}, ran for "
                + $"{first.Duration.TotalSeconds:F1}s and threw {first.Exception.GetType().Name}: {first.Exception.Message}"
                + (first.CommandText is null ? "" : $"{Environment.NewLine}Command:{Environment.NewLine}{first.CommandText}")
                + (ReferenceEquals(first.Exception, ex) ? "" : $"{Environment.NewLine}EF then threw {ex.GetType().Name}: {ex.Message}")
                + $"{Environment.NewLine}{log.Describe()}",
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

    /// <summary>A database operation that failed during a migration.</summary>
    /// <param name="Operation">What failed: a command, a connection attempt, or a transaction's commit or rollback.</param>
    /// <param name="CommandText">The failed command's SQL; <see langword="null"/> for the other operations.</param>
    /// <param name="Duration">How long it ran before failing.</param>
    /// <param name="Exception">The error it threw.</param>
    private sealed record FailedOperation(string Operation, string? CommandText, TimeSpan Duration, Exception Exception);

    /// <summary>
    /// Records how one context's migration goes, from EF's diagnostic events, which need no change to the context's
    /// options: the first operation to fail, the migration under way, the slowest operations, and each time the
    /// connection opened or closed.
    /// </summary>
    private sealed class MigrationLog : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private const int SlowestKept = 5;

        private static readonly HashSet<string?> Recorded =
        [
            RelationalEventId.CommandError.Name, RelationalEventId.TransactionError.Name, RelationalEventId.ConnectionError.Name,
            RelationalEventId.CommandExecuted.Name, RelationalEventId.TransactionCommitted.Name,
            RelationalEventId.ConnectionOpened.Name, RelationalEventId.ConnectionClosed.Name,
            RelationalEventId.MigrationApplying.Name,
        ];

        private readonly DbContext _context;
        private readonly IMigrator _migrator;
        private readonly long _started = Stopwatch.GetTimestamp();
        private readonly Lock _gate = new();
        private readonly List<(TimeSpan Duration, string Description)> _slowest = [];
        private readonly List<string> _connection = [];
        private string? _migration;
        private int _migrations;
        private readonly IDisposable _allListeners;
        private readonly List<IDisposable> _subscriptions = [];
        private FailedOperation? _error;
        private bool _errorIsConnection;

        public MigrationLog(DbContext context)
        {
            _context = context;
            _migrator = context.GetService<IMigrator>();
            _allListeners = DiagnosticListener.AllListeners.Subscribe(this);
        }

        /// <summary>
        /// The first operation on the context to fail, or <see langword="null"/> if none did. Leaves out a cancelled one,
        /// and a failed connection attempt that a later command got past, such as EF's check that the database exists.
        /// </summary>
        public FailedOperation? Error
        {
            get
            {
                lock (_gate)
                    return _error;
            }
        }

        /// <summary>Subscribes to EF's listener, for the recorded events only.</summary>
        public void OnNext(DiagnosticListener listener)
        {
            if (listener.Name != DbLoggerCategory.Name)
                return;

            lock (_subscriptions)
                _subscriptions.Add(listener.Subscribe(this, name => Recorded.Contains(name)));
        }

        /// <summary>The migration's progress so far, as lines for a failure message.</summary>
        public string Describe()
        {
            lock (_gate)
            {
                return string.Join(Environment.NewLine,
                [
                    $"Failed {Elapsed()} in, during migration {_migrations}: {_migration ?? "(none started)"}",
                    "Slowest operations:",
                    .. _slowest.Select(o => $"  {o.Duration.TotalSeconds:F1}s {o.Description}"),
                    "Connection:",
                    .. _connection.Select(c => $"  {c}"),
                ]);
            }
        }

        /// <summary>Records an event of this context; other contexts' are ignored.</summary>
        public void OnNext(KeyValuePair<string, object?> value)
        {
            // A migration event names its migrator, not its context.
            if (value.Value is MigrationEventData applying && ReferenceEquals(applying.Migrator, _migrator))
            {
                lock (_gate)
                {
                    _migration = applying.Migration.GetType().Name;
                    _migrations++;
                }
                return;
            }

            if (value.Value is not DbContextEventData data || !ReferenceEquals(data.Context, _context))
                return;

            lock (_gate)
            {
                // The error types derive from the completed ones, so they come first.
                switch (data)
                {
                    case CommandErrorEventData command:
                        KeepIfSlow(command.Duration, $"{FirstLine(command.Command.CommandText)} (failed)");
                        KeepIfFirst("command", command.Command.CommandText, command.Duration, command.Exception);
                        break;
                    case TransactionErrorEventData transaction:
                        var action = $"transaction {transaction.Action.ToLowerInvariant()}";
                        KeepIfSlow(transaction.Duration, $"{action} (failed)");
                        KeepIfFirst(action, null, transaction.Duration, transaction.Exception);
                        break;
                    case ConnectionErrorEventData connection:
                        _connection.Add($"{Elapsed()} failed: {connection.Exception.Message}");
                        KeepIfFirst("connection attempt", null, connection.Duration, connection.Exception);
                        break;
                    case CommandExecutedEventData command:
                        KeepIfSlow(command.Duration, FirstLine(command.Command.CommandText));
                        if (_errorIsConnection)
                            (_error, _errorIsConnection) = (null, false);
                        break;
                    case TransactionEndEventData transaction:
                        KeepIfSlow(transaction.Duration, "transaction commit");
                        break;
                    case ConnectionEndEventData:
                        _connection.Add($"{Elapsed()} {(value.Key == RelationalEventId.ConnectionOpened.Name ? "opened" : "closed")}");
                        break;
                }
            }
        }

        private string Elapsed() => $"{Stopwatch.GetElapsedTime(_started).TotalSeconds:F1}s";

        private void KeepIfFirst(string operation, string? commandText, TimeSpan duration, Exception exception)
        {
            if (_error is not null || exception is OperationCanceledException)
                return;

            _error = new FailedOperation(operation, commandText, duration, exception);
            _errorIsConnection = operation == "connection attempt";
        }

        private void KeepIfSlow(TimeSpan duration, string description)
        {
            _slowest.Add((duration, $"{description} (in {_migration ?? "set-up"})"));
            _slowest.Sort((a, b) => b.Duration.CompareTo(a.Duration));
            if (_slowest.Count > SlowestKept)
                _slowest.RemoveAt(SlowestKept);
        }

        private static string FirstLine(string sql)
        {
            var line = sql.AsSpan().TrimStart();
            var end = line.IndexOfAny('\r', '\n');
            line = end < 0 ? line : line[..end];
            return line.Length > 100 ? $"{line[..100]}..." : line.ToString();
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
