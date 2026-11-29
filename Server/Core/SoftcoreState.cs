using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Spt.Config;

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
    public CultistData Cultist { get; set; } = new();
    public ScavCaseData ScavCase { get; set; } = new();
    public ItemData Items { get; set; } = new();
    public RaidData Raid { get; set; } = new();

    /// <summary>Raid lengths written by the early pass, for the late pass's train schedules.</summary>
    internal Dictionary<string, RaidTimeChange> RaidTimeChanges { get; } = new(StringComparer.OrdinalIgnoreCase);

    internal readonly record struct RaidTimeChange(double Before, double After)
    {
        public double Ratio => After / Before;
    }

    /// <summary>Problems found while reading config and data files.</summary>
    public List<string> LoadWarnings { get; } = [];

    public IReadOnlyList<FeatureResult> Results { get; set; } = [];

    /// <summary>Production recipes as SPT loaded them, before any module ran.</summary>
    public IReadOnlyList<HideoutProduction> VanillaRecipes { get; set; } = [];

    /// <summary>Recipes other mods added after the main pass, as the late pass found them, before Softcore's late edits.</summary>
    public IReadOnlyList<HideoutProduction> LateRecipes { get; set; } = [];

    /// <summary>Cultist circle direct rewards as Softcore found them, before any module ran.</summary>
    public IReadOnlyList<DirectRewardSettings> VanillaCultistRewards { get; set; } = [];

    /// <summary>Vanilla flea bans plus unsellable mod items, for the barter and Fence filters.</summary>
    public HashSet<MongoId> FleaBannedItems { get; set; } = [];

    /// <summary>Only confirmed vanilla BSG bans, for flea offer hardening.</summary>
    public HashSet<MongoId> BsgFleaBannedItems { get; set; } = [];

    public DateTimeOffset? AppliedAt { get; set; }
}
