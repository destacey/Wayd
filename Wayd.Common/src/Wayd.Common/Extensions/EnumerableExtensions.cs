using Ardalis.GuardClauses;

namespace Wayd.Common.Extensions;

public static class EnumerableExtensions
{
    /// <summary>
    /// Splits a sequence into consecutive lists of <paramref name="batchSize"/> items, lazily; the last list
    /// holds the remainder and may be shorter. Throws when <paramref name="batchSize"/> is less than 1.
    /// </summary>
    public static IEnumerable<IList<T>> Batch<T>(this IEnumerable<T> source, int batchSize)
    {
        Guard.Against.Null(source);
        Guard.Against.OutOfRange(batchSize, nameof(batchSize), 1, int.MaxValue);

        List<T> list = new (batchSize);
        foreach (T item in source)
        {
            list.Add(item);
            if (list.Count == batchSize)
            {
                yield return list;
                list = new List<T>(batchSize);
            }
        }

        if (list.Count > 0)
        {
            yield return list;
        }
    }

    /// <summary>Whether the sequence is non-null and has at least one item.</summary>
    public static bool NotNullAndAny<T>(this IEnumerable<T>? source)
    {
        return source is not null && source.Any();
    }
}
