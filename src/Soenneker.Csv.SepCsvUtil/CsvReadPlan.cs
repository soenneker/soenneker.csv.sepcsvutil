using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using nietras.SeparatedValues;
using Soenneker.Extensions.Type;

namespace Soenneker.Csv.SepCsvUtil;

[RequiresDynamicCode("Reading arbitrary properties requires typed setters and collection conversion.")]
internal sealed class CsvReadPlan<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T>
{
    internal delegate void ReadColumn(ref T target, SepReader.Col column);
    private delegate void Setter<TValue>(ref T target, TValue value);

    internal static readonly Lazy<CsvReadPlan<T>> Cached = new(static () => new CsvReadPlan<T>());
    internal readonly Func<T> Create;
    internal readonly ReadColumn[] Columns;
    internal readonly PropertyInfo[] Properties;

    private CsvReadPlan()
    {
        Type type = typeof(T);
        Create = type.IsValueType ? static () => default! :
            Expression.Lambda<Func<T>>(Expression.New(type.GetConstructor(Type.EmptyTypes) ??
                throw new InvalidOperationException($"Type {type.FullName} does not have a parameterless constructor."))).Compile();
        Properties = SepCsvUtil.GetCachedProperties(type);
        Columns = Array.ConvertAll(Properties, Bind);
    }

    private static ReadColumn Bind(PropertyInfo property)
    {
        Type type = property.PropertyType;
        if (type == typeof(string))
        {
            var set = CompileSetter<string>(property);
            return (ref T target, SepReader.Col column) => set(ref target, column.ToString());
        }

        Type scalar = Nullable.GetUnderlyingType(type) ?? type;
        if (scalar == typeof(int)) return BindScalar<int>(property);
        if (scalar == typeof(long)) return BindScalar<long>(property);
        if (scalar == typeof(decimal)) return BindScalar<decimal>(property);
        if (scalar == typeof(double)) return BindScalar<double>(property);
        if (scalar == typeof(bool)) return BindScalar<bool>(property);
        if (scalar == typeof(short)) return BindScalar<short>(property);
        if (scalar == typeof(ushort)) return BindScalar<ushort>(property);
        if (scalar == typeof(uint)) return BindScalar<uint>(property);
        if (scalar == typeof(ulong)) return BindScalar<ulong>(property);
        if (scalar == typeof(byte)) return BindScalar<byte>(property);
        if (scalar == typeof(sbyte)) return BindScalar<sbyte>(property);
        if (scalar == typeof(float)) return BindScalar<float>(property);
        if (scalar == typeof(TimeSpan)) return BindScalar<TimeSpan>(property);
        if (scalar == typeof(Guid)) return BindScalar<Guid>(property);
        if (scalar == typeof(DateOnly)) return BindScalar<DateOnly>(property);
        if (scalar == typeof(TimeOnly)) return BindScalar<TimeOnly>(property);
        if (scalar == typeof(DateTime)) return BindScalar<DateTime>(property);
        if (scalar == typeof(DateTimeOffset)) return BindScalar<DateTimeOffset>(property);

        var assign = CompileSetter<object>(property);
        return (ref T target, SepReader.Col column) =>
        {
            ReadOnlySpan<char> value = column.Span;
            if (value.IsWhiteSpace()) return;
            object converted = type.ConvertPropertyValue(value.ToString()) ?? throw ConversionError(property);
            assign(ref target, converted);
        };
    }

    private static ReadColumn BindScalar<TValue>(PropertyInfo property) where TValue : struct, ISpanParsable<TValue>
    {
        var set = CompileSetter<TValue>(property);
        return (ref T target, SepReader.Col column) =>
        {
            ReadOnlySpan<char> value = column.Span.Trim();
            if (value.IsEmpty) return;
            if (!TryParse(value, out TValue parsed))
                throw ConversionError(property);
            set(ref target, parsed);
        };
    }

    private static bool TryParse<TValue>(ReadOnlySpan<char> value, out TValue result) where TValue : struct, ISpanParsable<TValue>
    {
        // Keep the round-trip semantics of ConvertPropertyValue for UTC and offset timestamps.
        if (typeof(TValue) == typeof(DateTime))
        {
            bool valid = DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime date);
            result = (TValue)(object)date;
            return valid;
        }
        if (typeof(TValue) == typeof(DateTimeOffset))
        {
            bool valid = DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset date);
            result = (TValue)(object)date;
            return valid;
        }

        return TValue.TryParse(value, CultureInfo.InvariantCulture, out result);
    }

    private static Setter<TValue> CompileSetter<TValue>(PropertyInfo property)
    {
        var target = Expression.Parameter(typeof(T).MakeByRefType(), "target");
        var value = Expression.Parameter(typeof(TValue), "value");
        var call = Expression.Call(target, property.SetMethod!, Expression.Convert(value, property.PropertyType));
        return Expression.Lambda<Setter<TValue>>(call, target, value).Compile();
    }

    private static InvalidOperationException ConversionError(PropertyInfo property) =>
        new($"CSV column '{property.Name}' could not be converted to {property.PropertyType.FullName}.");
}
