namespace Softcore.Core;

// Metadata for the web editor and for the comments ConfigWriter puts into config.jsonc. The settings and data
// classes are the only place a setting is described: the editor builds its forms from them by reflection.

/// <summary>A config section (a property of SoftcoreConfig).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SectionAttribute(string title, string summary) : Attribute
{
    public string Title { get; } = title;
    public string Summary { get; } = summary;

    /// <summary>Key of the data editor page this section's data lives on ("flea", "traders", ...).</summary>
    public string? Data { get; set; }
}

/// <summary>A setting, or a field of a data file.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SettingAttribute(string label, string? help = null) : Attribute
{
    public string Label { get; } = label;
    public string? Help { get; } = help;

    /// <summary>Heading for related settings in the configurator.</summary>
    public string? Group { get; set; }

    /// <summary>Visually flags a setting that changes a major game rule.</summary>
    public bool Featured { get; set; }

    /// <summary>Important usage or compatibility guidance displayed below the help text.</summary>
    public string? Note { get; set; }

    /// <summary>Shown next to the value ("x", "%", "s").</summary>
    public string? Unit { get; set; }

    /// <summary>NaN = no limit (attribute arguments can't be nullable).</summary>
    public double Min { get; set; } = double.NaN;

    public double Max { get; set; } = double.NaN;

    /// <summary>
    /// Name of a bool setting of the same object that must be on for this one to matter; "!Name" means it must be
    /// off. The editor greys out the setting otherwise.
    /// </summary>
    public string? DependsOn { get; set; }

    /// <summary>Key of the data editor page this setting uses ("crafts", "recipes", "flea", ...).</summary>
    public string? Data { get; set; }
}

public enum RefKind
{
    Item,
    Class,
    Trader,
    Area,
    HandbookCategory,
    Quest,

    /// <summary>A map by its location id ("bigmap", "woods", ...), or "default".</summary>
    Map,
}

/// <summary>
/// The string (or the strings of a list, or the keys of a dictionary) names an item, base class, trader, hideout
/// area, handbook category, quest or map. The editor offers a picker and shows the English name.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class RefAttribute(RefKind kind) : Attribute
{
    public RefKind Kind { get; } = kind;
}
