namespace Softcore.Core;

// User-facing settings, read from config.jsonc. Every default here is the Softcore default, so a missing key
// (or a missing file) behaves like the shipped config. Conventions: one Enabled per section; multipliers and
// speeds use 1 = vanilla; nullable absolute values use null = leave vanilla alone.
// The [Section] and [Setting] texts are the documentation: the web editor shows them, and ConfigWriter writes them
// into config.jsonc as comments.

public sealed class SoftcoreConfig
{
    [Section("General", "Master switch and logging.")]
    public GeneralOptions General { get; set; } = new();

    [Section(
        "Economy",
        "Handbook (trader) prices are the base of every price: flea, traders, scav case tiers.",
        Data = "prices"
    )]
    public EconomyOptions Economy { get; set; } = new();

    [Section(
        "Flea market",
        "A \"pacifist\", barter-only flea market: meds, barter items, food and info, paid for with found-in-raid items.",
        Data = "flea"
    )]
    public FleaOptions Flea { get; set; } = new();

    [Section(
        "Traders",
        "Better sell prices, different buy categories, a pacifist Fence, fair case barters, Skier in euros.",
        Data = "traders"
    )]
    public TradersOptions Traders { get; set; } = new();

    [Section(
        "Insurance",
        "Prapor is the reliable one; Therapist is cheap, good for quick returns of cheap quest loadouts or plain gambling."
    )]
    public InsuranceOptions Insurance { get; set; } = new();

    [Section(
        "Hideout",
        "Much faster construction and crafts, a stronger bitcoin farm, and more fuel use to compensate.",
        Data = "cultist"
    )]
    public HideoutOptions Hideout { get; set; } = new();

    [Section("Crafting", "Rebalanced vanilla recipes and nine new ones.", Data = "crafts")]
    public CraftingOptions Crafting { get; set; } = new();

    [Section(
        "Scav case",
        "Alcohol-only launches with targetable value tiers, and a reward pool without junk.",
        Data = "scavcase"
    )]
    public ScavCaseOptions ScavCase { get; set; } = new();

    [Section(
        "Progression",
        "The stash grows with the hideout, secure containers are earned through crafts, Collector is reachable, and a few quests are less tedious.",
        Data = "recipes"
    )]
    public ProgressionOptions Progression { get; set; } = new();

    [Section(
        "Miscellaneous",
        "Container sizes, special slots, examining, stacks, inventory restrictions, skill leveling and a fix for bots' ammo.",
        Data = "items"
    )]
    public MiscellaneousOptions Miscellaneous { get; set; } = new();

    [Section(
        "Raid",
        "Longer raids with trains that keep up, co-op extracts you pay for like car extracts, and extraction timers.",
        Data = "raid"
    )]
    public RaidOptions Raid { get; set; } = new();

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
    [Setting("Softcore enabled", "Off leaves the whole game vanilla.")]
    public bool Enabled { get; set; } = true;

    [Setting("Debug logging", "Logs every applied feature to the server console.")]
    public bool Debug { get; set; }
}

public sealed class EconomyOptions
{
    [Setting("Economy enabled")]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Flea prices from handbook",
        "Core of the mod: flea base prices come from the handbook (trader) prices through SPT's own flea price generation, not from the live-market dump SPT 3.x used. The three settings below tune it; Vanilla keeps SPT's values. Off leaves the generation exactly as SPT's ragfair.json has it."
    )]
    public bool FleaPricesFromHandbook { get; set; } = true;

    [Setting(
        "Flea price multiplier",
        "Flea base price = handbook price Ã— this. SPT: 1.5. SPT's per-item and per-class exceptions stay (keycards Ã—2.5, Dorm room 314 marked key Ã—1.8).",
        Unit = "x",
        Min = 0,
        DependsOn = "FleaPricesFromHandbook"
    )]
    public double? FleaBaseMultiplier { get; set; }

    [Setting(
        "Craft ingredient markup",
        "Added to the multiplier for items that hideout crafts use. SPT: 0.8. 0 turns it off.",
        Unit = "x",
        Min = 0,
        DependsOn = "FleaPricesFromHandbook"
    )]
    public double? CraftIngredientMarkup { get; set; }

    [Setting(
        "Never below trader price",
        "A flea base price below what the best trader pays for the item is raised to that. SPT: on.",
        DependsOn = "FleaPricesFromHandbook"
    )]
    public bool NeverBelowTraderPrice { get; set; } = true;

    [Setting(
        "Handbook price fixes",
        "Absolute handbook prices for single items (intelligence folder, military flash drive, ...).",
        Data = "prices"
    )]
    public bool HandbookPriceFixes { get; set; } = true;

    [Setting(
        "Ammo box prices from contents",
        "Ammo boxes are worth the rounds inside them; the vanilla handbook prices them flat."
    )]
    public bool AmmoBoxPricesFromContents { get; set; } = true;

    [Setting(
        "Bitcoin price",
        "Handbook price of a Physical Bitcoin, 100k as in 0.12. Flea barter requests use the separate rule in the flea data.",
        Unit = "â‚½",
        Min = 1
    )]
    public double? BitcoinPrice { get; set; } = 100000;
}

public sealed class FleaOptions
{
    [Setting("Flea changes enabled")]
    public bool Enabled { get; set; } = true;

    [Setting(
        "No flea market",
        "The flea opens at level 99, i.e. never; the interface still shows trader offers. Overrides everything else in this section."
    )]
    public bool Disabled { get; set; }

    [Setting(
        "Opens at level",
        "PMC level the flea opens at.",
        Min = 1,
        Max = 99,
        DependsOn = "!Disabled"
    )]
    public int? OpenAtLevel { get; set; } = 5;

    [Setting(
        "Pacifist listings",
        "Core: only meds, barter items, food and info items are offered (handbook categories in the flea data). Quest items never.",
        DependsOn = "!Disabled",
        Data = "flea"
    )]
    public bool PacifistListings { get; set; } = true;

    [Setting(
        "Allow-listed items",
        "Exceptions for craft/barter ingredients, quest equipment, three headsets and legacy preferences. Also opens the PM (t) pistol, VOG-25 ammunition and a Mk47 barrel.",
        DependsOn = "!Disabled",
        Data = "flea"
    )]
    public bool AllowListedItems { get; set; } = true;

    [Setting(
        "Allow-listed price",
        "Flea price multiplier of allow-listed items.",
        Unit = "x",
        Min = 0,
        DependsOn = "AllowListedItems"
    )]
    public double AllowListedPriceMultiplier { get; set; } = 2;

    [Setting(
        "Quest keys",
        "Random-spawn quest keys are offered.",
        DependsOn = "!Disabled",
        Data = "flea"
    )]
    public bool QuestKeys { get; set; } = true;

    [Setting("Quest key price", Unit = "x", Min = 0, DependsOn = "QuestKeys")]
    public double QuestKeysPriceMultiplier { get; set; } = 2;

    [Setting(
        "Marked keys",
        "Marked room keys are offered.",
        DependsOn = "!Disabled",
        Data = "flea"
    )]
    public bool MarkedKeys { get; set; } = true;

    [Setting("Marked key price", Unit = "x", Min = 0, DependsOn = "MarkedKeys")]
    public double MarkedKeysPriceMultiplier { get; set; } = 2;

    [Setting(
        "BSG blacklist hardening",
        "BSG's flea-banned items are never offered, even when another mod makes them sellable, whatever its load order. Items the allow-lists above open stay on the flea.",
        DependsOn = "!Disabled"
    )]
    public bool BsgBlacklistHardening { get; set; } = true;

    [Setting(
        "Barter-only economy",
        "Core: offers ask for found-in-raid or crafted items (meds, barter items, food, info) of similar value instead of money.",
        DependsOn = "!Disabled",
        Data = "flea"
    )]
    public bool BarterOnly { get; set; } = true;

    [Setting(
        "Cash offers",
        "Share of offers still buyable for cash. 0 is a true barter economy (except the cheapest items); 5 to 15 makes item deadlocks rarer.",
        Unit = "%",
        Min = 0,
        Max = 100,
        DependsOn = "BarterOnly"
    )]
    public double CashOfferPercent { get; set; }

    [Setting(
        "Barter value variance",
        "Â± percent between an offer's value and what it asks for. Higher = wilder, more varied trades, and more offers you happen to have an item for. Recommended 20 to 50.",
        Unit = "%",
        Min = 0,
        Max = 100,
        DependsOn = "BarterOnly"
    )]
    public double BarterPriceVariancePercent { get; set; } = 50;

    [Setting(
        "Items per barter",
        "At most this many items asked per offer (2 = \"2 for 1\" barters at most).",
        Min = 1,
        Max = 10,
        DependsOn = "BarterOnly"
    )]
    public int BarterMaxItemCount { get; set; } = 2;

    [Setting(
        "Offers per item",
        "Too low a number made the 3.x server throw client errors on completed trades. Applied with the barter-only economy.",
        Min = 1,
        DependsOn = "BarterOnly"
    )]
    public IntRange OfferItemCount { get; set; } = new(10, 20);

    [Setting(
        "Non-stackable items per offer",
        "Applied with the barter-only economy.",
        Min = 1,
        DependsOn = "BarterOnly"
    )]
    public IntRange NonStackableCount { get; set; } = new(1, 2);

    [Setting(
        "Offer price",
        "Flea prices a bit above value, so looting and crafting beat buying. Variance still gives plenty of good deals.",
        Unit = "x",
        Min = 0.1,
        DependsOn = "!Disabled"
    )]
    public double PriceMultiplier { get; set; } = 1.3;

    [Setting(
        "Pristine offers only",
        "Offered items are always in perfect condition.",
        DependsOn = "!Disabled"
    )]
    public bool PristineOnly { get; set; } = true;

    [Setting(
        "Found-in-raid only barters",
        "Be a man, don't change this: with the price variance, non-FIR barters are close to infinite money.",
        DependsOn = "!Disabled"
    )]
    public bool FoundInRaidOnlyBarters { get; set; } = true;

    [Setting(
        "Player offers never sell",
        "Sets the sell chance of your own offers to 0. 3.11 called this \"sellingOnFlea\" and documented the opposite; see PORTING.md.",
        DependsOn = "!Disabled"
    )]
    public bool DisablePlayerSales { get; set; }
}

public sealed class TradersOptions
{
    [Setting("Trader changes enabled")]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Better sell prices",
        "Traders pay more; each loyalty level adds 5 percentage points of handbook value (coefficients in the trader data).",
        Data = "traders"
    )]
    public bool BetterSellPrices { get; set; } = true;

    [Setting(
        "Alternative buy categories",
        "Therapist replaces broad barter-item buying with medical supplies and household goods; her other categories stay. Ragman also buys valuables, Skier also buys info items.",
        Data = "traders"
    )]
    public bool AlternativeBuyCategories { get; set; } = true;

    [Setting(
        "Pacifist Fence",
        "Fence sells only \"pacifist\" items too, and no presets; with high scav karma his prices get close to what Therapist pays you.",
        Data = "traders"
    )]
    public bool PacifistFence { get; set; } = true;

    [Setting("Fence offer count", Min = 0, DependsOn = "PacifistFence")]
    public int FenceOfferCount { get; set; } = 30;

    [Setting(
        "Fair case barters",
        "Fair prices and barters for hideout cases and the LEDX dogtag barter.",
        Data = "traders"
    )]
    public bool FairCaseBarters { get; set; } = true;

    [Setting(
        "Skier uses euros",
        "Skier trades, pays quest rewards and counts loyalty in euros. Changing this setting converts saved Skier sales totals in either direction after a server restart."
    )]
    public bool SkierUsesEuros { get; set; } = true;

    [Setting(
        "Buy limits",
        "Multiplies per-restock purchase limits for the nine listed vanilla traders, including Ref. Does not change stock or offers added after Softcore; edition bonuses apply afterward.",
        Unit = "x",
        Min = 0
    )]
    public double BuyLimitMultiplier { get; set; } = 2;
}

public sealed class InsuranceOptions
{
    [Setting("Insurance changes enabled")]
    public bool Enabled { get; set; } = true;

    [Setting("Prapor")]
    public TraderInsuranceOptions Prapor { get; set; } =
        new() { ReturnChancePercent = 80, CostPercent = 25 };

    [Setting("Therapist")]
    public TraderInsuranceOptions Therapist { get; set; } =
        new() { ReturnChancePercent = 60, CostPercent = 5 };

    [Setting(
        "Return check interval",
        "How often the server checks for insurance returns.",
        Unit = "s",
        Min = 1
    )]
    public double RunIntervalSeconds { get; set; } = 10;

    [Setting(
        "Storage time",
        "Returned items wait this long in messages. 0 uses each trader's own storage time.",
        Unit = "days",
        Min = 0
    )]
    public double StorageDays { get; set; } = 30;

    [Setting(
        "Attachments kept",
        "Chance a surviving parent item skips all attachment-theft rolls. Other theft rolls can also spare attachments, so this is not the final retention percentage.",
        Unit = "%",
        Min = 0,
        Max = 100
    )]
    public double AttachmentsKeptPercent { get; set; } = 50;
}

public sealed class TraderInsuranceOptions
{
    [Setting("Change this trader's insurance")]
    public bool Enabled { get; set; } = true;

    [Setting("Return chance", Unit = "%", Min = 0, Max = 100, DependsOn = "Enabled")]
    public double ReturnChancePercent { get; set; }

    [Setting(
        "Earliest return",
        "With both return bounds at 0, returns are due after the raid and delivered on the next check. SPT's positive return-time override takes precedence.",
        Unit = "h",
        Min = 0,
        DependsOn = "Enabled"
    )]
    public int ReturnHoursMin { get; set; }

    [Setting("Latest return", Unit = "h", Min = 0, DependsOn = "Enabled")]
    public int ReturnHoursMax { get; set; }

    [Setting(
        "Cost",
        "Share of each insured item's handbook value, rounded up to whole roubles; applied at every loyalty level.",
        Unit = "%",
        Min = 0,
        DependsOn = "Enabled"
    )]
    public double CostPercent { get; set; }
}

public sealed class HideoutOptions
{
    [Setting("Hideout changes enabled")]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Construction speed",
        "Construction times are divided by this.",
        Unit = "x",
        Min = 0.01
    )]
    public double ConstructionSpeed { get; set; } = 100;

    [Setting(
        "Craft speed",
        "Base craft times are divided by this, except bitcoin, moonshine and purified water, which have their own speeds. Secure container recipes get it too, and recipes other mods add later only with Crafting → Recipes added later. SPT's five-second minimum and native time caps still apply.",
        Unit = "x",
        Min = 0.01
    )]
    public double CraftSpeed { get; set; } = 100;

    [Setting(
        "Moonshine speed",
        "Divides moonshine production time only; each bottle still consumes two sugar packs and one purified-water canister.",
        Unit = "x",
        Min = 0.01
    )]
    public double MoonshineSpeed { get; set; } = 10;

    [Setting(
        "Purified water speed",
        "Divides production time. SPT drains filters by elapsed time, so faster production also uses less filter per canister.",
        Unit = "x",
        Min = 0.01
    )]
    public double PurifiedWaterSpeed { get; set; } = 10;

    [Setting(
        "Cultist recipes",
        "Applies the cultist recipe edits, which change, remove or add direct rewards: the fixed rewards for sacrificing exactly the listed items. Their times are before Cultist circle speed.",
        Data = "cultist"
    )]
    public bool CultistRecipes { get; set; } = true;

    [Setting(
        "All cultist recipes repeatable",
        "Removes the one-time flag from every direct reward, including those from the cultist recipe edits: each can be received again and again. Where several rewards share a sacrifice, the circle picks one of them at random every time instead of handing out the one-time ones first."
    )]
    public bool CultistAllRepeatable { get; set; }

    [Setting(
        "Cultist circle speed",
        "Divides normal, bonus and direct ritual times. SPT's craftTimeOverride takes precedence for normal/bonus rituals, but direct swaps use their own times.",
        Unit = "x",
        Min = 0.01
    )]
    public double CultistCircleSpeed { get; set; } = 10;

    [Setting(
        "Crafting skill exp",
        "Crafting time needed per Crafting skill point (vanilla 8 h) is divided by this, to make up for the faster crafts. Hideout Management gets a fixed amount per finished craft and isn't affected. SPT 4.1 stores the result in whole seconds.",
        Unit = "x",
        Min = 0.01
    )]
    public double HideoutSkillExpMultiplier { get; set; } = 10;

    [Setting(
        "Bitcoin farm speed",
        "Base time divided by this. SPT 4.1.6: 1 GPU 40h 16m 40s, 50 GPUs about 13h 20m 13s per bitcoin. Softcore defaults: 20h 8m 20s and about 47m 23s. HideoutBackport's live base time is about twice as long (Softcore defaults: 41h 40m and about 1h 38m). Production pauses when native coin storage is full (normally three).",
        Unit = "x",
        Min = 0.01
    )]
    public double BitcoinSpeed { get; set; } = 2;

    [Setting(
        "GPU efficiency",
        "Each GPU after the first adds this to the production-speed multiplier: time = base / (1 + (GPUs - 1) x rate). SPT 4.1.6 uses 0.041225.",
        Min = 0
    )]
    public double? GpuBoostRate { get; set; } = 0.5;

    [Setting(
        "Fuel consumption",
        "Multiplies generator fuel drain, not water or air-filter drain. At default x10, before bonuses, full metal/expeditionary tanks last about 2h 6m / 1h 16m.",
        Unit = "x",
        Min = 0
    )]
    public double FuelConsumptionMultiplier { get; set; } = 10;

    [Setting(
        "Gym with severe muscle pain",
        "Share of workout experience lost with severe muscle pain: 1 = no training (vanilla), 0.75 = 25% efficiency, 0 = full efficiency. Mild muscle pain loses 0.5 in vanilla.",
        Min = 0,
        Max = 1
    )]
    public double? MusclePainGymEffectivity { get; set; } = 0.75;
}

public sealed class CraftingOptions
{
    [Setting("Crafting changes enabled")]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Craft changes",
        "Rebalance of vanilla recipes around component rarity, usefulness, trader prices and plain lore logic.",
        Data = "crafts"
    )]
    public bool CraftChanges { get; set; } = true;

    [Setting(
        "New recipes",
        "Ophthalmoscope, Obdolbos, CALOK-B, Adrenaline, 3-(b-TG), OLOLO, L1, Trimadol, Meldonin. Secure container recipes belong to Progression.",
        Data = "recipes"
    )]
    public bool NewRecipes { get; set; } = true;

    [Setting(
        "Recipes added later",
        "Other mods can add recipes after Softcore's main pass, such as HideoutBackport's crafts for items from content backports or CratesInAirdrop's contraband box. On: Softcore's late pass (PostLoad + 100) takes them from the running server, applies their craft changes and divides their times by the Hideout speeds, like every other recipe; the craft editor lists them either way. Off: they keep the values their mods gave them."
    )]
    public bool LateRecipes { get; set; }
}

public sealed class ScavCaseOptions
{
    [Setting("Scav case changes enabled")]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Better rewards",
        "Filters cheap or useless items (cheap weapon-specific mods, iron sights, gas blocks, mounts, ...) and boss, quest and broken items out of the reward pool. Safe to use on its own.",
        Data = "scavcase"
    )]
    public bool BetterRewards { get; set; } = true;

    [Setting(
        "Rebalance",
        "Alcohol-only launches (Pevko, vodka, whiskey, moonshine, intel) and new reward tiers: common under 20k, rare 20k to 60k, superrare 60k to 1.2M.",
        Data = "scavcase"
    )]
    public bool Rebalance { get; set; } = true;

    [Setting("Scav case speed", "Scav case times are divided by this.", Unit = "x", Min = 0.01)]
    public double Speed { get; set; } = 10;
}

public sealed class ProgressionOptions
{
    [Setting("Progression changes enabled")]
    public bool Enabled { get; set; } = true;

    [Setting("Progressive stash", "New profiles start with a level 1 stash, whatever the edition.")]
    public bool ProgressiveStash { get; set; } = true;

    [Setting(
        "Bigger stash",
        "Stash sizes from the item data (50/100/150/200/250 rows).",
        Data = "items"
    )]
    public bool BiggerStash { get; set; } = true;

    [Setting(
        "Cheaper stash upgrades",
        "Money requirements of stash upgrades are divided by this.",
        Unit = "x",
        Min = 0.01
    )]
    public double StashCurrencyDivisor { get; set; } = 10;

    [Setting(
        "Easier stash loyalty",
        "Trader loyalty requirements of stash upgrades are lowered by this many levels.",
        Min = 0,
        Max = 3
    )]
    public int StashLoyaltyReduction { get; set; } = 1;

    [Setting(
        "Progressive secure containers",
        "New profiles start with a waist pouch and work up to Gamma through expensive but fair container crafts (recipes of group \"containers\"). Beta is no longer sold by Peacekeeper.",
        Data = "recipes"
    )]
    public bool ProgressiveSecureContainers { get; set; } = true;

    [Setting(
        "Collector redone",
        "Collector starts at the level below with no quest prerequisites, but also asks for two [REDACTED] end-game items."
    )]
    public bool CollectorRedone { get; set; } = true;

    [Setting("Collector start level", Min = 1, Max = 79, DependsOn = "CollectorRedone")]
    public int CollectorStartLevel { get; set; } = 10;

    [Setting(
        "Bigger secure containers",
        "Waist pouch 4x2, Alpha 3x3, Beta 4x3, Epsilon 5x3, Gamma 5x4, Kappa 5x5; the Unheard Gamma and the desecrated Kappa get the same sizes as Gamma and Kappa (item data).",
        Data = "items"
    )]
    public bool BiggerSecureContainers { get; set; } = true;

    [Setting(
        "Quest tweaks",
        "Easier Crisis (level 30), Drip-Out (10 items, 20 kills), Circulate (50 sales) and Colleagues 3 (keycards need not be found in raid)."
    )]
    public bool QuestTweaks { get; set; } = true;
}

public sealed class MiscellaneousOptions
{
    [Setting("Miscellaneous changes enabled")]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Bigger hideout containers",
        "Medicine case, Holodilnick, magazine case, item case, weapon cases and key tool get bigger.",
        Data = "items"
    )]
    public bool BiggerHideoutContainers { get; set; } = true;

    [Setting(
        "SICC case buff",
        "SICC takes everything the documents case takes, plus the key tool. An end-game item you can't easily buy anyway.",
        Data = "items"
    )]
    public bool SiccCaseBuff { get; set; } = true;

    [Setting(
        "Small cases in special slots",
        "Dogtag case, injector case, key tool, keycard holder and wallets fit the special slots."
    )]
    public bool SmallCasesInSpecialSlots { get; set; } = true;

    [Setting(
        "Unexamined items",
        "Reverts BSG making almost every item examined by default.",
        Data = "items"
    )]
    public bool UnexaminedItems { get; set; } = true;

    [Setting("Examine time", "Examine time of every item.", Unit = "s", Min = 0)]
    public double? ExamineTime { get; set; } = 0.2;

    [Setting(
        "No backpack restrictions",
        "Backpacks take cases and secure containers. Never again an unlootable medcase in 314."
    )]
    public bool RemoveBackpackRestrictions { get; set; } = true;

    [Setting(
        "No discard limit",
        "Disables the global anti-RMT discard limits, including items added by other mods; item templates are left unchanged."
    )]
    public bool RemoveDiscardLimit { get; set; } = true;

    [Setting("Ammo stacks", "Ammo stack sizes are multiplied by this.", Unit = "x", Min = 1)]
    public double AmmoStackMultiplier { get; set; } = 10;

    [Setting(
        "Bigger money stacks",
        "Roubles stack to 1M, euros and dollars to 100k, GP coins to 100.",
        Data = "items"
    )]
    public bool CurrencyStacks { get; set; } = true;

    [Setting("No raid item limits", "No limits on how many of an item you can take into a raid.")]
    public bool RemoveRaidItemLimits { get; set; } = true;

    [Setting(
        "Skill exp buffs",
        "Optional; disabled by default. Vitality, Sniper, Surgery and MagDrills x10, WeaponTreatment x100."
    )]
    public bool SkillExpBuffs { get; set; }

    [Setting(
        "Bot ammo stack fix",
        "Bosses spawned with a hidden container full of huge ammo stacks and were overweight; divides their secure-container ammo stack count by the ammo stack multiplier above."
    )]
    public bool BotAmmoStackFix { get; set; } = true;
}

public sealed class RaidOptions
{
    [Setting("Raid changes enabled")]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Raid time multiplier",
        "Every map's raid time is multiplied by this and rounded to whole minutes, which is all the game takes: at 2, Factory 20 → 40 min, Customs 40 → 80, Streets 50 → 100. Scav raids too; SPT still drops scavs in late by its usual share of the raid. The average raid time on the map screen follows. Bot waves, boss spawn times and airdrops keep their vanilla times.",
        Unit = "x",
        Min = 0.1
    )]
    public double RaidTimeMultiplier { get; set; } = 2;

    [Setting(
        "Trains follow the raid time",
        "The arrival window of the Reserve and Lighthouse trains is stretched like the raid time, so the train comes at the same point of the longer raid; how long it waits at the platform stays. A train that could no longer leave before the raid ends arrives early enough to."
    )]
    public bool ScaleTrainSchedule { get; set; } = true;

    [Setting(
        "Paid co-op extracts",
        "Co-op extracts no longer need a PMC and a scav together: pay at them like at a car extract and their countdown starts. The payment, money or an item, per map if you like, is in the raid data. SPT still counts them as co-op extracts, so a PMC using one still gets Fence standing and Fence's gift.",
        Data = "raid"
    )]
    public bool PaidCoopExtracts { get; set; } = true;

    [Setting(
        "Car extract time",
        "Countdown of car extracts after paying. Vanilla: 60 s.",
        Unit = "s",
        Min = 1
    )]
    public double? CarExtractTime { get; set; } = 10;

    [Setting(
        "Co-op extract time",
        "Countdown of co-op extracts, paid or not. Vanilla: 8 s, Factory Gate on Woods 20 s.",
        Unit = "s",
        Min = 1
    )]
    public double? CoopExtractTime { get; set; }

    [Setting(
        "Other extract time",
        "Time to stand in every other extract: PMC, scav and secret ones. Trains keep theirs. Vanilla: mostly 8 or 10 s, secret extracts 15 s.",
        Unit = "s",
        Min = 1
    )]
    public double? ExtractTime { get; set; }
}

public sealed record IntRange(int Min, int Max);
