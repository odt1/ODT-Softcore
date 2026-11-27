using System.Reflection;
using Softcore.Core;

namespace Softcore.Web.Editing;

/// <summary>What the generic data editor needs to know about a data-file type, by reflection.</summary>
public static class DataShapes
{
    public static IEnumerable<PropertyInfo> Properties(Type type) => ConfigWriter.PropertiesOf(type);

    public static string LabelOf(PropertyInfo property) =>
        property.GetCustomAttribute<SettingAttribute>()?.Label ?? SettingsCatalog.Humanize(property.Name);

    public static string? HelpOf(PropertyInfo property) => property.GetCustomAttribute<SettingAttribute>()?.Help;

    public static RefKind? RefOf(PropertyInfo property) => property.GetCustomAttribute<RefAttribute>()?.Kind;

    /// <summary>Edited with one input: text, number, switch or a range pair.</summary>
    public static bool IsScalar(Type type)
    {
        var bare = Nullable.GetUnderlyingType(type) ?? type;
        return bare == typeof(string)
            || bare == typeof(bool)
            || bare == typeof(int)
            || bare == typeof(double)
            || bare == typeof(IntRange)
            || bare == typeof(DoubleRange);
    }

    /// <summary>Only scalar fields: list entries of this type fit on one row.</summary>
    public static bool IsFlat(Type type) => Properties(type).All(property => IsScalar(property.PropertyType));

    public static Type? ListElement(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>) ? type.GetGenericArguments()[0] : null;

    public static Type? DictionaryValue(Type type) =>
        type.IsGenericType
        && type.GetGenericTypeDefinition() == typeof(Dictionary<,>)
        && type.GetGenericArguments()[0] == typeof(string)
            ? type.GetGenericArguments()[1]
            : null;

    public static object? CreateDefault(Type type)
    {
        if (Nullable.GetUnderlyingType(type) is not null)
        {
            return null;
        }

        return type == typeof(string) ? ""
            : type == typeof(IntRange) ? new IntRange(0, 0)
            : type == typeof(DoubleRange) ? new DoubleRange(0, 0)
            : Activator.CreateInstance(type);
    }

    /// <summary>The field an entry is best known by (for panel titles): Item, Product, Trader or Id.</summary>
    public static (PropertyInfo Property, RefKind? Kind)? TitleField(Type type)
    {
        foreach (var name in new[] { "Product", "Item", "Trader", "Id" })
        {
            if (type.GetProperty(name) is { } property && property.PropertyType == typeof(string))
            {
                return (property, RefOf(property));
            }
        }

        return null;
    }
}
