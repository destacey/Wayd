namespace Wayd.Common.Application.Interfaces.ExternalWork;

/// <summary>
/// Thrown from <see cref="ExternalWorkItemsRead.Batches"/> when the external system refuses a batch part way through a
/// read. Its message is the system's own reason, fit to show an admin as the sync step's failure.
/// </summary>
public sealed class ExternalWorkItemsReadException(string message, Exception innerException) : Exception(message, innerException);
