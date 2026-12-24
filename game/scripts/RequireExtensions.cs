using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Uni3D;

/// <summary>Instead of the "!" operator: says that a value can't be null here, and throws right away if it is.</summary>
public static class RequireExtensions
{
    public static T Require<T>(
        [NotNull] this T? value,
        [CallerArgumentExpression(nameof(value))] string? paramName = null)
        where T : class
    {
        if (value is null)
        {
            throw new ArgumentNullException(paramName, $"'{paramName}' is required but was null.");
        }

        return value;
    }

    public static T Require<T>(
        [NotNull] this T? value,
        [CallerArgumentExpression(nameof(value))] string? paramName = null)
        where T : struct
    {
        if (!value.HasValue)
        {
            throw new ArgumentNullException(paramName, $"'{paramName}' is required but was null.");
        }

        return value.Value;
    }
}
