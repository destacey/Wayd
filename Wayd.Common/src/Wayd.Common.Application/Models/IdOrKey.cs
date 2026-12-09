using System.Linq.Expressions;
using Wayd.Common.Application.Exceptions;
using Wayd.Common.Domain.Interfaces;
using OneOf;

namespace Wayd.Common.Application.Models;

public class IdOrKey : OneOfBase<Guid, int>
{
    public IdOrKey(OneOf<Guid, int> value) : base(value) { }

    /// <summary>Reads a route or query value as a Guid id or an integer key.</summary>
    /// <exception cref="NotFoundException">The value is neither, so it can name no record.</exception>
    public IdOrKey(string value) : base(Parse(value)) { }

    private static OneOf<Guid, int> Parse(string value) =>
        Guid.TryParse(value, out var guid) ? guid
        : int.TryParse(value, out var key) ? key
        : throw new NotFoundException($"No record has the id or key '{value}'.");

    /// <summary>The record's Guid id, or null when this names it by key.</summary>
    public Guid? AsId => Value switch
    {
        Guid id => id,
        _ => null
    };

    /// <summary>Whether this names the record by its Guid id.</summary>
    public bool IsId => Value is Guid;

    /// <summary>The record's integer key, or null when this names it by id.</summary>
    public int? AsKey => Value switch
    {
        int key => key,
        _ => null
    };

    /// <summary>Whether this names the record by its integer key.</summary>
    public bool IsKey => Value is int;

    /// <summary>Names a record by its Guid id.</summary>
    public static implicit operator IdOrKey(Guid value) => new(value);

    /// <summary>Names a record by its integer key.</summary>
    public static implicit operator IdOrKey(int value) => new(value);

    /// <summary>Reads a route or query value as a Guid id or an integer key.</summary>
    /// <exception cref="NotFoundException">The value is neither, so it can name no record.</exception>
    public static implicit operator IdOrKey(string value) => new(value);
}

public static class IdOrKeyExtensions
{
    /// <summary>
    /// A predicate matching the <see cref="IHasIdAndKey"/> record this names, by id or by key, translatable to SQL.
    /// </summary>
    public static Expression<Func<T, bool>> CreateFilter<T>(this IdOrKey idOrKey) where T : IHasIdAndKey
    {
        return idOrKey.Match<Expression<Func<T, bool>>>(
            id => (x => x.Id == id),
            key => (x => x.Key == key)
        );
    }

    /// <summary>
    /// A delegate matching the <see cref="IHasIdAndKey"/> record this names, by id or by key, for objects already in
    /// memory. Do not use it on an EF query: a delegate cannot be translated, so every row is loaded to be filtered.
    /// </summary>
    public static Func<T, bool> CreateFilterDelegate<T>(this IdOrKey idOrKey) where T : IHasIdAndKey
    {
        return idOrKey.Match<Func<T, bool>>(
            id => (x => x.Id == id),
            key => (x => x.Key == key)
        );
    }

    /// <summary>
    /// A predicate matching the record this names, comparing the id through <paramref name="idSelector"/> or the key
    /// through <paramref name="keySelector"/>, for types that do not implement <see cref="IHasIdAndKey"/>.
    /// </summary>
    public static Expression<Func<T, bool>> CreateFilter<T>(this IdOrKey idOrKey, Expression<Func<T, Guid>> idSelector, Expression<Func<T, int>> keySelector)
    {
        var parameter = Expression.Parameter(typeof(T), "f");

        var idExpression = Expression.Invoke(idSelector, parameter);
        var keyExpression = Expression.Invoke(keySelector, parameter);

        var body = idOrKey.Match(
            id => Expression.Equal(idExpression, Expression.Constant(id)),
            key => Expression.Equal(keyExpression, Expression.Constant(key))
        );

        return Expression.Lambda<Func<T, bool>>(body, parameter);
    }
}
