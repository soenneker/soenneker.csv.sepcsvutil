using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;
using nietras.SeparatedValues;

namespace Soenneker.Csv.SepCsvUtil;

internal static class CsvWritePlan<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>
{
    internal delegate void WriteColumn(T target, SepWriter.Col column);

    private static readonly PropertyInfo[] _properties = SepCsvUtil.GetCachedProperties(typeof(T));
    internal static readonly string[] Names = Array.ConvertAll(_properties, static property => property.Name);
    internal static readonly WriteColumn[] Columns = Array.ConvertAll(_properties, Bind);

    private static WriteColumn Bind(PropertyInfo property)
    {
        Type type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        if (type == typeof(string))
        {
            var get = Getter<string?>(property);
            return (target, column) => column.Set(get(target) ?? string.Empty);
        }

        if (type == typeof(bool))
        {
            var get = Getter<bool?>(property);
            return (target, column) => column.Set(get(target) switch { true => bool.TrueString, false => bool.FalseString, null => string.Empty });
        }

        if (type == typeof(int)) return Scalar<int>(property);
        if (type == typeof(long)) return Scalar<long>(property);
        if (type == typeof(short)) return Scalar<short>(property);
        if (type == typeof(ushort)) return Scalar<ushort>(property);
        if (type == typeof(uint)) return Scalar<uint>(property);
        if (type == typeof(ulong)) return Scalar<ulong>(property);
        if (type == typeof(byte)) return Scalar<byte>(property);
        if (type == typeof(sbyte)) return Scalar<sbyte>(property);
        if (type == typeof(decimal)) return Scalar<decimal>(property);
        if (type == typeof(double)) return Scalar<double>(property);
        if (type == typeof(float)) return Scalar<float>(property);
        if (type == typeof(Guid)) return Scalar<Guid>(property);
        if (type == typeof(DateTime)) return Scalar<DateTime>(property, "O");
        if (type == typeof(DateTimeOffset)) return Scalar<DateTimeOffset>(property, "O");
        if (type == typeof(DateOnly)) return Scalar<DateOnly>(property, "O");
        if (type == typeof(TimeOnly)) return Scalar<TimeOnly>(property, "O");
        if (type == typeof(TimeSpan)) return Scalar<TimeSpan>(property, "c");

        var fallback = Getter<object?>(property);
        return (target, column) => column.Set(fallback(target) is { } value ? SepCsvUtil.FormatValue(value) : string.Empty);
    }

    private static WriteColumn Scalar<TValue>(PropertyInfo property, string? format = null) where TValue : struct, ISpanFormattable
    {
        if (property.PropertyType == typeof(TValue))
        {
            var get = Getter<TValue>(property);
            return (target, column) => column.Format(get(target), format.AsSpan());
        }

        var getNullable = Getter<TValue?>(property);
        return (target, column) =>
        {
            if (getNullable(target) is { } value)
                column.Format(value, format.AsSpan());
            else
                column.Set(string.Empty);
        };
    }

    private static Func<T, TValue> Getter<TValue>(PropertyInfo property)
    {
        var target = Expression.Parameter(typeof(T), "target");
        var value = Expression.Convert(Expression.Property(target, property), typeof(TValue));
        return Expression.Lambda<Func<T, TValue>>(value, target).Compile();
    }
}
