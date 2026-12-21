using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Soenneker.Csv.SepCsvUtil;

internal static class CsvProperties<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>
{
    internal static readonly PropertyInfo[] Items = GetProperties();

    private static PropertyInfo[] GetProperties()
    {
        PropertyInfo[] properties = typeof(T).GetProperties(BindingFlags.Instance | BindingFlags.Public);
        int count = 0;

        foreach (PropertyInfo property in properties)
        {
            if (property.CanRead && property.CanWrite && property.GetIndexParameters().Length == 0)
                properties[count++] = property;
        }

        if (count != properties.Length)
            Array.Resize(ref properties, count);

        return properties;
    }
}
