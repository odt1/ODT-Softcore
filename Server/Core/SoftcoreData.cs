using SPTarkov.Server.Core.Models.Eft.Hideout;

namespace Softcore.Core;

// Balance data, one class per file in data/. Item, class and trader references are strings: an ItemTpl /
// BaseClasses / Traders constant name ("MEDKIT_IFAK_INDIVIDUAL_FIRST_AID_KIT") or a 24-character hex id, so the
// files stay readable after the web editor rewrites them. "Note" fields replace comments, which a rewrite loses.
// [Ref] tells the web editor which picker to offer; [Setting] gives a field its label and help.

/// <summary>data/prices.jsonc</summary>
public sealed class PriceData
{
    [Setting(
        "Handbook prices",
        "Absolute handbook prices (Economy → Handbook price fixes). Everything priced from the handbook follows: flea, traders, scav case tiers."
    )]
    public List<PriceEntry> HandbookPrices { get; set; } = [];
}

/// <summary>data/flea.jsonc</summary>
public sealed class FleaData
{
    [Setting(
        "Listing categories",
        "Handbook categories whose items may be offered on the flea (Flea → Pacifist listings)."
    )]
    public List<NotedId> ListingCategories { get; set; } = [];

    [Setting("Allow-listed items", "Offered outside those categories (Flea → Allow-listed items).")]
    [Ref(RefKind.Item)]
    public List<string> AllowListed { get; set; } = [];

    [Setting("Quest keys", "Random-spawn quest keys offered on the flea (Flea → Quest keys).")]
    [Ref(RefKind.Item)]
    public List<string> QuestKeys { get; set; } = [];

    [Setting("Marked keys", "Offered on the flea with Flea → Marked keys.")]
    [Ref(RefKind.Item)]
    public List<string> MarkedKeys { get; set; } = [];

    [Setting(
        "Barter request classes",
        "Base classes an offer may ask for (Flea → Barter-only economy). Every other class is blacklisted for barter requests."
    )]
    [Ref(RefKind.Class)]
    public List<string> BarterRequestClasses { get; set; } = [];

    [Setting(
        "Barter request rules",
        "Per-item rules applied after the class filter: price 0 = never asked for; any other price = may be asked for even if quest or flea-banned, at this flea price."
    )]
    public List<PriceEntry> BarterRequestPrices { get; set; } = [];
}

/// <summary>data/traders.jsonc</summary>
public sealed class TraderData
{
    [Setting(
        "Sell prices",
        "buy_price_coef per loyalty level = base coefficient + trader bonus - step × (level - 1). Lower = the trader pays more. Traders without a bonus are left alone."
    )]
    public SellPriceData SellPrices { get; set; } = new();

    [Setting(
        "Buy categories",
        "Categories added to or removed from what a trader buys (Traders → Alternative buy categories)."
    )]
    public List<BuyCategoryChange> BuyCategories { get; set; } = [];

    [Setting("Fence sells", "Base classes Fence may sell (Traders → Pacifist Fence).")]
    [Ref(RefKind.Class)]
    public List<string> FenceAllowedClasses { get; set; } = [];

    [Setting("Fence never sells", "On top of quest items and flea-banned items.")]
    [Ref(RefKind.Item)]
    public List<string> FenceExtraBlacklist { get; set; } = [];

    [Setting(
        "Barter edits",
        "Traders → Fair case barters. For every barter of the trader that sells the item and asks for \"if requires\", every requirement count becomes \"set count\", or round(count / divide by) + add. As in 3.11, this touches all requirements of a matching barter, not only the \"if requires\" one."
    )]
    public List<BarterChange> Barters { get; set; } = [];
}

public sealed class SellPriceData
{
    [Setting(
        "Base coefficient",
        "Coefficient at loyalty level 1, before the trader bonus.",
        Unit = "%"
    )]
    public double BaseCoefficient { get; set; } = 35;

    [Setting("Step per level", "Subtracted per loyalty level above 1.", Unit = "%")]
    public double StepPerLevel { get; set; } = 5;

    [Setting(
        "Trader bonus",
        "Added to the base coefficient; traders without an entry keep their vanilla prices."
    )]
    [Ref(RefKind.Trader)]
    public Dictionary<string, double> TraderBonus { get; set; } = [];
}

public sealed class BuyCategoryChange
{
    [Ref(RefKind.Trader)]
    public string Trader { get; set; } = "";

    [Setting("Also buys")]
    [Ref(RefKind.Class)]
    public List<string> Add { get; set; } = [];

    [Setting("No longer buys")]
    [Ref(RefKind.Class)]
    public List<string> Remove { get; set; } = [];
}

public sealed class BarterChange
{
    [Ref(RefKind.Trader)]
    public string Trader { get; set; } = "";

    [Setting("Sells")]
    [Ref(RefKind.Item)]
    public string Item { get; set; } = "";

    [Setting("If requires")]
    [Ref(RefKind.Item)]
    public string IfRequires { get; set; } = "";

    [Setting("Set count")]
    public double? SetCount { get; set; }

    [Setting("Divide by")]
    public double? DivideBy { get; set; }

    [Setting("Add")]
    public double? Add { get; set; }

    public string? Note { get; set; }
}

/// <summary>data/crafts.jsonc</summary>
public sealed class CraftData
{
    public List<CraftChange> Crafts { get; set; } = [];
}

/// <summary>
/// Change to one vanilla recipe, found by its id. Product must match the recipe's end product (a safety check
/// against ids that moved). Operations run in this order: Requirements (replace all), Need, Swap, AllCounts, Add,
/// then Count, Time and AreaLevel. Need and Swap keys are the requirement items as they are before the swap.
/// </summary>
public sealed class CraftChange
{
    public string Recipe { get; set; } = "";
    public string Product { get; set; } = "";
    public string? Note { get; set; }
    public List<RequirementData>? Requirements { get; set; }
    public Dictionary<string, string>? Swap { get; set; }
    public Dictionary<string, int>? Need { get; set; }
    public int? AllCounts { get; set; }
    public List<RequirementData>? Add { get; set; }
    public int? Count { get; set; }
    public double? Time { get; set; }
    public int? AreaLevel { get; set; }
}

/// <summary>
/// One hideout requirement; exactly one of Item, Tool, Resource, Area or Quest is set.
/// Resource + Count consumes resource points rather than whole items. Native preserves metadata when editing
/// an existing requirement, or the complete requirement for types the editor does not understand.
/// </summary>
public sealed class RequirementData
{
    public string? Item { get; set; }
    public int? Count { get; set; }
    public string? Tool { get; set; }
    public string? Resource { get; set; }
    public string? Area { get; set; }
    public int? Level { get; set; }
    public string? Quest { get; set; }
    public Requirement? Native { get; set; }
}

/// <summary>data/recipes.jsonc</summary>
public sealed class RecipeData
{
    public List<NewRecipe> Recipes { get; set; } = [];
}

/// <summary>
/// A recipe Softcore adds. Group "containers" belongs to Progression.ProgressiveSecureContainers and is added before
/// the hideout speed-up (so Hideout.CraftSpeed applies to it, as in 3.11); every other group belongs to
/// Crafting.NewRecipes and keeps the time written here.
/// </summary>
public sealed class NewRecipe
{
    public string Id { get; set; } = "";
    public string Group { get; set; } = "crafts";
    public string Area { get; set; } = "";
    public string Product { get; set; } = "";
    public int Count { get; set; } = 1;
    public double Time { get; set; }
    public bool NeedFuel { get; set; } = true;
    public bool Continuous { get; set; }
    public int ProductionLimit { get; set; }
    public bool Locked { get; set; }

    /// <summary>Disabled recipes stay in the file but are not added (3.11 had a few defined but never registered).</summary>
    public bool Disabled { get; set; }

    public string? Note { get; set; }
    public List<RequirementData> Requirements { get; set; } = [];
}

/// <summary>data/cultist.jsonc</summary>
public sealed class CultistData
{
    public List<CultistEntry> Recipes { get; set; } = [];
}

/// <summary>
/// One cultist circle direct reward (SPT's hideout.json → cultistCircle.directRewards): sacrificing exactly these
/// items gives exactly these rewards. With Original, the entry changes the direct reward that has that sacrifice and
/// reward when Softcore runs (Remove: true takes it out); null fields keep its values. Without Original, the entry
/// adds a recipe and needs Sacrifice and Reward. Item lists are multisets: order doesn't matter, repeats count.
/// Time is in seconds, before Hideout.CultistCircleSpeed.
/// </summary>
public sealed class CultistEntry
{
    public CultistMatch? Original { get; set; }
    public bool? Remove { get; set; }
    public List<string>? Sacrifice { get; set; }
    public List<string>? Reward { get; set; }
    public int? Time { get; set; }
    public bool? Repeatable { get; set; }
    public string? Note { get; set; }
}

/// <summary>Finds an existing direct reward by its sacrifice and reward.</summary>
public sealed class CultistMatch
{
    public List<string> Sacrifice { get; set; } = [];
    public List<string> Reward { get; set; } = [];
}

/// <summary>data/scavcase.jsonc</summary>
public sealed class ScavCaseData
{
    [Setting(
        "Value tiers",
        "Rouble value range per reward tier (\"common\", \"rare\", \"superrare\"), used by Scav case → Rebalance."
    )]
    public Dictionary<string, DoubleRange> ValueRanges { get; set; } = [];

    [Setting("Launches", "Replace every scav case launch (Scav case → Rebalance).")]
    public List<ScavRecipeData> Recipes { get; set; } = [];

    [Setting(
        "Never rewarded classes",
        "Replaces SPT's reward class blacklist (Scav case → Better rewards)."
    )]
    [Ref(RefKind.Class)]
    public List<string> ParentBlacklist { get; set; } = [];

    [Setting(
        "Always kept classes",
        "Buyable items of these classes stay in the pool even when cheap."
    )]
    [Ref(RefKind.Class)]
    public List<string> RewardClassWhitelist { get; set; } = [];

    [Setting("Never rewarded items")]
    [Ref(RefKind.Item)]
    public List<string> RewardItemBlacklist { get; set; } = [];

    [Setting(
        "Minimum price of buyable items",
        "Items a trader sells stay in the pool only at this handbook price or above (unless their class is always kept).",
        Unit = "₽",
        Min = 0
    )]
    public double MinPriceForBuyable { get; set; } = 10000;
}

public sealed class ScavRecipeData
{
    public string Id { get; set; } = "";
    public string? Note { get; set; }
    public List<RequirementData> Requirements { get; set; } = [];

    [Setting("Time", Unit = "s", Min = 0)]
    public double Time { get; set; }

    [Setting("Common rewards")]
    public IntRange Common { get; set; } = new(0, 0);

    [Setting("Rare rewards")]
    public IntRange Rare { get; set; } = new(0, 0);

    [Setting("Superrare rewards")]
    public IntRange Superrare { get; set; } = new(0, 0);
}

/// <summary>data/items.jsonc</summary>
public sealed class ItemData
{
    [Setting("Grid sizes")]
    public GridData Grids { get; set; } = new();

    [Setting("Stack sizes", "Miscellaneous → Bigger money stacks.")]
    public List<StackEntry> StackSizes { get; set; } = [];

    [Setting("Pockets with special slots", "Pockets whose special slots get the items below.")]
    [Ref(RefKind.Item)]
    public List<string> SpecialSlotPockets { get; set; } = [];

    [Setting("Small cases", "Miscellaneous → Small cases in special slots.")]
    [Ref(RefKind.Item)]
    public List<string> SpecialSlotSmallCases { get; set; } = [];

    [Setting(
        "SICC extras",
        "Allowed in the SICC on top of the documents case filter (Miscellaneous → SICC case buff)."
    )]
    [Ref(RefKind.Item)]
    public List<string> SiccExtraItems { get; set; } = [];

    [Setting("Stay examined", "Exceptions to Miscellaneous → Unexamined items.")]
    public ExamineExceptions ExaminedExceptions { get; set; } = new();
}

public sealed class GridData
{
    [Setting(
        "Secure containers",
        "Progression → Bigger secure containers. Width × height of the first grid; empty = vanilla."
    )]
    public List<GridEntry> SecureContainers { get; set; } = [];

    [Setting("Hideout containers", "Miscellaneous → Bigger hideout containers.")]
    public List<GridEntry> HideoutContainers { get; set; } = [];

    [Setting("Stashes", "Progression → Bigger stash. Only the height (rows) is used.")]
    public List<GridEntry> Stashes { get; set; } = [];
}

/// <summary>Size of an item's first grid. CellsH = width, CellsV = height; null keeps the vanilla value.</summary>
public sealed class GridEntry
{
    [Ref(RefKind.Item)]
    public string Item { get; set; } = "";

    [Setting("Width", Min = 1)]
    public int? CellsH { get; set; }

    [Setting("Height", Min = 1)]
    public int? CellsV { get; set; }

    public string? Note { get; set; }
}

public sealed class StackEntry
{
    [Ref(RefKind.Item)]
    public string Item { get; set; } = "";

    [Setting("Stack size", Min = 1)]
    public int Size { get; set; }
}

public sealed class ExamineExceptions
{
    [Setting("Classes")]
    [Ref(RefKind.Class)]
    public List<string> Classes { get; set; } = [];

    [Setting("Items")]
    [Ref(RefKind.Item)]
    public List<string> Items { get; set; } = [];
}

public sealed class PriceEntry
{
    [Ref(RefKind.Item)]
    public string Item { get; set; } = "";

    [Setting("Price", Unit = "₽", Min = 0)]
    public double Price { get; set; }

    public string? Note { get; set; }
}

/// <summary>data/raid.jsonc</summary>
public sealed class RaidData
{
    [Setting(
        "Co-op extract payment",
        "What a co-op extract costs once Raid → Paid co-op extracts is on: one entry per map, and \"default\" for every map without one. Money or any other item. The game takes it from a single stack, so the count must fit into one; a non-stackable item works only at a count of 1, and only while Fence's standing doesn't double the price. Like at car extracts, the game scales the count with Fence's standing (×0.95 down to ×0.5 above 0, ×1.25 up to ×4 below), Charisma and the Mark of the Unknown, and never asks for less than 1."
    )]
    public List<ExtractPayment> CoopPayments { get; set; } = [];
}

public sealed class ExtractPayment
{
    [Setting("Map", "A map, or \"default\" for every map without its own entry.")]
    [Ref(RefKind.Map)]
    public string Map { get; set; } = "default";

    [Setting("Paid with")]
    [Ref(RefKind.Item)]
    public string Item { get; set; } = "";

    [Setting("Count", "Roubles, dollars or euros for money, pieces for an item.", Min = 1)]
    public int Count { get; set; } = 1;
}

/// <summary>A handbook category id with a note (the category's name, for reading the file).</summary>
public sealed class NotedId
{
    [Setting("Category")]
    [Ref(RefKind.HandbookCategory)]
    public string Id { get; set; } = "";

    public string? Note { get; set; }
}

public sealed record DoubleRange(double Min, double Max);
