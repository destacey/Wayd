namespace Wayd.Integrations.AzureDevOps.Tests.Support;

/// <summary>
/// A clock fixed at <paramref name="utcNow"/> whose waits end at once and are recorded, so a test can
/// assert how long code would have waited without waiting.
/// </summary>
internal sealed class RecordingTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    private readonly Lock _lock = new();
    private readonly List<TimeSpan> _waits = [];

    /// <summary>Every wait requested, in order.</summary>
    public IReadOnlyList<TimeSpan> Waits
    {
        get
        {
            lock (_lock)
                return [.. _waits];
        }
    }

    public override DateTimeOffset GetUtcNow() => utcNow;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        lock (_lock)
            _waits.Add(dueTime);

        // Fired on the thread pool: Task.Delay is still storing the timer when CreateTimer returns.
        ThreadPool.QueueUserWorkItem(_ => callback(state));
        return new NoOpTimer();
    }

    private sealed class NoOpTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
