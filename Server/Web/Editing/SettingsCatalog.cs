using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Softcore.Core;

namespace Softcore.Web.Editing;

public enum SettingKind
{
    Bool,
    Int,
    Double,
    NullableInt,
    NullableDouble,
    IntRange,
}

/// <summary>One setting of config.jsonc, described by its [Setting] attribute.</summary>
public sealed class SettingField
{
    private readonly PropertyInfo[] _chain;

    internal SettingField(PropertyInfo[] chain, string section, string? group, SettingAttribute? setting)
    {
        _chain = chain;
        Path = string.Join('.', chain.Select(property => property.Name));
        Name = chain[^1].Name;
        Section = section;
        Group = group ?? setting?.Group;
        Featured = setting?.Featured ?? false;
        Note = setting?.Note;
        Label = setting?.Label ?? SettingsCatalog.Humanize(Name);
        Help = setting?.Help;
        Unit = setting?.Unit;
        Min = double.IsNaN(setting?.Min ?? double.NaN) ? null : setting!.Min;
        Max = double.IsNaN(setting?.Max ?? double.NaN) ? null : setting!.Max;
        Data = setting?.Data;
        Kind = KindOf(chain[^1].PropertyType);

        if (setting?.DependsOn is { } dependsOn)
        {
            DependsOnInverted = dependsOn.StartsWith('!');
            var parent = string.Join('.', chain[..^1].Select(property => property.Name));
            DependsOnPath = $"{parent}.{dependsOn.TrimStart('!')}";
        }
    }

    /// <summary>"Flea.OfferItemCount", "Insurance.Prapor.CostPercent".</summary>
    public string Path { get; }

    public string Name { get; }
    public string Section { get; }

    /// <summary>Configurator heading, including nested option groups such as Prapor.</summary>
    public string? Group { get; }

    public string Label { get; }
    public string? Help { get; }
    public string? Note { get; }
    public bool Featured { get; }
    public string? Unit { get; }
    public double? Min { get; }
    public double? Max { get; }
    public string? Data { get; }
    public SettingKind Kind { get; }
    public string? DependsOnPath { get; }
    public bool DependsOnInverted { get; }

    public bool IsSectionSwitch => Path == $"{Section}.Enabled";
    public bool IsNullable => Kind is SettingKind.NullableInt or SettingKind.NullableDouble;
    public bool IsInteger => Kind is SettingKind.Int or SettingKind.NullableInt or SettingKind.IntRange;

    public string FullLabel => Group is null ? Label : $"{Group}: {Label}";

    public object? Get(SoftcoreConfig config)
    {
        object? value = config;
        foreach (var property in _chain)
        {
            value = property.GetValue(value);
        }

        return value;
    }

    public void Set(SoftcoreConfig config, object? value)
    {
        object owner = config;
        foreach (var property in _chain[..^1])
        {
            owner = property.GetValue(owner)!;
        }

        _chain[^1].SetValue(owner, value);
    }

    public bool Differs(SoftcoreConfig a, SoftcoreConfig b) => !Equals(Get(a), Get(b));

    /// <summary>The value as people read it: On/Off, "Use game value" for null, numbers with their unit.</summary>
    public string Format(object? value)
    {
        var unit = Unit is null ? "" : Unit == "x" ? "×" : Unit == "%" ? "%" : $" {Unit}";
        return value switch
        {
            null => "Use game value",
            bool on => on ? "On" : "Off",
            IntRange range => $"{range.Min} to {range.Max}{unit}",
            IFormattable number => number.ToString(null, CultureInfo.InvariantCulture) + unit,
            _ => value.ToString() ?? "",
        };
    }

    internal string SearchText => $"{Path} {Label} {Group} {Help} {Note}";

    private static SettingKind KindOf(Type type) =>
        type == typeof(bool) ? SettingKind.Bool
        : type == typeof(int) ? SettingKind.Int
        : type == typeof(double) ? SettingKind.Double
        : type == typeof(int?) ? SettingKind.NullableInt
        : type == typeof(double?) ? SettingKind.NullableDouble
        : type == typeof(IntRange) ? SettingKind.IntRange
        : throw new NotSupportedException($"Setting type {type.Name} has no editor.");
}

/// <summary>A section of config.jsonc (a property of SoftcoreConfig), described by its [Section] attribute.</summary>
public sealed class SettingSection
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public required string Summary { get; init; }
    public string? Data { get; init; }
    public required IReadOnlyList<SettingField> Fields { get; init; }

    public SettingField EnabledField => Fields.First(candidate => candidate.IsSectionSwitch);

    public IEnumerable<IGrouping<string?, SettingField>> Groups(IEnumerable<SettingField> fields) =>
        fields.GroupBy(field => field.Group);
}

/// <summary>
/// The settings editor's view of SoftcoreConfig, built once by reflection: every section, every setting, with the
/// texts of their attributes. Adding a property with a [Setting] to an options class is all it takes to edit it.
/// </summary>
public static class SettingsCatalog
{
    public static IReadOnlyList<SettingSection> Sections { get; } = Build();

    private static readonly Dictionary<string, SettingField> ByPath = Sections
        .SelectMany(section => section.Fields)
        .ToDictionary(field => field.Path);

    public static IEnumerable<SettingField> Fields => ByPath.Values;

    public static SettingSection? Section(string? key) =>
        Sections.FirstOrDefault(section => string.Equals(section.Key, key, StringComparison.OrdinalIgnoreCase));

    public static SettingField? Field(string path) => ByPath.GetValueOrDefault(path);

    /// <summary>
    /// Whether a setting matters with the current values: Softcore and its section are on, and the settings it
    /// depends on are as required (recursively).
    /// </summary>
    public static bool IsActive(SettingField field, SoftcoreConfig config)
    {
        if (field.Path == "General.Enabled")
        {
            return true;
        }

        if (!config.General.Enabled || (!field.IsSectionSwitch && Section(field.Section)?.EnabledField.Get(config) is false))
        {
            return false;
        }

        if (field.DependsOnPath is null || Field(field.DependsOnPath) is not { } dependency)
        {
            return true;
        }

        var on = dependency.Get(config) is true;
        return on != field.DependsOnInverted && IsActive(dependency, config);
    }

    public static IEnumerable<SettingField> Search(string? text)
    {
        var terms = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return Fields.Where(field =>
            terms.All(term => field.SearchText.Contains(term, StringComparison.OrdinalIgnoreCase))
        );
    }

    /// <summary>"AllowListedPriceMultiplier" → "Allow listed price multiplier".</summary>
    public static string Humanize(string name)
    {
        var words = Regex.Replace(name, "(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ");
        return words.Length == 0 ? words : words[0] + words[1..].ToLowerInvariant();
    }

    private static List<SettingSection> Build()
    {
        var sections = new List<SettingSection>();
        foreach (var property in ConfigWriter.PropertiesOf(typeof(SoftcoreConfig)))
        {
            var section = property.GetCustomAttribute<SectionAttribute>();
            var fields = new List<SettingField>();
            Collect(property.PropertyType, [property], property.Name, null, fields);
            sections.Add(
                new SettingSection
                {
                    Key = property.Name,
                    Title = section?.Title ?? Humanize(property.Name),
                    Summary = section?.Summary ?? "",
                    Data = section?.Data,
                    Fields = fields,
                }
            );
        }

        return sections;
    }

    private static void Collect(
        Type type,
        PropertyInfo[] chain,
        string section,
        string? group,
        List<SettingField> fields
    )
    {
        foreach (var property in ConfigWriter.PropertiesOf(type))
        {
            var setting = property.GetCustomAttribute<SettingAttribute>();
            PropertyInfo[] path = [.. chain, property];
            if (ConfigWriter.IsOptionsObject(property.PropertyType))
            {
                Collect(property.PropertyType, path, section, setting?.Label ?? Humanize(property.Name), fields);
            }
            else
            {
                fields.Add(new SettingField(path, section, group, setting));
            }
        }
    }
}
