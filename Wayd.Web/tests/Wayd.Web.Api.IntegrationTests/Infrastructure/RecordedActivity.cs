using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wayd.Common.Application.Persistence;

namespace Wayd.Web.Api.IntegrationTests.Infrastructure;

/// <summary>Reads back the activity a record's saves stored.</summary>
internal static class RecordedActivity
{
    /// <summary>
    /// The events stored for a record, oldest first in the order its activity lists them, each with the record key
    /// its payload carries.
    /// </summary>
    public static async Task<IReadOnlyList<(string EventType, int Key)>> Of(IServiceScope scope, Guid aggregateId)
    {
        var entries = await scope.ServiceProvider.GetRequiredService<IActivityLogDbContext>().ActivityLogs
            .AsNoTracking()
            .Where(a => a.AggregateId == aggregateId)
            .OrderBy(a => a.Timestamp)
            .ThenBy(a => a.Ordinal)
            .Select(a => new { a.EventType, a.Payload })
            .ToListAsync(TestContext.Current.CancellationToken);

        return [.. entries.Select(e =>
        {
            using var payload = JsonDocument.Parse(e.Payload);
            return (e.EventType, payload.RootElement.GetProperty("key").GetInt32());
        })];
    }
}
