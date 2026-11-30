namespace Softcore.Core;

// C# defaults are fallbacks for missing keys, not necessarily the values in the shipped config.jsonc.
// Nullable overrides use null to leave the value alone.
// The [Section] and [Setting] texts are the documentation: the web editor shows them, and ConfigWriter writes them
// into config.jsonc as comments.

public sealed class SoftcoreConfig
{
    [Section("General", "The master switch for the whole overhaul, plus server logging.")]
    public GeneralOptions General { get; set; } = new();

    [Section(
        "Flea market",
        "The Flea gets a complete personality transplant: pacifist listings, barter-only deals and found-in-raid payments. Trader offers are separate.",
        Data = "flea"
    )]
    public FleaOptions Flea { get; set; } = new();

    [Section("Economy", "Clean handbook pricing with no old market snapshots stacked on top, so looting and crafting still beat shopping.", Data = "prices")]
    public EconomyOptions Economy { get; set; } = new();

    [Section("Raids", "Optional and off by default: longer raids, faster car extracts and co-op extracts you can pay for solo. No friendly Scav required.", Data = "raid")]
    public RaidOptions Raid { get; set; } = new();

    [Section("Progression", "Zero to hero: every edition starts from scratch and works its way up to Gamma and the biggest stash. Collector skips the massive quest chain.")]
    public ProgressionOptions Progression { get; set; } = new();

    [Section("Hideout", "Waiting 14 real-life hours for a virtual workbench in a singleplayer game is a crime. Build and craft speeds, fuel, the Bitcoin Farm and the Cultist Circle live here.", Data = "cultist")]
    public HideoutOptions Hideout { get; set; } = new();

    [Section(
        "Traders",
        "Traders actually matter: better payouts with every loyalty level, new buying categories, a Pacifist Fence and Skier in euros.",
        Data = "traders"
    )]
    public TradersOptions Traders { get; set; } = new();

    [Section("Insurance", "Instant returns and a long claim window. Therapist is dirt cheap, Prapor is pricey but reliable. Labs and Labyrinth stay uninsured.")]
    public InsuranceOptions Insurance { get; set; } = new();

    [Section(
        "Crafting",
        "Dozens of recipes tweaked for logic and fun, plus new crafts. Secure container crafts live under Progression.",
        Data = "crafts"
    )]
    public CraftingOptions Crafting { get; set; } = new();

    [Section(
        "Scav Case",
        "Cash runs swapped for lore-friendly booze, junk filtered out and every tier worth running.",
        Data = "scavcase"
    )]
    public ScavCaseOptions ScavCase { get; set; } = new();

    [Section("Inventory", "Singleplayer quality of life: bigger cases, bigger ammo stacks, no anti-RMT limits and quick examines.", Data = "items")]
    public MiscellaneousOptions Miscellaneous { get; set; } = new();

    /// <summary>Missing keys use defaults; explicitly null sections and option objects are invalid.</summary>
    public IReadOnlyList<string> ValidationErrors()
    {
        var errors = new List<string>();
        Check(this, "");
        return errors;

        void Check(object options, string path)
        {
            foreach (var property in options.GetType().GetProperties())
            {
                if (!property.PropertyType.IsClass || property.PropertyType == typeof(string))
                {
                    continue;
                }
                var name = path.Length == 0 ? property.Name : $"{path}.{property.Name}";
                if (property.GetValue(options) is { } value)
                {
                    Check(value, name);
                }
                else
                {
                    errors.Add($"{name} must not be null");
                }
            }
        }
    }
}

public sealed class GeneralOptions
{
    [Setting(
        "Enable Softcore",
        "Off stops Softcore from making changes. It does not undo changes already saved to a profile.",
        Featured = true
    )]
    public bool Enabled { get; set; } = true;

    [Setting("Detailed server logging", "List each Softcore change in the server console at startup.")]
    public bool Debug { get; set; }
}

public sealed class EconomyOptions
{
    [Setting(
        "Enable economy changes",
        "Off leaves reference prices and flea price calculation to SPT and other mods. Flea rules have their own section."
    )]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Base flea prices on handbook value",
        "Stock SPT uses handbook values to set flea prices. This keeps that method but stops it from adding old market prices on top.",
        Group = "Flea base prices",
        Featured = true
    )]
    public bool FleaPricesFromHandbook { get; set; } = true;

    [Setting(
        "Flea base price multiplier",
        "Sets the starting flea price as a multiple of handbook value. SPT uses 1.5× for most items; special rates for items and categories still apply. To match Softcore 3.x, set 1 and Craft ingredient markup 0. Below 1 has no effect while the trader payout floor is on.",
        Group = "Flea base prices",
        Unit = "x",
        Min = 0,
        DependsOn = "FleaPricesFromHandbook"
    )]
    public double? FleaBaseMultiplier { get; set; }

    [Setting(
        "Craft ingredient markup",
        "Adds to the price multiplier for hideout ingredients. SPT adds 0.8; use 0 to remove the markup. To match Softcore 3.x, set 0 and Flea base price multiplier 1.",
        Group = "Flea base prices",
        Unit = "x",
        Min = 0,
        DependsOn = "FleaPricesFromHandbook"
    )]
    public double? CraftIngredientMarkup { get; set; }

    [Setting(
        "Use trader payout as a price floor",
        "Raise the flea base price if a trader would pay more for the item. Stock SPT: on. In SPT 4.1.6 this floor is the full handbook price, because Lightkeeper and Storyteller count as paying 100% for every item. SPT applies the same floor to generated offers even when this is off.",
        Group = "Flea base prices",
        DependsOn = "FleaPricesFromHandbook"
    )]
    public bool NeverBelowTraderPrice { get; set; } = true;

    [Setting(
        "Use custom handbook prices",
        "Replace reference values for selected items. These values can affect trader payouts, flea prices and Scav Case tiers.",
        Group = "Item values",
        Data = "prices"
    )]
    public bool HandbookPriceFixes { get; set; } = true;

    [Setting(
        "Price ammo boxes by their contents",
        "Set the reference value of a full ammo box to the value of the rounds inside.",
        Group = "Item values"
    )]
    public bool AmmoBoxPricesFromContents { get; set; } = true;

    [Setting(
        "Physical Bitcoin value",
        "Handbook value of one Physical Bitcoin. Stock SPT: 1,444,322 ₽. Flea barters and extract payments have their own rules.",
        Group = "Item values",
        Unit = "₽",
        Min = 1
    )]
    public double? BitcoinPrice { get; set; } = 100000;
}

public sealed class FleaOptions
{
    [Setting(
        "Enable flea changes",
        "Off keeps Softcore out of flea rules. To also keep SPT's prices, turn off the Economy section."
    )]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Barter-only economy",
        "Generated flea listings ask for items of similar value instead of money. Very cheap listings or listings without a suitable barter can still ask for cash.",
        Group = "Market rules",
        Featured = true,
        DependsOn = "!Disabled",
        Data = "flea"
    )]
    public bool BarterOnly { get; set; } = true;

    [Setting(
        "Pacifist flea",
        "Limit generated listings to meds, food, barter goods and information items. Listing exceptions can add items back; quest-only items are excluded.",
        Group = "Market rules",
        Featured = true,
        DependsOn = "!Disabled",
        Data = "flea"
    )]
    public bool PacifistListings { get; set; } = true;

    [Setting(
        "Disable the flea market",
        "Sets the unlock to level 99 and skips the other flea changes on this page. Trader offers remain available.",
        Group = "Market rules",
        Featured = true
    )]
    public bool Disabled { get; set; }

    [Setting(
        "Flea unlock level",
        "Your PMC must reach this level to use the flea. Stock SPT: level 15.",
        Group = "Market rules",
        Min = 1,
        Max = 99,
        DependsOn = "!Disabled"
    )]
    public int? OpenAtLevel { get; set; } = 5;

    [Setting(
        "No selling on flea",
        "You can still post listings, but nobody will buy them. Turn this off to let them sell as in stock SPT.",
        Group = "Market rules",
        Note = "Don't blindly turn this off, Softcore changes to traders offer a balanced way out.",
        Featured = true,
        DependsOn = "!Disabled"
    )]
    public bool DisablePlayerSales { get; set; }

    [Setting(
        "Cash listings percent",
        "CORE setting of barter-only economy. Share of generated listings set to ask for money. Stock SPT: 100% cash. Even at 0%, SPT can still fall back to cash; try 5–15% if you want to ease the pain somewhat.",
        Group = "Barter settings",
        Unit = "%",
        Min = 0,
        Max = 100,
        Featured = true,
        DependsOn = "BarterOnly"
    )]
    public double CashOfferPercent { get; set; }

    [Setting(
        "Require found-in-raid barter items",
        "Pay for flea barters with items marked Found in Raid, including eligible crafted items. Off lets you reuse bought items and can make resale profits easy.",
        Group = "Barter settings",
        Featured = true,
        DependsOn = "!Disabled"
    )]
    public bool FoundInRaidOnlyBarters { get; set; } = true;

    [Setting(
        "Barter value tolerance",
        "How far the requested items’ value can be above or below the target price. Stock SPT: ±15% if generated barters are enabled.",
        Group = "Barter settings",
        Unit = "%",
        Min = 0,
        Max = 100,
        DependsOn = "BarterOnly"
    )]
    public double BarterPriceVariancePercent { get; set; } = 50;

    [Setting(
        "Max items requested per barter",
        "Caps how many of one item a generated barter can ask you to hand over. Stock SPT: 3 if generated barters are enabled.",
        Group = "Barter settings",
        Min = 1,
        Max = 10,
        DependsOn = "BarterOnly"
    )]
    public int BarterMaxItemCount { get; set; } = 2;

    [Setting(
        "Listings per item",
        "Number of generated listings for one item. Stock SPT: 7–30 for most items; some categories have their own ranges.",
        Group = "Barter settings",
        Min = 1,
        DependsOn = "BarterOnly"
    )]
    public IntRange OfferItemCount { get; set; } = new(10, 20);

    [Setting(
        "Non-stackable items sold per listing",
        "How many non-stackable items you get from one listing. Stock SPT: 1–10.",
        Group = "Barter settings",
        Min = 1,
        DependsOn = "BarterOnly"
    )]
    public IntRange NonStackableCount { get; set; } = new(1, 2);

    [Setting(
        "Allow selected items",
        "Add specific items to the flea despite listing restrictions, including some ingredients, quest gear and headsets.",
        Group = "Listing exceptions",
        DependsOn = "!Disabled",
        Data = "flea"
    )]
    public bool AllowListedItems { get; set; } = true;

    [Setting(
        "Selected item price multiplier",
        "Multiply the flea base price of the items in the selected-item list.",
        Group = "Listing exceptions",
        Unit = "x",
        Min = 0,
        DependsOn = "AllowListedItems"
    )]
    public double AllowListedPriceMultiplier { get; set; } = 2;

    [Setting(
        "Allow quest keys",
        "Add selected keys needed for quests, including keys that otherwise rely on random loot.",
        Group = "Listing exceptions",
        DependsOn = "!Disabled",
        Data = "flea"
    )]
    public bool QuestKeys { get; set; } = true;

    [Setting(
        "Quest key price multiplier",
        "Multiply the flea base price of keys in the quest-key list.",
        Group = "Listing exceptions",
        Unit = "x",
        Min = 0,
        DependsOn = "QuestKeys"
    )]
    public double QuestKeysPriceMultiplier { get; set; } = 2;

    [Setting(
        "Allow marked keys",
        "Add selected marked-room and other rare keys to the flea.",
        Group = "Listing exceptions",
        DependsOn = "!Disabled",
        Data = "flea"
    )]
    public bool MarkedKeys { get; set; } = true;

    [Setting(
        "Marked key price multiplier",
        "Multiply the flea base price of keys in the marked-key list.",
        Group = "Listing exceptions",
        Unit = "x",
        Min = 0,
        DependsOn = "MarkedKeys"
    )]
    public double MarkedKeysPriceMultiplier { get; set; } = 2;

    [Setting(
        "Keep original Tarkov flea bans",
        "Keep items banned by the base game out of generated listings, even if another mod makes them sellable. Softcore's exceptions still apply.",
        Group = "Listing exceptions",
        DependsOn = "!Disabled"
    )]
    public bool BsgBlacklistHardening { get; set; } = true;

    [Setting(
        "Generated listing price multiplier",
        "Stock SPT usually lists at 80–120% of base price. This multiplies that range: 1.3× raises it by 30%. Your own listings are unchanged.",
        Group = "Prices & condition",
        Unit = "x",
        Min = 0.1,
        DependsOn = "!Disabled"
    )]
    public double PriceMultiplier { get; set; } = 1.3;

    [Setting(
        "List items at full condition",
        "Generated listings offer items at full condition rather than used or damaged.",
        Group = "Prices & condition",
        DependsOn = "!Disabled"
    )]
    public bool PristineOnly { get; set; } = true;
}

public sealed class TradersOptions
{
    [Setting("Enable trader changes", "Off leaves trader payouts, inventory and currencies to SPT and other mods.")]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Skier uses euros",
        "Skier uses roubles in stock SPT. This switches his rouble offers and quest rewards to euros. Your sales total converts on restart; cash and reputation stay the same.",
        Group = "Currency",
        Featured = true
    )]
    public bool SkierUsesEuros { get; set; } = true;

    [Setting(
        "Higher trader payouts",
        "Every loyalty level now gives 5% better selling prices, now you really don’t need to sell on flea market",
        Group = "Selling to traders",
        Featured = true,
        Data = "traders"
    )]
    public bool BetterSellPrices { get; set; } = true;

    [Setting(
        "Alternative buying categories",
        "Therapist takes medical supplies and household goods instead of most barter goods. Ragman also takes valuables; Skier also takes info items.",
        Group = "Selling to traders",
        Data = "traders"
    )]
    public bool AlternativeBuyCategories { get; set; } = true;

    [Setting(
        "Pacifist Fence",
        "Fence sells selected supplies instead of weapons or gear presets. Better Scav reputation still gives you better prices.",
        Group = "Buying from traders",
        Featured = true,
        Data = "traders"
    )]
    public bool PacifistFence { get; set; } = true;

    [Setting(
        "Fence listings",
        "Target number of listings in Fence’s regular stock. Stock SPT: 120.",
        Group = "Buying from traders",
        Min = 0,
        DependsOn = "PacifistFence"
    )]
    public int FenceOfferCount { get; set; } = 30;

    [Setting(
        "Cheaper case and LEDX barters",
        "Change selected barters for storage cases and Therapist's dogtag trade for a LEDX.",
        Group = "Buying from traders",
        Data = "traders"
    )]
    public bool FairCaseBarters { get; set; } = true;

    [Setting(
        "Purchase limits per restock",
        "Multiply purchase limits per restock, including Ref. Use 1× to leave limits alone. Stock and edition bonuses are unchanged.",
        Group = "Buying from traders",
        Featured = true,
        Unit = "x",
        Min = 0
    )]
    public double BuyLimitMultiplier { get; set; } = 2;
}

public sealed class InsuranceOptions
{
    [Setting(
        "Enable insurance changes",
        "Change Prapor and Therapist independently. Shared settings still apply if you turn off changes for one trader."
    )]
    public bool Enabled { get; set; } = true;

    [Setting("Prapor")]
    public TraderInsuranceOptions Prapor { get; set; } =
        new() { ReturnChancePercent = 80, CostPercent = 25 };

    [Setting("Therapist")]
    public TraderInsuranceOptions Therapist { get; set; } =
        new() { ReturnChancePercent = 60, CostPercent = 5 };

    [Setting(
        "Time to claim returned gear",
        "Time to claim returned gear before the message expires. Stock SPT: Prapor 4 days, Therapist 6 days. Use 0 to keep each trader’s own window.",
        Group = "Shared rules",
        Unit = "days",
        Min = 0
    )]
    public double StorageDays { get; set; } = 30;

    [Setting(
        "Chance to keep all attachments",
        "Chance a returned item skips all attachment loss rolls. Stock SPT: 10%. Even if the rolls happen, some attachments may come back.",
        Group = "Shared rules",
        Unit = "%",
        Min = 0,
        Max = 100
    )]
    public double AttachmentsKeptPercent { get; set; } = 50;

    [Setting(
        "Time between return checks",
        "How often the server sends due returns. Stock SPT: every 600 seconds (10 minutes).",
        Group = "Shared rules",
        Featured = true,
        Unit = "s",
        Min = 1
    )]
    public double RunIntervalSeconds { get; set; } = 10;
}

public sealed class TraderInsuranceOptions
{
    [Setting(
        "Change this trader's insurance",
        "Off keeps this trader's own price, return odds and delay. Shared settings still apply."
    )]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Gear return chance",
        "Chance for eligible insured gear to come back. Stock SPT: Prapor 85%, Therapist 95%.",
        Unit = "%",
        Min = 0,
        Max = 100,
        Featured = true,
        DependsOn = "Enabled"
    )]
    public double ReturnChancePercent { get; set; }

    [Setting(
        "Insurance cost",
        "Share of the item’s handbook value you pay, fixed across loyalty levels. Stock SPT at loyalty levels 1–4: Prapor 16/17/18/19%, Therapist 20/21/22/23%.",
        Unit = "%",
        Min = 0,
        Featured = true,
        DependsOn = "Enabled"
    )]
    public double CostPercent { get; set; }

    [Setting(
        "Shortest return delay",
        "Base minimum delay after a raid. Stock SPT: Prapor 24 h, Therapist 10 h. Set both delays to 0 for the next check. A server return-time override takes priority.",
        Unit = "h",
        Min = 0,
        DependsOn = "Enabled"
    )]
    public int ReturnHoursMin { get; set; }

    [Setting(
        "Longest return delay",
        "Base maximum delay before the next check. Stock SPT: Prapor 36 h, Therapist 20 h. Keep it at least as high as the shortest delay.",
        Unit = "h",
        Min = 0,
        DependsOn = "Enabled"
    )]
    public int ReturnHoursMax { get; set; }
}

public sealed class HideoutOptions
{
    [Setting(
        "Enable hideout changes",
        "Off keeps Softcore from changing hideout speeds, fuel, workouts and Cultist Circle rewards."
    )]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Construction speed",
        "At 100×, a 100-minute upgrade takes 1 minute. Use 1× to keep the original time.",
        Group = "Build & craft speed",
        Featured = true,
        Unit = "x",
        Min = 0.01
    )]
    public double ConstructionSpeed { get; set; } = 100;

    [Setting(
        "Crafting speed",
        "At 100×, a 100-minute craft takes 1 minute. Use 1× to keep the original time. Special production and other mods’ late-added crafts have separate settings.",
        Group = "Build & craft speed",
        Featured = true,
        Unit = "x",
        Min = 0.01
    )]
    public double CraftSpeed { get; set; } = 100;

    [Setting(
        "Generator fuel use",
        "A full metal tank lasts about 21 hours in stock SPT, or 2 hours at 10×, before bonuses. Water and air filter drain are unchanged.",
        Group = "Build & craft speed",
        Featured = true,
        Unit = "x",
        Min = 0
    )]
    public double FuelConsumptionMultiplier { get; set; } = 10;

    [Setting(
        "Moonshine speed",
        "Shortens moonshine batches without changing ingredients. Stock SPT: about 3 hours per batch before bonuses.",
        Group = "Build & craft speed",
        Unit = "x",
        Min = 0.01
    )]
    public double MoonshineSpeed { get; set; } = 10;

    [Setting(
        "Purified water speed",
        "Stock SPT: 5 h 25 min per batch before bonuses. Faster batches use less of the filter because it drains over time.",
        Group = "Build & craft speed",
        Unit = "x",
        Min = 0.01
    )]
    public double PurifiedWaterSpeed { get; set; } = 10;

    [Setting(
        "Bitcoin production speed",
        "With one GPU, stock SPT takes about 40 hours per coin; 2× cuts that to 20 hours. With HideoutBackport, 2× takes about 42 hours.",
        Group = "Bitcoin Farm",
        Unit = "x",
        Min = 0.01
    )]
    public double BitcoinSpeed { get; set; } = 2;

    [Setting(
        "Speed boost per extra GPU",
        "Efficiency/value per GPU - each beyond the first adds this much to production speed (0.5 adds 50% of the one-GPU speed). SPT's rate is about 0.0412.",
        Group = "Bitcoin Farm",
        Min = 0
    )]
    public double? GpuBoostRate { get; set; } = 0.5;

    [Setting(
        "Use custom Cultist Circle rewards",
        "Change the fixed rewards for sacrificing an exact set of items.",
        Group = "Cultist Circle",
        Data = "cultist"
    )]
    public bool CultistRecipes { get; set; } = true;

    [Setting(
        "Make all fixed rewards repeatable",
        "Get one-time rewards again. If one sacrifice matches several rewards, the Circle picks one at random each time instead of prioritizing one-time rewards.",
        Group = "Cultist Circle"
    )]
    public bool CultistAllRepeatable { get; set; }

    [Setting(
        "Cultist Circle speed",
        "Shortens rituals, including fixed rewards. Stock random rewards take 6, 12 or 14 hours before bonuses. An SPT time override for random rewards takes priority.",
        Group = "Cultist Circle",
        Unit = "x",
        Min = 0.01
    )]
    public double CultistCircleSpeed { get; set; } = 10;

    [Setting(
        "Crafting skill XP rate",
        "Crafting XP tracks time spent crafting. Stock SPT uses an 8-hour interval; at 10× that becomes 48 minutes. Hideout Management XP is separate.",
        Group = "Skills",
        Unit = "x",
        Min = 0.01
    )]
    public double HideoutSkillExpMultiplier { get; set; } = 10;

    [Setting(
        "Gym XP lost with severe muscle pain",
        "Stock SPT: 1 (no XP with severe pain). Use 0.75 to lose 75%, or 0 to keep all XP. Mild pain is unchanged.",
        Group = "Skills",
        Min = 0,
        Max = 1
    )]
    public double? MusclePainGymEffectivity { get; set; } = 0.75;
}

public sealed class CraftingOptions
{
    [Setting(
        "Enable crafting changes",
        "Change ordinary recipes without affecting secure container crafts under Progression."
    )]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Use custom recipes for existing crafts",
        "Change what existing crafts cost and produce. The editor shows the starting recipe, which may already come from a backport.",
        Group = "Recipe changes",
        Featured = true,
        Data = "crafts"
    )]
    public bool CraftChanges { get; set; } = true;

    [Setting(
        "Add new ordinary crafts",
        "Add crafts such as Ophthalmoscope, CALOK-B and stims. Secure containers are controlled under Progression.",
        Group = "Recipe changes",
        Featured = true,
        Note = "Finish crafts in progress before upgrading Softcore or removing a recipe. If a recipe goes away, you may not be able to collect its output.",
        Data = "recipes"
    )]
    public bool NewRecipes { get; set; } = true;

    [Setting(
        "Include crafts added by other mods later",
        "Apply recipe edits and Hideout speeds to crafts loaded later, such as some HideoutBackport recipes. The editor lists them either way.",
        Group = "Mod compatibility"
    )]
    public bool LateRecipes { get; set; }
}

public sealed class ScavCaseOptions
{
    [Setting("Enable Scav Case changes", "Off leaves Scav Case payments, rewards and timers to SPT and other mods.")]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Scav Case Rework",
        "MAJOR rebalance of scav case rewards, FEELS great for single player experience. Changes all cash launches to alcohol for lore-friendly experience (Pevko -> Vodka -> Whiskey -> Moonshine -> Intel). Completely alters internal rewards tiers, makes every launch tier valuable, fair and TARGETABLE for different item tiers. Pevko is very fast, gives 3 common items. Vodka gives 3 to 4 common items, with a chance to give 1 rare item. Whiskey gives 4 to 5 common items, and 1 to 2 rare items. Moonshine is fun for gambling, gives 1 to 3 commons, 0 to 3 rares, 0 to 2 superrare items. Intelligence folder is the most consistent, 3 commons, 3 to 5 rares and 1 superrare.",
        Group = "Runs & rewards",
        Featured = true,
        Data = "scavcase"
    )]
    public bool Rebalance { get; set; } = true;

    [Setting(
        "Better Rewards [SPT Fix]",
        "Filter cheap attachments and boss, quest or broken items out of the reward pool. Turn off replacement runs and use 1× speed to only filter rewards.",
        Group = "Runs & rewards",
        Data = "scavcase"
    )]
    public bool BetterRewards { get; set; } = true;

    [Setting(
        "Scav Case speed",
        "At 10×, a 100-minute run takes 10 minutes. In stock SPT, moonshine takes 4 h 40 min and intelligence takes 5 h 20 min before bonuses.",
        Group = "Runs & rewards",
        Unit = "x",
        Min = 0.01
    )]
    public double Speed { get; set; } = 10;
}

public sealed class ProgressionOptions
{
    [Setting(
        "Enable progression changes",
        "Off stops new Softcore progression changes. It does not reset gear or upgrades saved to your profile."
    )]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Progressive secure containers",
        "New profiles start with a waist pouch, regardless of edition. Craft your way up to Gamma; Peacekeeper no longer sells Beta. Existing profiles keep their gear.",
        Group = "Secure containers",
        Featured = true,
        Data = "recipes"
    )]
    public bool ProgressiveSecureContainers { get; set; } = true;

    [Setting(
        "Bigger secure containers",
        "Increase space in selected containers, from the waist pouch (4×2) to Kappa (5×5). Does not change what you start with.",
        Group = "Secure containers",
        Data = "items"
    )]
    public bool BiggerSecureContainers { get; set; } = true;

    [Setting(
        "Progressive stash",
        "Start at stash level 1 regardless of edition. Stock SPT’s starting stash depends on edition. Existing profiles keep their upgrades.",
        Group = "Stash",
        Featured = true
    )]
    public bool ProgressiveStash { get; set; } = true;

    [Setting(
        "Bigger stashes",
        "Use the configured sizes for each stash tier. Softcore ships with tiers from 50 to 250 rows.",
        Group = "Stash",
        Data = "items"
    )]
    public bool BiggerStash { get; set; } = true;

    [Setting(
        "Stash upgrade cash discount",
        "At 10×, stash upgrades cost one tenth as much money. Stock SPT: 2.5 million ₽, 8.5 million ₽ and 200,000 € for levels 2–4. Parts are still required.",
        Group = "Stash",
        Unit = "x",
        Min = 0.01
    )]
    public double StashCurrencyDivisor { get; set; } = 10;

    [Setting(
        "Stash upgrade loyalty discount",
        "Lower the required trader loyalty by this many levels. Use 0 to keep stock requirements.",
        Group = "Stash",
        Min = 0,
        Max = 3
    )]
    public int StashLoyaltyReduction { get; set; } = 1;

    [Setting(
        "Unlock Collector without earlier quests",
        "Skip the quest prerequisites. You still need the usual hand-ins plus two additional [REDACTED] endgame items.",
        Group = "Quests",
        Featured = true
    )]
    public bool CollectorRedone { get; set; } = true;

    [Setting(
        "Collector unlock level",
        "Your PMC must reach this level before Collector opens. Stock SPT has no direct level requirement; it requires completing earlier quests instead.",
        Group = "Quests",
        Min = 1,
        Max = 79,
        DependsOn = "CollectorRedone"
    )]
    public int CollectorStartLevel { get; set; } = 10;

    [Setting(
        "Ease selected quests",
        "Crisis starts at level 30, Drip-Out needs 10 hand-ins or 20 kills depending on the part, and Circulate needs 50 sales. Colleagues – Part 3 accepts keycards that aren't found in raid.",
        Group = "Quests"
    )]
    public bool QuestTweaks { get; set; } = true;
}

public sealed class MiscellaneousOptions
{
    [Setting(
        "Enable inventory changes",
        "Off leaves inventory rules, cases, stacks and examination to SPT and other mods."
    )]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Remove drop limits in raid",
        "Turn off limits on how many of certain items you can drop in raid, including modded items. Does not change what you can bring in.",
        Group = "Raid inventory rules",
        Featured = true
    )]
    public bool RemoveDiscardLimit { get; set; } = true;

    [Setting(
        "Remove bring-in limits for raids",
        "Turn off limits on how many of certain items, like cash, you can bring into a raid. Does not change what you can drop.",
        Group = "Raid inventory rules",
        Featured = true
    )]
    public bool RemoveRaidItemLimits { get; set; } = true;

    [Setting(
        "Bigger storage cases",
        "Increase space in selected stash cases and the key tool.",
        Group = "Cases & slots",
        Data = "items"
    )]
    public bool BiggerHideoutContainers { get; set; } = true;

    [Setting(
        "More items fit in the SICC case",
        "Adds items accepted by the documents case and the key tool without removing what already fits.",
        Group = "Cases & slots",
        Data = "items"
    )]
    public bool SiccCaseBuff { get; set; } = true;

    [Setting(
        "Allow small cases in special slots",
        "Fit dogtag and injector cases, key tools, keycard holders and wallets in special slots.",
        Group = "Cases & slots"
    )]
    public bool SmallCasesInSpecialSlots { get; set; } = true;

    [Setting(
        "Allow cases in backpacks",
        "Backpacks can carry cases and secure containers. Backpack nesting limits are unchanged.",
        Group = "Cases & slots"
    )]
    public bool RemoveBackpackRestrictions { get; set; } = true;

    [Setting(
        "Ammo stack size",
        "Stock SPT stack sizes vary by ammo. At 10× a stack of 60 becomes 600; use 1× to leave sizes unchanged.",
        Group = "Stacks",
        Unit = "x",
        Min = 1
    )]
    public double AmmoStackMultiplier { get; set; } = 10;

    [Setting(
        "Bigger currency stacks",
        "Softcore raises dollar and euro stacks from 50,000 to 100,000. Shipped rouble and GP coin stacks match stock SPT: 1 million ₽ and 100 GP coins.",
        Group = "Stacks",
        Data = "items"
    )]
    public bool CurrencyStacks { get; set; } = true;

    [Setting(
        "Reduce bots' oversized spare ammo stacks",
        "Cuts bots’ hidden spare ammo stacks so larger stacks don’t weigh them down. Stock SPT can give them up to 20 stacks.",
        Group = "Stacks"
    )]
    public bool BotAmmoStackFix { get; set; } = true;

    [Setting(
        "Make items unknown until examined",
        "Bring back item examination for most gear. Items you've already examined stay known.",
        Group = "Examination",
        Featured = true,
        Data = "items"
    )]
    public bool UnexaminedItems { get; set; } = true;

    [Setting(
        "Time to examine an item",
        "How long it takes to identify an unknown item. Stock SPT: usually 1 second.",
        Group = "Examination",
        Unit = "s",
        Min = 0
    )]
    public double? ExamineTime { get; set; } = 0.2;

}

public sealed class RaidOptions
{
    [Setting("Enable raid changes", "Off keeps Softcore from changing raid lengths, train arrivals or extracts. Softcore ships with every raid change off.")]
    public bool Enabled { get; set; }

    [Setting(
        "Raid length multiplier",
        "Use 1× to keep each map’s raid length. Stock Customs is 40 minutes for PMCs, or 80 at 2×. The multiplier also applies to Scav raids.",
        Group = "Raid length",
        Featured = true,
        Note = "Stock bot waves, bosses and airdrops keep their schedules. Bot Placement System (BPS) 2.1.0 uses the new raid length. For 2× raids, try doubling BPS's per-raid Scav respawn budget (nonWaveSpawnBotsLimitPerPlayer, e.g. 20 to 40), not its limit on Scavs alive at once. Leave stopSpawns alone to keep the same quiet period at the end. For fresh PMCs later, enable BPS's PMC waves and adjust secondsBetweenWaves if needed. Softcore does not edit BPS settings.",
        Unit = "x",
        Min = 0.1
    )]
    public double RaidTimeMultiplier { get; set; } = 1;

    [Setting(
        "Match train arrivals to raid length",
        "Move Reserve and Lighthouse train arrivals to the same point in the raid, or earlier if needed to depart in time. Platform wait time stays the same. At 1×, there is no change.",
        Group = "Raid length"
    )]
    public bool ScaleTrainSchedule { get; set; }

    [Setting(
        "Solo co-op extracts",
        "Stock SPT needs a PMC and a Scav together. With this on, you can pay to leave alone. Softcore ships with a fee of 1,000 dollars. PMCs still get Fence reputation and a gift.",
        Group = "Extracts",
        Featured = true,
        Note = "Fence reputation and Charisma can change the price. Very low Fence reputation can make payment impossible with a non-stackable item. You can set a different item or a cash price for each map.",
        Data = "raid"
    )]
    public bool PaidCoopExtracts { get; set; }

    [Setting(
        "Car extract countdown",
        "How long the car waits after payment. Stock car extracts usually wait 60 seconds.",
        Group = "Extracts",
        Featured = true,
        Unit = "s",
        Min = 1
    )]
    public double? CarExtractTime { get; set; }

    [Setting(
        "Co-op extract countdown",
        "Time until extraction after paying or meeting the normal co-op requirement. Stock co-op exits usually take 8 seconds; Factory Gate on Woods takes 20.",
        Group = "Extracts",
        Unit = "s",
        Min = 1
    )]
    public double? CoopExtractTime { get; set; }

    [Setting(
        "Other extract countdowns",
        "Time to stand in other PMC, Scav or secret extracts. Stock SPT varies by exit. Does not change trains.",
        Group = "Extracts",
        Unit = "s",
        Min = 1
    )]
    public double? ExtractTime { get; set; }
}

public sealed record IntRange(int Min, int Max);
