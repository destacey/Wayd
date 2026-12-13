using Wayd.Common.Application.Interfaces.ExternalWork;

namespace Wayd.Work.IntegrationTests.Infrastructure;

/// <summary>Sends external work items to the sync as a source does, a batch at a time.</summary>
public static class ExternalWorkItemBatches
{
    /// <summary>The single batch holding <paramref name="workItem"/>.</summary>
    public static IAsyncEnumerable<IReadOnlyList<IExternalWorkItem>> OneBatch(IExternalWorkItem workItem) =>
        new IReadOnlyList<IExternalWorkItem>[] { [workItem] }.ToAsyncEnumerable();
}
