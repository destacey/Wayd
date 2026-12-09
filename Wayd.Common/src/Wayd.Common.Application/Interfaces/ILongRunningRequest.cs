namespace Wayd.Common.Application.Interfaces;

/// <summary>
/// Marks a command or query expected to run long, so the <see cref="Behaviors.PerformanceBehavior"/> slow-message
/// warning skips it.
/// </summary>
public interface ILongRunningRequest
{
}
