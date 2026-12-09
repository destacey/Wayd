using Microsoft.EntityFrameworkCore;

namespace Wayd.Tests.Shared.Infrastructure;

/// <summary>
/// Extension methods for converting collections to mock DbSets for testing.
/// </summary>
public static class DbSetExtensions
{
    /// <summary>
    /// Wraps <paramref name="data"/> in a mock <see cref="DbSet{TEntity}"/> that runs async LINQ over it and writes
    /// adds and removes back to it. See <see cref="MockDbSetFactory.CreateMockDbSet{T}"/>.
    /// </summary>
    public static DbSet<T> AsDbSet<T>(this List<T> data) where T : class
    {
        return MockDbSetFactory.CreateMockDbSet(data);
    }
}
