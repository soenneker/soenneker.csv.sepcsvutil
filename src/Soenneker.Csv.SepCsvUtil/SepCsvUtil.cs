using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Soenneker.Csv.SepCsvUtil.Abstract;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using nietras.SeparatedValues;

namespace Soenneker.Csv.SepCsvUtil;

/// <inheritdoc cref="ISepCsvUtil" />
public sealed class SepCsvUtil : ISepCsvUtil
{
    private readonly ILogger<SepCsvUtil> _logger;

    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> _propertyCache = new();

    public SepCsvUtil(ILogger<SepCsvUtil> logger)
    {
        _logger = logger;
    }

    [RequiresDynamicCode("Reading arbitrary collection properties can require runtime generic instantiations.")]
    public List<T> Read<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T>(string path)
    {
        if (_logger.IsEnabled(LogLevel.Debug))
            _logger.LogDebug("%% CSVUTIL: -- Reading CSV from {path} ...", path);

        using SepReader reader = Sep.Reader().FromFile(path);

        var objects = new List<T>();
        CsvReadPlan<T>? plan = null;
        Span<int> ordinals = stackalloc int[64];
        foreach (SepReader.Row row in reader)
        {
            if (plan is null)
            {
                plan = CsvReadPlan<T>.Cached.Value;
                if (plan.Columns.Length > ordinals.Length)
                    ordinals = new int[plan.Columns.Length];

                for (int i = 0; i < plan.Columns.Length; i++)
                    ordinals[i] = reader.Header.IndexOf(plan.Properties[i].Name);
            }

            T obj = plan.Create();
            for (int i = 0; i < plan.Columns.Length; i++)
                plan.Columns[i](ref obj, row[ordinals[i]]);

            objects.Add(obj);
        }

        _logger.LogDebug("%% CSVUTIL: -- Finished reading CSV");

        return objects;
    }

    public void Write<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(List<T> objects, string filePath)
    {
        using SepWriter writer = Sep.New(',').Writer(static o => o with { CultureInfo = CultureInfo.InvariantCulture }).ToFile(filePath);

        CsvWritePlan<T>.WriteColumn[] columns = CsvWritePlan<T>.Columns;
        if (objects.Count != 0)
            writer.Header.Add(CsvWritePlan<T>.Names);

        foreach (T data in objects)
        {
            using SepWriter.Row row = writer.NewRow();
            for (int i = 0; i < columns.Length; i++)
                columns[i](data, row[i]);
        }
    }

    internal static PropertyInfo[] GetCachedProperties([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type type)
    {
        if (_propertyCache.TryGetValue(type, out PropertyInfo[]? cached))
            return cached;

        PropertyInfo[] properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(static property => property.CanRead && property.CanWrite && property.GetIndexParameters().Length == 0)
            .ToArray();
        return _propertyCache.GetOrAdd(type, properties);
    }

    internal static string FormatValue(object value) => value switch
    {
        DateTime dateTime => dateTime.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset dateTimeOffset => dateTimeOffset.ToString("O", CultureInfo.InvariantCulture),
        DateOnly dateOnly => dateOnly.ToString("O", CultureInfo.InvariantCulture),
        TimeOnly timeOnly => timeOnly.ToString("O", CultureInfo.InvariantCulture),
        TimeSpan timeSpan => timeSpan.ToString("c", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty,
        _ => value.ToString() ?? string.Empty
    };
}
