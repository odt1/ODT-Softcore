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
        "Set reference values used for trader payouts, flea prices and Scav Case tiers. Turn on Use custom handbook prices in Economy."
    )]
    public List<PriceEntry> HandbookPrices { get; set; } = [];
}

/// <summary>data/flea.jsonc</summary>
public sealed class FleaData
{
    [Setting(
        "Listing categories",
        "Categories that can appear in generated listings when Limit what the flea lists is on."
    )]
    public List<NotedId> ListingCategories { get; set; } = [];

    [Setting("Selected item exceptions", "These items can be listed even if their category is excluded. Turn on Allow selected items in Flea market.")]
    [Ref(RefKind.Item)]
    public List<string> AllowListed { get; set; } = [];

    [Setting("Quest keys", "Keys added to the flea when Allow quest keys is on.")]
    [Ref(RefKind.Item)]
    public List<string> QuestKeys { get; set; } = [];

    [Setting("Marked keys", "Keys added to the flea when Allow marked keys is on.")]
    [Ref(RefKind.Item)]
    public List<string> MarkedKeys { get; set; } = [];

    [Setting(
        "Item types accepted as payment",
        "Generated barters can ask for items of these types. This list controls what you pay with, not what is sold."
    )]
    [Ref(RefKind.Class)]
    public List<string> BarterRequestClasses { get; set; } = [];

    [Setting(
        "Barter request rules",
        "Set a price for a specific barter item, or set it to 0 to keep sellers from asking for it. A positive price does not bypass item type restrictions and may still get a markup."
    )]
    public List<PriceEntry> BarterRequestPrices { get; set; } = [];
}

/// <summary>data/traders.jsonc</summary>
public sealed class TraderData
{
    [Setting(
        "Sell prices",
        "Set how much below an item’s reference value each trader pays you. Lower deductions mean better payouts. Traders not listed here are unchanged."
    )]
    public SellPriceData SellPrices { get; set; } = new();

    [Setting(
        "Buy categories",
        "Edit what a trader buys from you. Turn on Change what traders buy from you in Traders."
    )]
    public List<BuyCategoryChange> BuyCategories { get; set; } = [];

    [Setting("Fence sells", "Item types Fence can sell when Limit Fence’s stock is on.")]
    [Ref(RefKind.Class)]
    public List<string> FenceAllowedClasses { get; set; } = [];

    [Setting("Fence never sells", "On top of quest items and flea-banned items.")]
    [Ref(RefKind.Item)]
    public List<string> FenceExtraBlacklist { get; set; } = [];

    [Setting(
        "Barter edits",
        "Apply a rule to a barter that sells the chosen item and asks for the matching requirement. The rule changes every requirement in that barter, not just the one used to match it."
    )]
    public List<BarterChange> Barters { get; set; } = [];
}

public sealed class SellPriceData
{
    [Setting(
        "Base deduction",
        "Share of the item value the trader keeps at loyalty level 1, before their adjustment below.",
        Unit = "%"
    )]
    public double BaseCoefficient { get; set; } = 35;

    [Setting("Payout increase per loyalty level", "How many percentage points each loyalty level adds to your payout.", Unit = "%")]
    public double StepPerLevel { get; set; } = 5;

    [Setting(
        "Deduction adjustment by trader",
        "Add to the base deduction. A positive number lowers your payout; a negative number raises it."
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

    [Setting("Match if it asks for")]
    [Ref(RefKind.Item)]
    public string IfRequires { get; set; } = "";

    [Setting("Set each amount to", "Leave blank to adjust the existing amounts instead.")]
    public double? SetCount { get; set; }

    [Setting("Divide each amount by")]
    public double? DivideBy { get; set; }

    [Setting("Add to each amount", "Applied after division and rounding.")]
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
        "Reference price range in roubles for each reward tier, used when Replace cash runs with drinks is on."
    )]
    public Dictionary<string, DoubleRange> ValueRanges { get; set; } = [];

    [Setting("Scav Case runs", "Set the price, time before the speed adjustment, and number of rewards from each tier.")]
    public List<ScavRecipeData> Recipes { get; set; } = [];

    [Setting(
        "Never rewarded classes",
        "Replaces SPT’s list of item types excluded from rewards when Filter unwanted rewards is on."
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

    [Setting("Currency stack sizes", "Used when Larger currency stacks is on in Inventory & skills.")]
    public List<StackEntry> StackSizes { get; set; } = [];

    [Setting("Pockets with special slots", "Pockets whose special slots get the items below.")]
    [Ref(RefKind.Item)]
    public List<string> SpecialSlotPockets { get; set; } = [];

    [Setting("Special-slot cases", "Allowed in the pockets above when Allow small cases in special slots is on.")]
    [Ref(RefKind.Item)]
    public List<string> SpecialSlotSmallCases { get; set; } = [];

    [Setting(
        "SICC extras",
        "Items added to the SICC case, on top of the types accepted by the documents case."
    )]
    [Ref(RefKind.Item)]
    public List<string> SiccExtraItems { get; set; } = [];

    [Setting("Stay examined", "Items and item types that stay known when Make items unknown until examined is on.")]
    public ExamineExceptions ExaminedExceptions { get; set; } = new();
}

public sealed class GridData
{
    [Setting(
        "Secure containers",
        "Width and height of the main grid. Leave a dimension blank to keep its original size."
    )]
    public List<GridEntry> SecureContainers { get; set; } = [];

    [Setting("Stash cases", "Used when Larger storage cases is on in Inventory & skills.")]
    public List<GridEntry> HideoutContainers { get; set; } = [];

    [Setting("Stashes", "Used when Larger stashes is on in Progression. Only height (rows) is used.")]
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
        "Turn on Pay to use co-op extracts alone in Raids. The payment must fit in one stack. Fence reputation, Charisma and the Mark of the Unknown can change the price, so low reputation can make even a one-item non-stackable payment impossible."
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
