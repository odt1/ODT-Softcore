using System.Reflection;
using System.Text;
using System.Text.Json;

namespace Softcore.Core;

/// <summary>
/// Writes config.jsonc with the [Section] and [Setting] texts as comments, so the file stays documented after the
/// web editor saves it. Properties come out in declaration order; nested option objects (Insurance.Prapor) are
/// written out with their own comments, small records (IntRange) on one line.
/// </summary>
public static class ConfigWriter
{
    private const string Header = """
        // Softcore settings. Every section has its own Enabled. Multipliers and speeds: 1 = vanilla. Values that can be null: null = vanilla.
        // Balance data (recipes, lists, sizes) lives in data/*.jsonc. The Softcore web editor (/softcore on the server's web page) writes this file, comments included.
        """;

    public static string Write(SoftcoreConfig config, JsonSerializerOptions options)
    {
        var text = new StringBuilder();
        text.AppendLine(Header);
        WriteObject(text, config, 0, options, topLevel: true);
        text.AppendLine();
        return text.ToString();
    }

    /// <summary>Public instance properties in declaration order.</summary>
    public static IEnumerable<PropertyInfo> PropertiesOf(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanRead && property.CanWrite)
            .OrderBy(property => property.MetadataToken);

    /// <summary>Classes whose properties are settings of their own (sections, Insurance.Prapor), not values.</summary>
    public static bool IsOptionsObject(Type type) =>
        type.IsClass
        && type != typeof(string)
        && PropertiesOf(type).Any(property => property.GetCustomAttribute<SettingAttribute>() is not null);

    private static void WriteObject(
        StringBuilder text,
        object value,
        int depth,
        JsonSerializerOptions options,
        bool topLevel = false
    )
    {
        var indent = new string(' ', (depth + 1) * 2);
        var properties = PropertiesOf(value.GetType()).ToList();
        text.AppendLine("{");
        for (var index = 0; index < properties.Count; index++)
        {
            var property = properties[index];
            if (topLevel && index > 0)
            {
                text.AppendLine();
            }

            if (property.GetCustomAttribute<SectionAttribute>() is { } section)
            {
                text.Append(indent).AppendLine($"// {section.Title}: {section.Summary}");
            }
            else if (property.GetCustomAttribute<SettingAttribute>()?.Help is { } help)
            {
                text.Append(indent).AppendLine($"// {help}");
            }

            text.Append(indent).Append(JsonSerializer.Serialize(property.Name)).Append(": ");
            var propertyValue = property.GetValue(value);
            if (propertyValue is not null && IsOptionsObject(property.PropertyType))
            {
                WriteObject(text, propertyValue, depth + 1, options);
            }
            else
            {
                text.Append(Compact(propertyValue, property.PropertyType, options));
            }

            text.AppendLine(index < properties.Count - 1 ? "," : "");
        }

        text.Append(new string(' ', depth * 2)).Append('}');
    }

    /// <summary>One-line JSON with a space after colons and commas, as hand-written files have it.</summary>
    private static string Compact(object? value, Type type, JsonSerializerOptions options)
    {
        var json = JsonSerializer.Serialize(value, type, options);
        if (!json.StartsWith('{'))
        {
            return json;
        }

        using var document = JsonDocument.Parse(json);
        var members = document.RootElement.EnumerateObject().Select(member => $"\"{member.Name}\": {member.Value.GetRawText()}");
        return "{ " + string.Join(", ", members) + " }";
    }
}
