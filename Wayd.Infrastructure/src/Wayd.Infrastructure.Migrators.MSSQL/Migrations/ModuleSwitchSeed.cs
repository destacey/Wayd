using System.Text;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations;

/// <summary>
/// How the migration that introduces a module seeds it on an instance that existed before the module did: what data
/// counts as the instance already using it.
/// </summary>
/// <param name="Name">The module's key, as <see cref="Modules.Names"/> has it.</param>
/// <param name="FormerFlag">
/// The feature flag that switched the module before it was a module. When the instance has that flag, the module
/// takes the flag's state and the data is not consulted.
/// </param>
/// <param name="DataThatCounts">
/// T-SQL queries, each returning a row when the instance holds data of the module (<c>SELECT 1 FROM
/// [Planning].[PlanningIntervals]</c>). The module is seeded on when any of them returns one.
/// </param>
/// <param name="RequiredModules">
/// Every module it requires, the requirements of those included. A module seeded on turns each of them on, so the
/// seeded states never break a requirement.
/// </param>
/// <remarks>
/// Every literal is written into the migration and never read from <see cref="Modules"/>, because a migration must
/// do on every database what it did on the first: a later change to a module's declaration cannot reach back.
/// </remarks>
public sealed record ModuleSwitchSeed(
    string Name,
    string? FormerFlag = null,
    IReadOnlyList<string>? DataThatCounts = null,
    IReadOnlyList<string>? RequiredModules = null)
{
    // SystemUser.Id, frozen here: a migration must keep writing what it wrote when it shipped.
    private const string SystemUserId = "11111111-1111-1111-1111-111111111111";

    /// <summary>
    /// The T-SQL that stores a switch for each of <paramref name="seeds"/> that has none, on an instance that already
    /// has users; a new instance gets none here, and the startup seeder stores its modules off.
    /// </summary>
    /// <remarks>
    /// Each module is on when its former flag was on, or, with no such flag, when any of its data exists. A module
    /// seeded on then turns on what it requires: another of the seeds, or a switch an earlier migration stored. Each
    /// switch stored is recorded in the activity log as the <c>ModuleSwitchSeededEvent</c> a live seed raises, and
    /// each stored switch turned on as a <c>ModuleTurnedOnEvent</c>, both by the system. The payloads are written by
    /// hand at their 1.0 shape and must read back as the serializer writes them; <c>ModuleSwitchSeedTests</c> compares
    /// them with <c>ActivityLogEntryFactory</c>'s. A module that already has a switch is left alone, so a second run
    /// writes nothing.
    /// </remarks>
    public static string Sql(params ModuleSwitchSeed[] seeds)
    {
        var sql = new StringBuilder();
        sql.AppendLine("""
            IF EXISTS (SELECT 1 FROM [Identity].[Users])
            BEGIN
                DECLARE @Now datetime2(7) = SYSUTCDATETIME();
                DECLARE @Seeded TABLE ([Id] uniqueidentifier, [Name] nvarchar(64), [IsEnabled] bit, [EventId] uniqueidentifier);
                DECLARE @TurnedOn TABLE ([Id] uniqueidentifier, [Name] nvarchar(64), [EventId] uniqueidentifier);
            """);

        foreach (var seed in seeds)
        {
            var name = Literal(seed.Name);
            var data = seed.DataThatCounts is { Count: > 0 }
                ? string.Join(" OR ", seed.DataThatCounts.Select(q => $"EXISTS ({q})"))
                : "1 = 0";
            var state = seed.FormerFlag is null
                ? $"CASE WHEN {data} THEN 1 ELSE 0 END"
                : $"""
                   CASE
                       WHEN EXISTS (SELECT 1 FROM [FeatureManagement].[FeatureFlags] WHERE [Name] = {Literal(seed.FormerFlag)})
                           THEN (SELECT TOP (1) CAST([IsEnabled] AS int) FROM [FeatureManagement].[FeatureFlags] WHERE [Name] = {Literal(seed.FormerFlag)})
                       WHEN {data} THEN 1
                       ELSE 0
                   END
                   """;

            sql.AppendLine($"""
                IF NOT EXISTS (SELECT 1 FROM [FeatureManagement].[ModuleSwitches] WHERE [Name] = {name})
                    INSERT INTO @Seeded VALUES ('{ModuleSwitch.IdFor(seed.Name)}', {name}, CAST({state} AS bit), NEWID());
                """);
        }

        foreach (var (module, required) in Requirements(seeds))
        {
            var isOn = $"EXISTS (SELECT 1 FROM @Seeded WHERE [Name] = {Literal(module)} AND [IsEnabled] = 1)";
            sql.AppendLine($"""
                IF {isOn}
                BEGIN
                    UPDATE @Seeded SET [IsEnabled] = 1 WHERE [Name] = {Literal(required)};
                    INSERT INTO @TurnedOn
                    SELECT s.[Id], s.[Name], NEWID() FROM [FeatureManagement].[ModuleSwitches] s
                    WHERE s.[Name] = {Literal(required)} AND s.[IsEnabled] = 0
                        AND NOT EXISTS (SELECT 1 FROM @TurnedOn t WHERE t.[Id] = s.[Id]);
                END
                """);
        }

        sql.AppendLine($$"""
                INSERT INTO [FeatureManagement].[ModuleSwitches]
                    ([Id], [Name], [IsEnabled], [SystemCreated], [SystemCreatedBy], [SystemLastModified], [SystemLastModifiedBy])
                SELECT [Id], [Name], [IsEnabled], @Now, '{{SystemUserId}}', @Now, '{{SystemUserId}}' FROM @Seeded;

                UPDATE s SET [IsEnabled] = 1, [SystemLastModified] = @Now, [SystemLastModifiedBy] = '{{SystemUserId}}'
                FROM [FeatureManagement].[ModuleSwitches] s INNER JOIN @TurnedOn t ON t.[Id] = s.[Id];

                INSERT INTO [App].[ActivityLogs]
                (
                    [EventId], [EventType], [Category], [EventVersion], [DomainArea], [AggregateType], [AggregateId],
                    [ActorKind], [UserId], [EmployeeId], [Timestamp], [Ordinal], [CorrelationId], [Payload], [Summary]
                )
                SELECT
                    [EventId], 'ModuleSwitchSeededEvent', 'Created', '1.0', 'App', 'ModuleSwitch', [Id],
                    'System', '{{SystemUserId}}', NULL, @Now, 0, NULL,
                    {{Payload("[Id]", "[Name]", "[EventId]", ",\"isEnabled\":' + CASE [IsEnabled] WHEN 1 THEN N'true' ELSE N'false' END + N'")}},
                    N'Module Switch Seeded'
                FROM @Seeded
                UNION ALL
                SELECT
                    [EventId], 'ModuleTurnedOnEvent', 'StateChanged', '1.0', 'App', 'ModuleSwitch', [Id],
                    'System', '{{SystemUserId}}', NULL, @Now, 0, NULL,
                    {{Payload("[Id]", "[Name]", "[EventId]", "")}},
                    N'Module Turned On on Module Switch'
                FROM @TurnedOn;
            END
            """);
        return sql.ToString();
    }

    private static IEnumerable<(string Module, string Required)> Requirements(IEnumerable<ModuleSwitchSeed> seeds) =>
        seeds.SelectMany(s => (s.RequiredModules ?? []).Select(r => (s.Name, r)));

    /// <summary>
    /// The JSON an event of a module switch serializes to, built from row columns. <paramref name="extra"/> is spliced
    /// in after the name, written as the inside of an N'' literal.
    /// </summary>
    private static string Payload(string id, string name, string eventId, string extra) =>
        $$"""
        CAST(N'{"id":"' AS nvarchar(max)) + LOWER(CONVERT(nvarchar(36), {{id}}))
            + N'","name":"' + STRING_ESCAPE({{name}}, 'json') + N'"{{extra}}'
            + N',"timestamp":"' + {{Iso("@Now")}} + N'"'
            + N',"eventId":"' + LOWER(CONVERT(nvarchar(36), {{eventId}})) + N'"'
            + N',"actor":{"kind":"system","userId":"{{SystemUserId}}","employeeId":null}'
            + N',"eventVersion":"1.0"}'
        """;

    /// <summary>NodaTime's ExtendedIso pattern: trailing zeros trimmed from the fraction, which disappears with them.</summary>
    private static string Iso(string expression)
    {
        var raw = $"CONVERT(varchar(27), {expression}, 126)";
        var fraction = $"SUBSTRING({raw}, CHARINDEX('.', {raw}) + 1, 7)";
        return $"""
            (CASE WHEN CHARINDEX('.', {raw}) = 0 THEN {raw}
                  WHEN {fraction} NOT LIKE '%[1-9]%' THEN LEFT({raw}, CHARINDEX('.', {raw}) - 1)
                  ELSE LEFT({raw}, CHARINDEX('.', {raw})) + LEFT({fraction}, LEN({fraction}) - PATINDEX('%[^0]%', REVERSE({fraction})) + 1)
             END + 'Z')
            """;
    }

    private static string Literal(string value) => $"N'{value.Replace("'", "''", StringComparison.Ordinal)}'";
}
