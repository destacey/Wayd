using Wayd.Tests.Shared.Data;
using Wayd.Work.Domain.Models;
using NodaTime;
using Wayd.TestData.Core;

namespace Wayd.Work.Domain.Tests.Data;

public class WorkTypeHierarchyFaker : PrivateConstructorFaker<WorkTypeHierarchy>
{
    public WorkTypeHierarchyFaker(Instant? timestamp = null)
    {
        var ts = timestamp ?? SystemClock.Instance.GetCurrentInstant();

        RuleFor(x => x.Id, 1); // WorkTypeHierarchy typically has Id = 1 as it's a singleton

        // Builds a bare hierarchy with no levels; WithTimestamp builds one through Initialize, which adds
        // the default levels.
        FinishWith((f, hierarchy) =>
        {
        });
    }
}

public static class WorkTypeHierarchyFakerExtensions
{
    public static WorkTypeHierarchyFaker WithTimestamp(this WorkTypeHierarchyFaker faker, Instant timestamp)
    {
        // Initialize is the hierarchy's factory: it takes the timestamp and sets up the default levels.
        faker.CustomInstantiator(f => WorkTypeHierarchy.Initialize(timestamp));
        return faker;
    }
}
