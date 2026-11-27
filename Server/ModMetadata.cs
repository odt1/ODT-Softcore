using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Web;
using Range = SemanticVersioning.Range;
using Version = SemanticVersioning.Version;

namespace Softcore;

/// <summary>
/// Read by the server's mod loader. Identity comes from ModInfo, which the build generates from Directory.Build.props.
/// IModBlazorMetadata makes the server route the Razor pages in this assembly and list the Softcore editor (/softcore) on its landing page.
/// </summary>
public record ModMetadata : IModMetadata, IModBlazorMetadata
{
    public string ModGuid { get; init; } = ModInfo.Guid;
    public string Name { get; init; } = ModInfo.Name;
    public string Author { get; init; } = ModInfo.Author;
    public List<string>? Contributors { get; init; }
    public Version Version { get; init; } = new(ModInfo.Version);

    // Lower bound must be the SPTushonka.* package version the mod is built against.
    public Range SptVersion { get; init; } = new("~" + ModInfo.SptVersion);

    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, Range>? ModDependencies { get; init; }
    public string? Url { get; init; } = "https://github.com/odt1/ODT-Softcore";
    public bool HasPrepatcher { get; init; }
    public string License { get; init; } = ModInfo.License;

    public string? WWWRootUrl { get; init; }
    public string? HomePage { get; init; } = "/softcore";
    public string? HomePageDescription { get; init; } =
        "Softcore settings, recipes and balance data.";
}
