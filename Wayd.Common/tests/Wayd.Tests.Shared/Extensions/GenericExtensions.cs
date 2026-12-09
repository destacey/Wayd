using System.Linq.Expressions;
using System.Reflection;

namespace Wayd.Tests.Shared.Extensions;

public static class GenericExtensions
{
    /// <summary>
    /// Sets a property whose setter is private or protected, named by <paramref name="propertyExpression"/>.
    /// Does nothing when <paramref name="instance"/> is null or the property is not found.
    /// </summary>
    public static void SetPrivate<T, TValue>(this T instance, Expression<Func<T, TValue>> propertyExpression, TValue value)
    {
        instance?.GetType().GetProperty(GetName(propertyExpression))?.SetValue(instance, value, null);
    }

    /// <summary>
    /// Sets a private or protected instance field declared on <typeparamref name="T"/>. Does nothing when no such
    /// field exists.
    /// </summary>
    /// <param name="fieldName">The field's name, such as <c>_workStatus</c>.</param>
    public static void SetPrivateField<T, TValue>(this T instance, string fieldName, TValue value)
    {
        var field = typeof(T).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
        field?.SetValue(instance, value);
    }

    /// <summary>
    /// Adds <paramref name="item"/> to a private or protected <see cref="List{T}"/> field declared on
    /// <typeparamref name="T"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">An argument is null, or <paramref name="fieldName"/> is blank.</exception>
    /// <exception cref="InvalidOperationException">The field is not found or holds null.</exception>
    public static void AddToPrivateList<T, TItem>(this T instance, string fieldName, TItem item)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (string.IsNullOrWhiteSpace(fieldName)) throw new ArgumentNullException(nameof(fieldName));
        ArgumentNullException.ThrowIfNull(item);

        var fieldInfo = typeof(T).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);

        var value = fieldInfo?.GetValue(instance)
            ?? throw new InvalidOperationException($"Could not get the {fieldName} list from the {instance.GetType().Name} instance.");

        var list = (List<TItem>)value;

        list.Add(item);
    }

    /// <summary>
    /// Returns the live <see cref="List{T}"/> held in a private or protected instance field, so a test can change it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The field is not found or is not a <see cref="List{T}"/>.</exception>
    public static List<T> GetPrivateList<T>(object instance, string fieldName)
    {
        var fieldInfo = instance.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"Could not find the {fieldName} field on the {instance.GetType().Name} class.");

        return fieldInfo?.GetValue(instance) as List<T>
            ?? throw new InvalidOperationException($"Could not get the {fieldName} list from the {instance.GetType().Name} instance.");
    }

    /// <summary>
    /// Returns the live <see cref="HashSet{T}"/> held in a private or protected instance field, so a test can change it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The field is not found or is not a <see cref="HashSet{T}"/>.</exception>
    public static HashSet<T> GetPrivateHashSet<T>(object instance, string fieldName)
    {
        var fieldInfo = instance.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"Could not find the {fieldName} field on the {instance.GetType().Name} class.");

        return fieldInfo?.GetValue(instance) as HashSet<T>
            ?? throw new InvalidOperationException($"Could not get the {fieldName} list from the {instance.GetType().Name} instance.");
    }

    private static string GetName<T, TValue>(Expression<Func<T, TValue>> exp)
    {
        MemberExpression? body = exp.Body as MemberExpression;

        if (body is null)
        {
            UnaryExpression ubody = (UnaryExpression)exp.Body;
            body = ubody.Operand as MemberExpression;
        }

        return body!.Member.Name;
    }
}
