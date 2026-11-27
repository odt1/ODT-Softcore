using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Hideout;

namespace Softcore.Core;

/// <summary>
/// Everything Softcore loaded and did at startup, shared with the web pages and the config editor provider.
/// Edits made through the web UI go to disk; this object keeps describing the running server until a restart.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class SoftcoreState
{
    public SoftcoreConfig Config { get; set; } = new();
    public PriceData Prices { get; set; } = new();
    public FleaData Flea { get; set; } = new();
    public TraderData Traders { get; set; } = new();
    public CraftData Crafts { get; set; } = new();
    public RecipeData Recipes { get; set; } = new();
    public ScavCaseData ScavCase { get; set; } = new();
    public ItemData Items { get; set; } = new();

    /// <summary>Problems found while reading config and data files.</summary>
    public List<string> LoadWarnings { get; } = [];

    public IReadOnlyList<FeatureResult> Results { get; set; } = [];

    /// <summary>Production recipes as SPT loaded them, before any module ran.</summary>
    public IReadOnlyList<HideoutProduction> VanillaRecipes { get; set; } = [];

    /// <summary>BSG's flea blacklist, from SPT's vanilla items.json plus unsellable mod items (BsgFleaBlacklist).</summary>
    public HashSet<MongoId> FleaBannedItems { get; set; } = [];

    public DateTimeOffset? AppliedAt { get; set; }
}
