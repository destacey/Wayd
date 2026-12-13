namespace Wayd.Integrations.AzureDevOps.Models.WorkItems;

internal sealed record WiqlResponse
{
    public required string QueryType { get; set; }
    public required string QueryResultType { get; set; }
    public DateTimeOffset? AsOf { get; set; }
    public required IList<WiqlWorkItemResponse> WorkItems { get; set; } = [];
}
