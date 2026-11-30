using System.Reflection;
using System.Text.Json;
using Softcore;
using Softcore.Core;
using Softcore.Modules;
using Softcore.Web;
using Softcore.Web.Editing;
using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services.Items;
using SPTarkov.Server.Core.Services.Server;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Cloners;
using SPTarkov.Server.Core.Utils.Json;
using Requirement = SPTarkov.Server.Core.Models.Eft.Hideout.Requirement;

// No server, profiles or HTTP routes: all mutations use in-memory fixtures and a unique scratch directory.
var workspace = args.Length > 0 ? System.IO.Path.GetFullPath(args[0]) : FindWorkspace();
var source = System.IO.Path.Combine(workspace, "mods/Softcore/Server");
var data = System.IO.Path.Combine(
    workspace,
    "ref/server-csharp/Libraries/SPTushonka.Server.Assets/SPT_Data"
);
var scratchRoot = Environment.GetEnvironmentVariable("CLAUDE_JOB_DIR") is { } job
    ? System.IO.Path.Combine(job, "tmp")
    : System.IO.Path.GetTempPath();
var scratch = System.IO.Path.Combine(scratchRoot, $"softcore-regression-{Guid.NewGuid():N}");
Directory.CreateDirectory(scratch);
var json = new JsonUtil([new SptJsonConverterRegistrator()]);
var options = JsonUtil.JsonSerializerOptionsNoIndent!;
var cloner = new JsonCloner(options);
var checks = 0;
void Check(bool condition, string message)
{
    checks++;
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
string Snapshot(object? value) => JsonSerializer.Serialize(value, options);
T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), options)!;

var shippedSettings = Read<SoftcoreConfig>(
    System.IO.Path.Combine(AppContext.BaseDirectory, SoftcoreFiles.ConfigFile)
);
Check(
    SettingsCatalog.Fields.All(field => !field.Differs(shippedSettings, DraftSession.Defaults)),
    "Editor defaults match the packaged config, including explicit nulls and settings that differ from C# fallbacks"
);
Check(
    SettingsCatalog.Fields.All(field => !string.IsNullOrWhiteSpace(field.Help)),
    "Every setting has player-facing help"
);
Check(
    SettingsCatalog.Sections.Skip(1).Take(2).Select(section => section.Key).SequenceEqual(["Flea", "Economy"]),
    "Economy follows the Flea market in the configurator"
);
var fleaSettings = SettingsCatalog.Section("Flea")!;
Check(
    fleaSettings.Fields.First(field => !field.IsSectionSwitch) is { Path: "Flea.BarterOnly", Featured: true, Group: "Market rules" },
    "Barter-only economy leads the Flea section and is highlighted"
);
Check(
    SettingsCatalog.Section("Insurance")!.Fields.Select(field => field.Group).Distinct().SequenceEqual([null, "Prapor", "Therapist", "Shared rules"]),
    "Insurance separates its two traders from shared rules"
);
Check(
    SettingsCatalog.Search("nonWaveSpawnBotsLimitPerPlayer").Single().Path == "Raid.RaidTimeMultiplier",
    "Searching for the BPS setting finds the raid length help"
);
Check(
    SettingsCatalog.Field("Economy.BitcoinPrice")!.Format(100000d) == "100000 ₽"
        && SettingsCatalog.Field("Raid.RaidTimeMultiplier")!.Format(2d) == "2×",
    "Rouble and multiplier units render correctly in change summaries"
);

T Clone<T>(T value) => cloner.Clone(value)!;
FeatureRunner Runner()
{
    var run = new FeatureRunner(null, false);
    run.BeginCollecting();
    return run;
}
T Construct<T>(Dictionary<string, object?> inputs) =>
    (T)
        typeof(T)
            .GetConstructors()
            .Single()
            .Invoke(
                typeof(T)
                    .GetConstructors()
                    .Single()
                    .GetParameters()
                    .Select(parameter => inputs.GetValueOrDefault(parameter.Name!))
                    .ToArray()
            );
object? Invoke(object instance, string method, params object?[] arguments) =>
    instance
        .GetType()
        .GetMethod(method, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!
        .Invoke(instance, arguments);
var files = new SoftcoreFiles(new ModHelper(null!, json), json, Silent<SoftcoreFiles>.Create());
typeof(SoftcoreFiles)
    .GetField("<Root>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
    .SetValue(files, scratch);
var configPath = files.PathOf(SoftcoreFiles.ConfigFile);
var warnings = new List<string>();
var templates = new TemplateTable
{
    Items = Read<Dictionary<MongoId, TemplateItem>>(
        System.IO.Path.Combine(data, "database/templates/items.json")
    ),
    Quests = Read<Dictionary<MongoId, Quest>>(
        System.IO.Path.Combine(data, "database/templates/quests.json")
    ),
    Handbook = Read<HandbookBase>(System.IO.Path.Combine(data, "database/templates/handbook.json")),
    Character = [],
    CustomisationStorage = [],
    Prestige = null!,
    RepeatableQuests = null!,
    Customization = [],
    Dialogue = null!,
    Profiles = [],
    Prices = [],
    DefaultEquipmentPresets = [],
    Achievements = [],
    CustomAchievements = [],
    LocationServices = null!,
};
HideoutTable Hideout() =>
    new()
    {
        Areas = Read<List<HideoutArea>>(
            System.IO.Path.Combine(data, "database/hideout/areas.json")
        ),
        Production = Read<HideoutProductionData>(
            System.IO.Path.Combine(data, "database/hideout/production.json")
        ),
        Settings = Read<HideoutSettingsBase>(
            System.IO.Path.Combine(data, "database/hideout/settings.json")
        ),
        CustomAreas = [],
        Customisation = new(),
        Qte = [],
    };
var originalHideout = Hideout();
var validRecipe = Read<RecipeData>(System.IO.Path.Combine(source, "data/recipes.jsonc"))
    .Recipes.First();

// 1/2: existing malformed/null settings must never enable the overhaul or overwrite the user's file.
foreach (
    var invalid in new[]
    {
        "{",
        "null",
        "{\"General\":null}",
        "{\"Insurance\":null}",
        "{\"Insurance\":{\"Prapor\":null}}",
        "{\"Flea\":{\"OfferItemCount\":null}}",
    }
)
{
    File.WriteAllText(configPath, invalid);
    warnings.Clear();
    var config = files.Load<SoftcoreConfig>(SoftcoreFiles.ConfigFile, warnings);
    Check(
        !config.General.Enabled && config.ValidationErrors().Count == 0 && warnings.Count == 1,
        "Invalid settings fail closed with a valid disabled fallback"
    );
    Check(File.ReadAllText(configPath) == invalid, "Invalid source config is untouched");
}
foreach (var section in typeof(SoftcoreConfig).GetProperties())
{
    var config = new SoftcoreConfig();
    section.SetValue(config, null);
    Check(
        config.ValidationErrors().Any(error => error.Contains(section.Name)),
        "Every null section is rejected: " + section.Name
    );
}
File.Delete(configPath);
var startupState = new SoftcoreState();
files.LoadAll(startupState);
Check(
    File.Exists(configPath) && startupState.Config.General.Enabled,
    "Only a missing first-run config is initialized with enabled defaults"
);

// 3/6: reject missing templates and invalid required entries, never publish incomplete costs or gates.
var absent = "ffffffffffffffffffffffff";
var badRecipe = Clone(validRecipe);
badRecipe.Product = absent;
Check(
    Db.BuildRecipe(badRecipe, templates, Runner()) is null,
    "Unknown output template is rejected"
);
Check(
    Db.BuildRecipe(validRecipe, templates, Runner()) is not null,
    "Valid container recipe still builds"
);
foreach (
    var invalid in new RequirementData[]
    {
        new() { Item = "MISSPELLED_INGREDIENT" },
        new() { Tool = absent },
        new() { Resource = absent },
        new() { Quest = "not-an-id" },
        new() { Quest = absent },
        new() { Area = "UnknownArea" },
        new() { Item = "", Tool = "" },
        null!,
    }
)
{
    var recipe = Clone(validRecipe);
    recipe.Requirements.Add(invalid);
    Check(
        Db.BuildRecipe(recipe, templates, Runner()) is null,
        "Invalid required entry rejects entire recipe"
    );
    var production = new HideoutProductionData { Recipes = [] };
    Db.AddRecipes(production, [recipe], _ => true, templates, Runner());
    Check(production.Recipes.Count == 0, "Invalid recipe is never published");
    var native = Clone(originalHideout.Production.Recipes!.First());
    var before = Snapshot(native);
    var change = new CraftChange
    {
        Requirements = [invalid],
        Count = 999,
        Time = 999,
    };
    Check(
        !CraftingModule.Apply(native, change, templates, Runner(), "test")
            && Snapshot(native) == before,
        "Invalid replacement leaves whole craft untouched"
    );
    change = new CraftChange
    {
        AllCounts = 999,
        Add = [invalid],
        Count = 999,
    };
    Check(
        !CraftingModule.Apply(native, change, templates, Runner(), "test")
            && Snapshot(native) == before,
        "Invalid extra prerequisite leaves whole craft untouched"
    );
}
var swapRecipe = Clone(
    originalHideout.Production.Recipes!.First(recipe =>
        recipe.Requirements!.Any(requirement => requirement.TemplateId is not null)
    )
);
var swapBefore = Snapshot(swapRecipe);
var swapFrom = Refs.ItemName(
    swapRecipe
        .Requirements!.First(requirement => requirement.TemplateId is not null)
        .TemplateId!.Value
);
Check(
    !CraftingModule.Apply(
        swapRecipe,
        new CraftChange
        {
            Swap = new() { [swapFrom] = absent },
            Count = 999,
        },
        templates,
        Runner(),
        "test"
    )
        && Snapshot(swapRecipe) == swapBefore,
    "Unknown swap replacement leaves craft untouched"
);

// 7: round-trip all vanilla requirement types and metadata, not just known examples.
foreach (var recipe in originalHideout.Production.Recipes!)
{
    var converted = CraftDraft.ToData(recipe.Requirements ?? []);
    var restored = Db.BuildRequirements(Clone(converted), templates, Runner(), "roundtrip");
    Check(
        restored is not null && Snapshot(restored) == Snapshot(recipe.Requirements ?? []),
        "Lossless native requirements: " + recipe.Id
    );
}
var akm = originalHideout.Production.Recipes.First(recipe =>
    recipe.Id.ToString() == "600a9955ba91d953182d69f0"
);
Check(
    akm.Requirements!.Any(requirement => requirement.IsFunctional == true),
    "AKM donor fixture requires functional weapon"
);
var water = originalHideout.Production.Recipes.First(recipe =>
    recipe.EndProduct == ItemTpl.DRINK_CANISTER_WITH_PURIFIED_WATER
);
Check(
    CraftDraft
        .ToData(water.Requirements!)
        .Any(requirement => requirement.Resource is not null && requirement.Count == 66),
    "Purified-water resource requirement is retained"
);
var future = new Requirement
{
    Type = "FutureRequirement",
    IsFunctional = true,
    GameVersions = ["test"],
    Resource = 7,
    IsEncoded = true,
    IsSpawnedInSession = true,
};
Check(
    Snapshot(Db.BuildRequirements(CraftDraft.ToData([future]), templates, Runner(), "future"))
        == Snapshot(new[] { future }),
    "Unknown native types and flags are preserved"
);

// 15: metadata-only changes persist; private form edits do not mutate shared data before commit.
var noteDraft = CraftDraft.From(akm, null);
noteDraft.Note = "Keep this recipe note";
Check(noteDraft.ToChange()?.Note == noteDraft.Note, "Note-only change is retained");
var existingChange = new CraftChange
{
    Requirements = CraftDraft.ToData(akm.Requirements!),
    Note = "old",
};
var isolated = CraftDraft.From(akm, existingChange);
isolated.Requirements[0].Level = 999;
Check(
    existingChange.Requirements![0].Level != 999,
    "Selected craft form owns its requirement data"
);
var committed = isolated.ToChange()!;
isolated.Requirements[0].Level = 998;
Check(
    committed.Requirements![0].Level == 999,
    "Committed change is detached from subsequent form edits"
);

// 9: serialize first; a failed replacement never truncates the active file or damages its backup.
files.Save("atomic.jsonc", new { Count = 1 });
files.Save("atomic.jsonc", new { Count = 2 });
var activePath = files.PathOf("atomic.jsonc");
var active = File.ReadAllText(activePath);
var backup = File.ReadAllText(activePath + ".bak");
try
{
    files.Save("atomic.jsonc", new ExplodingData());
    Check(false, "Serialization should fail");
}
catch (Exception exception)
    when (exception is InvalidOperationException or TargetInvocationException) { }
Check(
    File.ReadAllText(activePath) == active && File.ReadAllText(activePath + ".bak") == backup,
    "Serialization failure leaves file and backup untouched"
);
using (var locked = new FileStream(activePath, FileMode.Open, FileAccess.Read, FileShare.Read))
{
    try
    {
        files.Save("atomic.jsonc", new { Count = 3 });
        Check(false, "Locked-file replacement should fail");
    }
    catch (IOException) { }
}
Check(
    File.ReadAllText(activePath) == active && File.ReadAllText(activePath + ".bak") == backup,
    "Failed replace leaves both valid versions untouched"
);
Check(!Directory.GetFiles(scratch, ".*.tmp").Any(), "Failed replacement cleans its temporary file");
files.Save("atomic.jsonc", new { Count = 4 });
Check(
    File.ReadAllText(activePath + ".bak") == active,
    "Successful replacement backs up exact previous file"
);

// 4/13: invalid barter arithmetic is rejected; midpoint purchase limits match Math.round for positive values.
var offer = new Item
{
    Id = new MongoId(),
    Template = ItemTpl.SECURE_CONTAINER_ALPHA,
    Upd = new Upd { BuyRestrictionMax = 1 },
};
var barter = new BarterScheme
{
    Template = ItemTpl.MONEY_ROUBLES,
    Count = 100,
    Level = 17,
    OnlyFunctional = true,
};
var traders = new TradersTable
{
    [Traders.PRAPOR] = new Trader
    {
        Base = null!,
        Assort = new TraderAssort
        {
            Items = [offer],
            BarterScheme = new()
            {
                [offer.Id] =
                [
                    [barter],
                ],
            },
            LoyalLevelItems = [],
        },
        Dialogue = [],
        QuestAssort = [],
    },
};
var state = new SoftcoreState();
var rule = new BarterChange
{
    Trader = "PRAPOR",
    Item = "SECURE_CONTAINER_ALPHA",
    IfRequires = "MONEY_ROUBLES",
};
state.Traders.Barters = [rule];
var traderModule = new TraderModule(state, templates, traders, null!);
foreach (var divisor in new[] { 0d, -1, double.NaN, double.PositiveInfinity, double.Epsilon })
{
    rule.DivideBy = divisor;
    var before = Snapshot(traders);
    var run = Runner();
    Invoke(traderModule, "Barters", run);
    Check(
        Snapshot(traders) == before && run.CurrentWarnings.Count > 0,
        "Invalid/overflowing divisor is rejected: " + divisor
    );
}
rule.DivideBy = 1;
rule.Add = double.PositiveInfinity;
Invoke(traderModule, "Barters", Runner());
Check(barter.Count == 100, "Non-finite addition is rejected");
rule.Add = null;
rule.SetCount = double.NaN;
Invoke(traderModule, "Barters", Runner());
Check(barter.Count == 100, "Non-finite fixed count is rejected");
rule.SetCount = 3;
rule.DivideBy = 0;
Invoke(traderModule, "Barters", Runner());
Check(
    barter.Count == 3 && barter.Level == 17 && barter.OnlyFunctional == true,
    "Fixed count does not divide and preserves native metadata"
);
Invoke(traderModule, "BuyLimits", 2.5);
Check(offer.Upd!.BuyRestrictionMax == 3, "1 x 2.5 rounds to 3");
offer.Upd.BuyRestrictionMax = 5;
Invoke(traderModule, "BuyLimits", 0.5);
Check(offer.Upd.BuyRestrictionMax == 3, "5 x 0.5 rounds to 3");
Invoke(traderModule, "BuyLimits", 0d);
Check(offer.Upd.BuyRestrictionMax == 0, "Zero multiplier remains supported");

// Skier: simulate fresh server starts and SPT profile saves, without using any player files.
{
    const string currencyKey = "odtSoftcoreSkierSalesCurrency";
    const double euroPrice = 134;
    static SptProfile Profile(double sales, double standing = 0.8) =>
        new()
        {
            CharacterData = new Characters
            {
                PmcData = new PmcData
                {
                    Info = new() { Level = 42, Experience = 10_000_000 },
                    TradersInfo = new()
                    {
                        [Traders.SKIER] = new() { SalesSum = sales, Standing = standing, LoyaltyLevel = 4 },
                        [Traders.PEACEKEEPER] = new() { SalesSum = 700, LoyaltyLevel = 2 },
                    },
                },
                ScavData = new PmcData { TradersInfo = new() { [Traders.SKIER] = new() { SalesSum = 42 } } },
            },
        };
    static TraderInfo Ledger(SptProfile profile) => profile.CharacterData!.PmcData!.TradersInfo![Traders.SKIER];
    var skierDirectory = System.IO.Path.Combine(data, $"database/traders/{Traders.SKIER}");
    var skierGlobals = Read<GlobalTable>(System.IO.Path.Combine(data, "database/globals.json"));
    var skierTemplates = templates with { Quests = Clone(templates.Quests) };
    var unmarked = Profile(1_072_000);
    var legacyEuro = Profile(3500);
    (legacyEuro.ExtensionData ??= [])[currencyKey] = "EUR";
    legacyEuro = Clone(legacyEuro);
    var empty = new SptProfile();
    var unknown = Profile(42);
    (unknown.ExtensionData ??= [])[currencyKey] = "unknown";
    var vanilla = Profile(73_000);
    var invalid = Profile(50_000);
    invalid.ProfileInfo = new();
    invalid.ProfileInfo.GetType().GetProperty("InvalidOrUnloadableProfile")!.SetValue(invalid.ProfileInfo, true);
    var originalQuests = Snapshot(skierTemplates.Quests);
    var originalPmcLevel = unmarked.CharacterData!.PmcData!.Info!.Level;
    var peacekeeper = Snapshot(unmarked.CharacterData.PmcData.TradersInfo![Traders.PEACEKEEPER]);
    var scav = Snapshot(unmarked.CharacterData.ScavData);

    (SkierProfileCurrency Router, Trader Trader) Start(bool enabled, params SptProfile[] profiles)
    {
        var trader = new Trader
        {
            Base = Read<TraderBase>(System.IO.Path.Combine(skierDirectory, "base.json")),
            Assort = Read<TraderAssort>(System.IO.Path.Combine(skierDirectory, "assort.json")),
            Dialogue = [],
            QuestAssort = [],
        };
        var db = new TradersTable { [Traders.SKIER] = trader };
        var settings = new SoftcoreState
        {
            Config = new SoftcoreConfig
            {
                Traders = new TradersOptions
                {
                    SkierUsesEuros = enabled,
                    BetterSellPrices = false,
                    AlternativeBuyCategories = false,
                    FairCaseBarters = false,
                    PacifistFence = false,
                    BuyLimitMultiplier = 1,
                },
            },
        };
        var startupTemplates = skierTemplates with { Quests = Clone(skierTemplates.Quests) };
        var run = Runner();
        new TraderModule(settings, startupTemplates, db, null!).Apply(run);
        var router = new SkierProfileCurrency(startupTemplates, db, skierGlobals);
        foreach (var profile in profiles)
        {
            var before = Snapshot(profile);
            router.HandleLoad(profile);
            Check(Snapshot(profile) == before, "The SPT startup load precedes currency reconciliation");
        }
        Invoke(router, "Initialize", enabled, profiles, run);
        Check(trader.Base.Currency == (enabled ? CurrencyType.EUR : CurrencyType.RUB), "Skier currency matches the flag");
        var euroOffer = trader.Assort.Items.First(item => item.Template == ItemTpl.MONEY_EUROS);
        Check(trader.Assort.BarterScheme[euroOffer.Id][0][0].Template == ItemTpl.MONEY_ROUBLES,
            "Skier still sells euros for roubles in both modes");
        Check(enabled != (Snapshot(startupTemplates.Quests) == originalQuests), "Only euro mode changes quest payouts");
        return (router, trader);
    }

    var (euroRouter, euroTrader) = Start(true, unmarked, legacyEuro, empty, invalid, unknown);
    Check(euroTrader.Base.LoyaltyLevels![1].MinSalesSum == 5970, "Skier has euro thresholds in euro mode");
    Check(Ledger(unmarked).SalesSum == 8000 && Ledger(unmarked).LoyaltyLevel == 2,
        "Enabling euro mode converts existing RUB once and corrects cached loyalty");
    Check(Ledger(legacyEuro).SalesSum == 3500 && Ledger(invalid).SalesSum == 50_000 && Ledger(unknown).SalesSum == 42,
        "Already-euro, invalid and unknown-currency saves are not changed");
    Check(empty.ExtensionData is null or { Count: 0 }, "Profiles without Skier data are left unmarked");
    Check(Ledger(unmarked).Standing == 0.8 && unmarked.CharacterData.PmcData!.Info!.Level == originalPmcLevel
        && Snapshot(unmarked.CharacterData.PmcData.TradersInfo![Traders.PEACEKEEPER]) == peacekeeper
        && Snapshot(unmarked.CharacterData.ScavData) == scav,
        "Skier reconciliation leaves the PMC level, standing, other traders and Scav untouched");
    var created = Profile(2_600_020);
    euroRouter.HandleLoad(created);
    Check(Ledger(created).SalesSum == 2_600_020 / euroPrice && Ledger(created).LoyaltyLevel == 4,
        "Profiles created or wiped after startup get the same conversion, even with nonzero starter totals");
    euroRouter.HandleLoad(created);
    Check(Ledger(created).SalesSum == 2_600_020 / euroPrice, "Re-loading a marked profile is idempotent");

    Ledger(unmarked).SalesSum += 321;
    unmarked = Clone(unmarked);
    Start(true, unmarked);
    Check(Ledger(unmarked).SalesSum == 8321, "A serialized EUR marker survives a restart");
    var (_, rubTrader) = Start(false, unmarked, vanilla, legacyEuro);
    Check(rubTrader.Base.LoyaltyLevels![1].MinSalesSum == 800_000, "Turning euro mode off leaves vanilla thresholds");
    Check(Ledger(unmarked).SalesSum == 8321 * euroPrice && Ledger(unmarked).LoyaltyLevel == 2,
        "Turning euro mode off converts back to RUB, including new euro trade volume");
    Check(Ledger(legacyEuro).SalesSum == 3500 * euroPrice && Ledger(legacyEuro).LoyaltyLevel == 1,
        "An older save explicitly marked EUR can switch directly to RUB");
    Check(Ledger(vanilla).SalesSum == 73_000 && vanilla.ExtensionData?.ContainsKey(currencyKey) != true,
        "Vanilla unmarked saves are untouched when euro mode is off");
    Ledger(unmarked).SalesSum += 654;
    unmarked = Clone(unmarked);
    Start(false, unmarked);
    Check(Ledger(unmarked).SalesSum == 8321 * euroPrice + 654, "A serialized RUB marker survives a restart");
    Start(true, unmarked);
    Check(Ledger(unmarked).SalesSum == (8321 * euroPrice + 654) / euroPrice,
        "Turning back on preserves RUB trade volume and doesn't round away part of the total");
}

// 5: native crafting-XP interval is always positive, including extreme valid multipliers.
foreach (var multiplier in new[] { 100000d, double.MaxValue, 10d, 1d, 0.0000001d })
{
    var localState = new SoftcoreState();
    localState.Config.Hideout.HideoutSkillExpMultiplier = multiplier;
    var hideoutConfig = Read<HideoutConfig>(System.IO.Path.Combine(data, "configs/hideout.json"));
    var globals = Read<GlobalTable>(System.IO.Path.Combine(data, "database/globals.json"));
    new HideoutModule(localState, Hideout(), globals, hideoutConfig, templates).Apply(Runner());
    Check(
        hideoutConfig.HoursForSkillCrafting >= 1,
        "Positive native XP divisor at multiplier " + multiplier
    );
    if (multiplier >= 100000)
    {
        Check(hideoutConfig.HoursForSkillCrafting == 1, "Extreme multiplier clamps to one second");
    }
}

// 11: vanilla explicit times receive speeds, while new non-container recipes keep written times.
foreach (var hideoutEnabled in new[] { true, false })
{
    var localState = new SoftcoreState();
    localState.Config.Crafting.Enabled = true;
    localState.Config.Hideout.Enabled = hideoutEnabled;
    var hideout = Hideout();
    var vanilla = hideout.Production.Recipes!.First(recipe =>
        recipe.EndProduct != ItemTpl.BARTER_PHYSICAL_BITCOIN
        && recipe.EndProduct != ItemTpl.DRINK_CANISTER_WITH_PURIFIED_WATER
        && recipe.EndProduct != ItemTpl.DRINK_BOTTLE_OF_FIERCE_HATCHLING_MOONSHINE
    );
    localState.Crafts.Crafts =
    [
        new CraftChange
        {
            Recipe = vanilla.Id.ToString(),
            Product = Refs.ItemName(vanilla.EndProduct),
            Time = 3600,
        },
    ];
    var added = Clone(validRecipe);
    added.Group = "crafts";
    added.Id = new MongoId().ToString();
    added.Time = 3600;
    localState.Recipes.Recipes = [added];
    var crafting = new CraftingModule(localState, hideout, templates);
    crafting.ApplyChangesBeforeHideout(Runner());
    if (hideoutEnabled)
    {
        new HideoutModule(
            localState,
            hideout,
            Read<GlobalTable>(System.IO.Path.Combine(data, "database/globals.json")),
            Read<HideoutConfig>(System.IO.Path.Combine(data, "configs/hideout.json")),
            templates
        ).Apply(Runner());
    }
    crafting.Apply(Runner());
    Check(
        vanilla.ProductionTime == (hideoutEnabled ? 36 : 3600),
        "Explicit time respects Hideout enabled gate"
    );
    Check(
        hideout
            .Production.Recipes!.Single(recipe => recipe.Id.ToString() == added.Id)
            .ProductionTime == 3600,
        "New recipe keeps its written time"
    );
}

// Exercise the real startup dispatcher, not only the individual phase methods.
foreach (var craftingEnabled in new[] { true, false })
foreach (var hideoutEnabled in new[] { true, false })
foreach (var changesEnabled in new[] { true, false })
{
    var config = new SoftcoreConfig();
    config.Economy.Enabled =
        config.Flea.Enabled =
        config.Traders.Enabled =
        config.Insurance.Enabled =
            false;
    config.Progression.Enabled = config.ScavCase.Enabled = config.Miscellaneous.Enabled = false;
    config.Crafting.Enabled = craftingEnabled;
    config.Crafting.CraftChanges = changesEnabled;
    config.Hideout.Enabled = hideoutEnabled;
    var hideout = Hideout();
    var vanilla = hideout.Production.Recipes!.First(recipe =>
        recipe.EndProduct != ItemTpl.BARTER_PHYSICAL_BITCOIN
        && recipe.EndProduct != ItemTpl.DRINK_CANISTER_WITH_PURIFIED_WATER
        && recipe.EndProduct != ItemTpl.DRINK_BOTTLE_OF_FIERCE_HATCHLING_MOONSHINE
    );
    var originalTime = vanilla.ProductionTime;
    var addition = Clone(validRecipe);
    addition.Group = "crafts";
    addition.Id = new MongoId().ToString();
    addition.Time = 3600;
    files.Save(SoftcoreFiles.ConfigFile, config);
    files.Save(
        SoftcoreFiles.CraftsFile,
        new CraftData
        {
            Crafts =
            [
                new CraftChange
                {
                    Recipe = vanilla.Id.ToString(),
                    Product = Refs.ItemName(vanilla.EndProduct),
                    Time = 3600,
                },
            ],
        }
    );
    files.Save(SoftcoreFiles.RecipesFile, new RecipeData { Recipes = [addition] });
    var local = new SoftcoreState();
    var common = new Dictionary<string, object?> { ["state"] = local };
    var mod = Construct<SoftcoreMod>(
        new()
        {
            ["logger"] = Silent<SoftcoreMod>.Create(),
            ["files"] = files,
            ["state"] = local,
            ["templates"] = templates,
            ["hideout"] = hideout,
            ["cloner"] = cloner,
            ["saves"] = Construct<SaveServer>([]),
            ["skierProfiles"] = new SkierProfileCurrency(templates, new TradersTable(), null!),
            ["ragfairConfig"] = Read<RagfairConfig>(
                System.IO.Path.Combine(data, "configs/ragfair.json")
            ),
            ["economy"] = Construct<EconomyModule>(common),
            ["flea"] = Construct<FleaModule>(common),
            ["traders"] = Construct<TraderModule>(common),
            ["insurance"] = Construct<InsuranceModule>(common),
            ["progression"] = Construct<ProgressionModule>(common),
            ["scavCase"] = Construct<ScavCaseModule>(common),
            ["miscellaneous"] = Construct<MiscellaneousModule>(common),
            ["hideoutModule"] = new HideoutModule(
                local,
                hideout,
                Read<GlobalTable>(System.IO.Path.Combine(data, "database/globals.json")),
                Read<HideoutConfig>(System.IO.Path.Combine(data, "configs/hideout.json")),
                templates
            ),
            ["crafting"] = new CraftingModule(local, hideout, templates),
        }
    );
    await mod.OnLoadAsync(CancellationToken.None);
    var baseTime = craftingEnabled && changesEnabled ? 3600 : originalTime;
    var expected = hideoutEnabled
        ? Math.Ceiling((baseTime ?? 0) / config.Hideout.CraftSpeed)
        : baseTime;
    Check(
        vanilla.ProductionTime == expected,
        "Startup honors Crafting/Hideout/CraftChanges gates and phase order"
    );
    Check(
        hideout.Production.Recipes!.Any(recipe => recipe.Id.ToString() == addition.Id)
            == craftingEnabled,
        "Startup gates new recipes separately"
    );
    Check(
        !local.Results.Any(result => result.Status == FeatureStatus.Failed),
        "Startup pipeline has no failed features"
    );
}

// Recipes added later: the main pass defers changes for recipes it can't find; the late pass (the real
// SoftcoreLateLoad) applies them and the Hideout speeds to recipes other mods added, only with Crafting.LateRecipes.
foreach (var lateOn in new[] { true, false })
foreach (var hideoutOn in new[] { true, false })
{
    var local = new SoftcoreState();
    local.Config.Crafting.LateRecipes = lateOn;
    local.Config.Hideout.Enabled = hideoutOn;
    local.Config.Miscellaneous.Enabled = false;
    var hideout = Hideout();
    local.VanillaRecipes = Clone(hideout.Production.Recipes!);
    var basis = hideout.Production.Recipes!.First(recipe =>
        recipe.EndProduct != ItemTpl.BARTER_PHYSICAL_BITCOIN
        && recipe.EndProduct != ItemTpl.DRINK_CANISTER_WITH_PURIFIED_WATER
        && recipe.EndProduct != ItemTpl.DRINK_BOTTLE_OF_FIERCE_HATCHLING_MOONSHINE
    );
    var late = Clone(basis);
    late.Id = new MongoId();
    late.ProductionTime = 3600;
    late.Count = 1;
    var lateMoonshine = Clone(
        hideout.Production.Recipes!.First(recipe =>
            recipe.EndProduct == ItemTpl.DRINK_BOTTLE_OF_FIERCE_HATCHLING_MOONSHINE
        )
    );
    lateMoonshine.Id = new MongoId();
    lateMoonshine.ProductionTime = 3600;
    var product = Refs.ItemName(late.EndProduct);
    var missing = new MongoId().ToString();
    local.Crafts.Crafts =
    [
        new CraftChange { Recipe = late.Id.ToString(), Product = product, Count = 7 },
        new CraftChange { Recipe = missing, Product = product, Count = 2 },
    ];
    var own = Clone(validRecipe);
    own.Id = new MongoId().ToString();
    local.Recipes.Recipes = [own];

    var hideoutModule = new HideoutModule(
        local,
        hideout,
        Read<GlobalTable>(System.IO.Path.Combine(data, "database/globals.json")),
        Read<HideoutConfig>(System.IO.Path.Combine(data, "configs/hideout.json")),
        templates
    );
    var crafting = new CraftingModule(local, hideout, templates);
    var mainRun = Runner();
    crafting.ApplyChangesBeforeHideout(mainRun);
    Check(
        mainRun.Results.Single().Warnings.Count == (lateOn ? 0 : 2),
        "Main pass leaves recipes it can't find to the late pass only with LateRecipes"
    );

    // Softcore's own new recipe and two recipes of a mod that loads after the main pass.
    var ownBuilt = Db.BuildRecipe(own, templates, Runner());
    Check(ownBuilt is not null, "Fixture: Softcore's recipe builds");
    hideout.Production.Recipes!.Add(ownBuilt!);
    hideout.Production.Recipes!.Add(late);
    hideout.Production.Recipes!.Add(lateMoonshine);
    var lateLoad = Construct<SoftcoreLateLoad>(
        new()
        {
            ["logger"] = Silent<SoftcoreMod>.Create(),
            ["files"] = files,
            ["state"] = local,
            ["cloner"] = cloner,
            ["crafting"] = crafting,
            ["hideoutModule"] = hideoutModule,
            ["miscellaneous"] = Construct<MiscellaneousModule>(new() { ["state"] = local }),
        }
    );
    await lateLoad.OnLoadAsync(CancellationToken.None);

    Check(
        local.LateRecipes.Select(recipe => recipe.Id).ToHashSet().SetEquals([late.Id, lateMoonshine.Id]),
        "Late recipes are the new ones that are neither vanilla nor Softcore's own"
    );
    Check(
        local.LateRecipes.All(recipe => recipe.ProductionTime == 3600)
            && local.LateRecipes.Single(recipe => recipe.Id == late.Id).Count == 1,
        "The editor's copies keep the recipes as their mod added them"
    );
    var result = local.Results.Single(result => result.Feature == "Recipes added later");
    Check(
        result.Status == (lateOn ? FeatureStatus.Warning : FeatureStatus.Disabled),
        "Recipes added later runs only when enabled"
    );
    Check(late.Count == (lateOn ? 7 : 1), "The late pass applies craft changes to late recipes");
    var sped = lateOn && hideoutOn;
    Check(
        late.ProductionTime == (sped ? Math.Ceiling(3600 / local.Config.Hideout.CraftSpeed) : 3600)
            && lateMoonshine.ProductionTime
                == (sped ? Math.Ceiling(3600 / local.Config.Hideout.MoonshineSpeed) : 3600),
        "Late recipes get the Hideout speed of their product, only with Hideout on"
    );
    Check(
        Snapshot(basis) == Snapshot(local.VanillaRecipes.Single(recipe => recipe.Id == basis.Id)),
        "The late pass leaves recipes of the main pass alone"
    );
    if (lateOn)
    {
        Check(
            result.Warnings.Count == 1 && result.Warnings[0].Contains(missing),
            "The late pass warns about a recipe that never appeared"
        );
    }
}

// 12: early reward filtering leaves the shared handbook cache untouched for subsequent mod edits.
var itemConfig = Read<ItemConfig>(System.IO.Path.Combine(data, "configs/item.json"));
var handbook = new HandbookHelper(null!, templates, itemConfig, cloner);
var season = Construct<SeasonalEventService>([]);
var scavConfig = Read<ScavCaseConfig>(System.IO.Path.Combine(data, "configs/scavcase.json"));
var scavState = new SoftcoreState
{
    ScavCase = Read<ScavCaseData>(System.IO.Path.Combine(source, "data/scavcase.jsonc")),
};
var scavHideout = Hideout();
var scavModule = new ScavCaseModule(
    scavState,
    templates,
    new TradersTable(),
    scavHideout,
    scavConfig,
    new ItemFilterService(itemConfig),
    season
);
Invoke(scavModule, "BetterRewards", Runner());
Check(
    typeof(HandbookHelper)
        .GetField("_handbookPriceCache", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(handbook)
        is null,
    "Reward filter does not initialize shared handbook cache"
);
var priced = templates.Handbook.Items.First(item =>
    !itemConfig.HandbookPriceOverride.ContainsKey(item.Id)
);
priced.Price = 1234567;
Check(
    handbook.GetTemplatePrice(priced.Id) == 1234567,
    "First native lookup sees a later handbook price edit"
);
var launch = Clone(scavState.ScavCase.Recipes.First());
launch.Requirements.Add(new RequirementData { Item = absent });
scavState.ScavCase.Recipes = [launch];
var launchesBefore = Snapshot(scavHideout.Production.ScavRecipes);
Invoke(scavModule, "Rebalance", Runner());
Check(
    Snapshot(scavHideout.Production.ScavRecipes) == launchesBefore,
    "Invalid scav launch retains vanilla launches"
);

// 16: Harden the vanilla bans without permanently banning mod items; exclude WTT dogtags from barters explicitly.
var fleaData = Read<FleaData>(System.IO.Path.Combine(source, "data/flea.jsonc"));
// The flea rules' note marks the dogtags. The Scav Case blacklist holds them too, next to other WTT items.
var scavBlacklist = Read<ScavCaseData>(System.IO.Path.Combine(source, "data/scavcase.jsonc"))
    .RewardItemBlacklist.Where(MongoId.IsValidMongoId)
    .Select(id => new MongoId(id))
    .ToHashSet();
var dogtagRules = fleaData.BarterRequestPrices
    .Where(rule => rule.Price == 0 && rule.Note == "WTT-ContentBackport Dogtags")
    .Select(rule => new MongoId(rule.Item))
    .ToArray();
var wttDogtags = dogtagRules.ToHashSet();
Check(dogtagRules.Length == 43 && wttDogtags.Count == 43 && wttDogtags.IsSubsetOf(scavBlacklist),
    "Flea has one explicit barter exclusion for each of the 43 WTT dogtags, all in the Scav Case blacklist");
var vanillaItemsPath = System.IO.Path.Combine(data, "database/templates/items.json");
var bitcoin = ItemTpl.BARTER_PHYSICAL_BITCOIN;
var knossos = ItemTpl.KEY_KNOSSOS_LLC_FACILITY;
var lateUnlock = new MongoId();
var ordinaryBarter = new MongoId();
foreach (var (hardening, enableBsgList, hasVanillaData) in new[]
{
    (true, true, true),
    (false, true, true),
    (true, false, true),
    (true, true, false),
})
{
    var fleaTemplates = new TemplateTable
    {
        Items = Read<Dictionary<MongoId, TemplateItem>>(vanillaItemsPath),
        Quests = [],
        Handbook = templates.Handbook,
        Character = [],
        CustomisationStorage = [],
        Prestige = null!,
        RepeatableQuests = null!,
        Customization = [],
        Dialogue = null!,
        Profiles = [],
        Prices = [],
        DefaultEquipmentPresets = [],
        Achievements = [],
        CustomAchievements = [],
        LocationServices = null!,
    };
    foreach (var id in wttDogtags.Append(lateUnlock).Append(ordinaryBarter))
    {
        fleaTemplates.Items.Add(id, new TemplateItem
        {
            Id = id,
            Type = "Item",
            Parent = BaseClasses.OTHER,
            Properties = new() { CanSellOnRagfair = id != lateUnlock && (id == ordinaryBarter || !enableBsgList) },
        });
    }

    // Simulate the flags Softcore sees after SPT or an earlier mod unlocks vanilla items.
    fleaTemplates.Items[bitcoin].Properties!.CanSellOnRagfair = true;
    var blacklist = BsgFleaBlacklist.Load(fleaTemplates.Items,
        hasVanillaData ? vanillaItemsPath : System.IO.Path.Combine(scratch, "missing-items.json"));
    var fleaState = new SoftcoreState
    {
        Flea = Clone(fleaData),
        FleaBannedItems = blacklist?.Items ?? BsgFleaBlacklist.FromDatabase(fleaTemplates.Items),
        BsgFleaBannedItems = blacklist?.VanillaBanned ?? [],
    };
    Check(hasVanillaData == (blacklist is not null), "Only a present vanilla source supplies BSG's bans");
    Check(fleaState.FleaBannedItems.Contains(lateUnlock) && !fleaState.BsgFleaBannedItems.Contains(lateUnlock),
        "An unsellable mod item is in the barter/Fence snapshot, but not BSG's list");
    if (hasVanillaData)
    {
        Check(fleaState.BsgFleaBannedItems.Contains(bitcoin) && fleaState.BsgFleaBannedItems.Contains(knossos),
            "The vanilla list preserves BSG bans even when live flags are unlocked");
        Check(wttDogtags.All(id => fleaState.FleaBannedItems.Contains(id) == enableBsgList),
            "The mod item snapshot cannot recover a flag already unlocked by SPT");
    }

    fleaState.Config.Flea.PacifistListings = false;
    fleaState.Config.Flea.BsgBlacklistHardening = hardening;
    var fleaRagfair = Read<RagfairConfig>(System.IO.Path.Combine(data, "configs/ragfair.json"));
    fleaRagfair.Dynamic.Blacklist.EnableBsgList = enableBsgList;
    var baseClasses = new ItemBaseClassService(Silent<ItemBaseClassService>.Create(), fleaTemplates, null!);
    baseClasses.HydrateItemBaseClassCache();
    var itemHelper = new ItemHelper(Silent<ItemHelper>.Create(), fleaTemplates, null!, null!, baseClasses, null!, null!, null!, cloner);
    var fleaRun = Runner();
    new FleaModule(
        fleaState,
        fleaTemplates,
        Read<GlobalTable>(System.IO.Path.Combine(data, "database/globals.json")),
        fleaRagfair,
        itemHelper
    ).Apply(fleaRun);
    var custom = fleaRagfair.Dynamic.Blacklist.Custom;
    var opened = fleaRun
        .Items(fleaData.AllowListed.Concat(fleaData.QuestKeys).Concat(fleaData.MarkedKeys), "test")
        .ToHashSet();
    var result = fleaRun.Results.Single(r => r.Feature == "BSG blacklist hardening");
    var hardens = hardening && hasVanillaData;
    Check(result.Status == (hardens ? FeatureStatus.Applied : FeatureStatus.Disabled),
        "Hardening runs only with the option and a known vanilla list");
    Check(!custom.Contains(knossos), "Allow-listed BSG-banned key stays off the custom blacklist");
    Check(custom.Contains(bitcoin) == hardens, "Bitcoin is custom-blacklisted only with hardening");
    Check(!hardens || fleaState.BsgFleaBannedItems.Where(id => !opened.Contains(id)).All(custom.Contains),
        "Hardening blacklists every BSG-banned item the allow-lists don't open");
    Check(opened.All(id => !custom.Contains(id)), "No allow-list opening is blacklisted");

    fleaTemplates.Items[lateUnlock].Properties!.CanSellOnRagfair = true;
    Check(!custom.Contains(lateUnlock), "A late-unlocking mod item does not inherit a permanent listing ban");
    Check(!wttDogtags.Any(custom.Contains), "WTT dogtag exclusions don't add custom listing bans");
    Check(fleaRun.Results.Single(r => r.Feature == "Barter-only economy").Status == FeatureStatus.Applied,
        "Barter rules were applied");
    var fleaBarter = fleaRagfair.Dynamic.Barter;
    Check(!itemHelper.IsOfBaseclasses(ordinaryBarter, fleaBarter.ItemTypeBlacklist)
        && !fleaBarter.ItemTplBlacklist.Contains(ordinaryBarter), "Sellable items of the dogtags' class can be requested");
    Check(wttDogtags.All(fleaBarter.ItemTplBlacklist.Contains),
        "Every WTT dogtag stays excluded from barter requests even when SPT unlocks its flag");
}

// 14: actual disabled startup still exposes an unchanged vanilla recipe snapshot.
var disabled = new SoftcoreConfig();
disabled.General.Enabled = false;
files.Save(SoftcoreFiles.ConfigFile, disabled);
var disabledState = new SoftcoreState();
var disabledHideout = Hideout();
var disabledHideoutConfig = Read<HideoutConfig>(System.IO.Path.Combine(data, "configs/hideout.json"));
var disabledSaves = Construct<SaveServer>([]);
var previouslyEuro = new SptProfile
{
    ProfileInfo = new() { ProfileId = new MongoId() },
    CharacterData = new Characters
    {
        PmcData = new PmcData { TradersInfo = new() { [Traders.SKIER] = new() { SalesSum = 123 } } },
    },
};
(previouslyEuro.ExtensionData ??= [])["odtSoftcoreSkierSalesCurrency"] = "EUR";
disabledSaves.AddProfile(previouslyEuro);
var disabledTraders = new TradersTable
{
    [Traders.SKIER] = new Trader
    {
        Base = new TraderBase { Currency = CurrencyType.RUB },
        Assort = null!,
        Dialogue = [],
        QuestAssort = [],
    },
};
var disabledMod = Construct<SoftcoreMod>(
    new()
    {
        ["logger"] = Silent<SoftcoreMod>.Create(),
        ["files"] = files,
        ["state"] = disabledState,
        ["templates"] = templates,
        ["hideout"] = disabledHideout,
        ["cloner"] = cloner,
        ["traders"] = new TraderModule(disabledState, templates, disabledTraders, null!),
        ["saves"] = disabledSaves,
        ["skierProfiles"] = new SkierProfileCurrency(templates, disabledTraders, null!),
        ["hideoutModule"] = new HideoutModule(
            disabledState,
            disabledHideout,
            null!,
            disabledHideoutConfig,
            templates
        ),
    }
);
await disabledMod.OnLoadAsync(CancellationToken.None);
Check(
    disabledState.VanillaCultistRewards.Count == 43
        && Snapshot(disabledState.VanillaCultistRewards)
            == Snapshot(disabledHideoutConfig.CultistCircle.DirectRewards)
        && !ReferenceEquals(
            disabledState.VanillaCultistRewards[0],
            disabledHideoutConfig.CultistCircle.DirectRewards[0]
        ),
    "Disabled startup snapshots a copy of the cultist direct rewards for the editor"
);
Check(
    disabledState.VanillaRecipes.Count == originalHideout.Production.Recipes.Count
        && disabledState.Results.Count == 0,
    "Disabled startup snapshots vanilla recipes without applying features"
);
Check(
    Snapshot(disabledState.VanillaRecipes) == Snapshot(disabledHideout.Production.Recipes),
    "Disabled snapshot is unchanged"
);
Check(
    previouslyEuro.CharacterData.PmcData!.TradersInfo![Traders.SKIER].SalesSum == 123 * 134,
    "Disabling Softcore restores RUB totals for EUR-marked profiles"
);

// 8/10: use real shared files and real craft page handlers without starting a web host.
files.Save(SoftcoreFiles.CraftsFile, new CraftData());
var webState = new SoftcoreState { VanillaRecipes = originalHideout.Production.Recipes };
var web = new SoftcoreWeb(webState, files, templates, originalHideout, null!, cloner, null!);
var session = new DraftSession(webState, files, web);
var pageType = typeof(Softcore.Web.Pages.Crafts);
object Page()
{
    var page = Activator.CreateInstance(pageType)!;
    typeof(SessionPage)
        .GetProperty("Session", BindingFlags.Instance | BindingFlags.NonPublic)!
        .SetValue(page, session);
    typeof(SessionPage)
        .GetProperty("Web", BindingFlags.Instance | BindingFlags.NonPublic)!
        .SetValue(page, web);
    pageType
        .GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic)!
        .SetValue(page, session.Crafts.Value);
    Invoke(page, "Select", akm);
    return page;
}
CraftDraft Form(object page) =>
    (CraftDraft)
        pageType
            .GetField("_draft", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(page)!;
var tabA = Page();
var tabB = Page();
Invoke(tabA, "Edit", (Action)(() => Form(tabA).Count = 7));
Invoke(tabB, "OnSessionChanged");
Check(
    Form(tabB).Count == 7,
    "Other-tab notification refreshes selected form even when CraftData identity is unchanged"
);
Invoke(tabB, "Edit", (Action)(() => Form(tabB).Note = "tab B"));
Check(
    session.Crafts.Value.Crafts.Single().Count == 7
        && session.Crafts.Value.Crafts.Single().Note == "tab B",
    "Editing another field retains latest shared count"
);
var stale = Page();
Invoke(tabA, "OnSessionChanged");
Invoke(tabA, "Edit", (Action)(() => Form(tabA).Count = 8));
Invoke(stale, "Edit", (Action)(() => Form(stale).Note = "stale overwrite"));
Check(
    session.Crafts.Value.Crafts.Single().Count == 8
        && session.Crafts.Value.Crafts.Single().Note == "tab B",
    "Unprocessed stale tab cannot overwrite another edit"
);
Check(
    pageType
        .GetField("_editWarning", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(stale) is string,
    "Rejected stale edit explains how to retry"
);
Check(session.Crafts.Save() is null, "Shared craft draft saves successfully");
var saveTask = Task.Run(() =>
{
    for (var index = 0; index < 100; index++)
    {
        var error = session.Crafts.Save();
        if (error is not null)
        {
            throw new InvalidOperationException(error);
        }
    }
});
var editTask = Task.Run(() =>
{
    for (var index = 0; index < 100; index++)
    {
        lock (DraftSession.SyncRoot)
        {
            session.Crafts.Value.Crafts.Single().Note = "concurrent " + index;
        }
    }
});
await Task.WhenAll(saveTask, editTask);
Check(
    Snapshot(session.Crafts.Saved) == Snapshot(files.Load<CraftData>(SoftcoreFiles.CraftsFile, [])),
    "Saved baseline always equals disk after concurrent edits and saves"
);
lock (DraftSession.SyncRoot)
{
    session.Crafts.Value.Crafts.Single().Note = "not written";
}
Check(
    session.Crafts.IsDirty && session.Crafts.Saved.Crafts.Single().Note != "not written",
    "Post-save edit remains dirty and detached from saved baseline"
);
Check(
    session.Crafts.Save() is null && !session.Crafts.IsDirty,
    "Final save persists exactly the latest draft"
);

// Deterministic save boundary: hold disk I/O while a second circuit attempts an edit.
lock (DraftSession.SyncRoot)
{
    session.Crafts.Value.Crafts.Single().Note = "save boundary";
}
var writeGate = (Lock)
    typeof(SoftcoreFiles)
        .GetField("_writeLock", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(files)!;
Task<string?>? blockedSave = null;
Task? lateEdit = null;
using var editStarted = new ManualResetEventSlim();
writeGate.Enter();
try
{
    blockedSave = Task.Run(() => session.Crafts.Save());
    Check(
        SpinWait.SpinUntil(
            () =>
            {
                if (!DraftSession.SyncRoot.TryEnter())
                {
                    return true;
                }
                DraftSession.SyncRoot.Exit();
                return false;
            },
            TimeSpan.FromSeconds(10)
        ),
        "Save owns the shared snapshot lock before disk replacement"
    );
    lateEdit = Task.Run(() =>
    {
        editStarted.Set();
        lock (DraftSession.SyncRoot)
        {
            session.Crafts.Value.Crafts.Single().Note = "arrived during save";
        }
    });
    Check(
        editStarted.Wait(TimeSpan.FromSeconds(10)) && !lateEdit.Wait(20),
        "Concurrent edit waits rather than mutating the save snapshot"
    );
}
finally
{
    writeGate.Exit();
}
Check(await blockedSave! is null, "Blocked save completes after disk I/O is released");
await lateEdit!;
Check(
    session.Crafts.Saved.Crafts.Single().Note == "save boundary"
        && session.Crafts.Value.Crafts.Single().Note == "arrived during save"
        && session.Crafts.IsDirty,
    "Edit arriving during save stays unsaved, not falsely marked saved"
);
Check(
    Snapshot(session.Crafts.Saved) == Snapshot(files.Load<CraftData>(SoftcoreFiles.CraftsFile, [])),
    "Saved baseline matches the exact persisted snapshot"
);

// Recipes added later are listed, marked and editable in the craft editor.
files.Save(SoftcoreFiles.CraftsFile, new CraftData());
var lateRecipe = Clone(akm);
lateRecipe.Id = new MongoId();
var lateWebState = new SoftcoreState
{
    VanillaRecipes = originalHideout.Production.Recipes,
    LateRecipes = [lateRecipe],
};
var lateWeb = new SoftcoreWeb(
    lateWebState,
    files,
    templates,
    originalHideout,
    null!,
    cloner,
    null!
);
var lateSession = new DraftSession(lateWebState, files, lateWeb);
var latePage = Activator.CreateInstance(pageType)!;
typeof(SessionPage)
    .GetProperty("Session", BindingFlags.Instance | BindingFlags.NonPublic)!
    .SetValue(latePage, lateSession);
typeof(SessionPage)
    .GetProperty("Web", BindingFlags.Instance | BindingFlags.NonPublic)!
    .SetValue(latePage, lateWeb);
pageType
    .GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic)!
    .SetValue(latePage, lateSession.Crafts.Value);
var lateRows = (
    (IEnumerable<HideoutProduction>)
        pageType
            .GetProperty("Rows", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(latePage)!
).ToList();
Check(
    lateRows.Count == originalHideout.Production.Recipes!.Count + 1 && lateRows.Contains(lateRecipe),
    "The craft editor lists recipes added later after the main pass's"
);
Check(
    (bool)Invoke(latePage, "IsLate", lateRecipe)! && !(bool)Invoke(latePage, "IsLate", akm)!,
    "Only recipes added later are marked"
);
Invoke(latePage, "Select", lateRecipe);
Invoke(latePage, "Edit", (Action)(() => Form(latePage).Count = 9));
Check(
    lateSession.Crafts.Value.Crafts.Single() is { Count: 9 } lateChange
        && lateChange.Recipe == lateRecipe.Id.ToString(),
    "Editing a recipe added later writes a change for its id"
);
Check(lateRecipe.Count == akm.Count, "Editing leaves the editor's copy of the recipe alone");

// 17: cultist circle direct rewards (Hideout → Cultist recipes): matching, edits, removal, additions, bad entries,
// the speed-up on top, the data file, the review lines and the editor page's handlers.
var vanillaCircle = Read<HideoutConfig>(System.IO.Path.Combine(data, "configs/hideout.json"))
    .CultistCircle.DirectRewards;
List<string> CircleNames(IEnumerable<MongoId> ids) => ids.Select(id => Refs.ItemName(id)).ToList();
CultistMatch MatchOf(DirectRewardSettings record) =>
    new()
    {
        // Reversed: SPT sorts the sacrifice, so the order written must not matter.
        Sacrifice = Enumerable.Reverse(CircleNames(record.RequiredItems)).ToList(),
        Reward = CircleNames(record.Reward),
    };
(List<DirectRewardSettings> Table, IReadOnlyList<string> Warnings, string Detail) ApplyCultist(
    CultistData cultist,
    List<DirectRewardSettings>? table = null
)
{
    table ??= Clone(vanillaCircle);
    var run = Runner();
    var detail = CultistRecipes.Apply(table, cultist, templates.Items, run);
    return (table, run.CurrentWarnings, detail);
}
bool SameRecord(DirectRewardSettings left, DirectRewardSettings right) =>
    CultistRecipes.Same(left.RequiredItems, right.RequiredItems)
    && CultistRecipes.Same(left.Reward, right.Reward);

var circleUnchanged = ApplyCultist(new CultistData());
Check(
    Snapshot(circleUnchanged.Table) == Snapshot(vanillaCircle)
        && circleUnchanged.Warnings.Count == 0
        && circleUnchanged.Detail == "0 changed, 0 removed, 0 added; 43 direct rewards",
    "Without entries the direct rewards stay as they are"
);

var circleFirst = vanillaCircle[0];
var circleGroup = vanillaCircle
    .Where(record =>
        record.RequiredItems.Count == 1
        && record.RequiredItems[0] == new MongoId("66572b8d80b1cd4b6a67847f")
    )
    .ToList();
Check(circleGroup.Count == 3, "Fixture: SPT 4.1.6 has three direct rewards for this single sacrifice");
var circleDoubled = circleGroup.First(record => record.Reward.Distinct().Count() == 1);
var cultistEdits = new CultistData
{
    Recipes =
    [
        new CultistEntry
        {
            Original = MatchOf(circleFirst),
            Time = 120,
            Repeatable = false,
            Note = "kept",
        },
        new CultistEntry { Original = MatchOf(circleDoubled), Remove = true },
        new CultistEntry
        {
            Sacrifice = ["BARTER_BOLTS", "BARTER_BOLTS"],
            Reward = ["DRINK_BOTTLE_OF_FIERCE_HATCHLING_MOONSHINE"],
            Time = 600,
        },
    ],
};
var circleEdited = ApplyCultist(cultistEdits);
var circleExpected = Clone(vanillaCircle);
circleExpected[0] = circleExpected[0] with { CraftTimeSeconds = 120, Repeatable = false };
circleExpected.RemoveAt(vanillaCircle.IndexOf(circleDoubled));
circleExpected.Add(
    new DirectRewardSettings
    {
        RequiredItems = [ItemTpl.BARTER_BOLTS, ItemTpl.BARTER_BOLTS],
        Reward = [ItemTpl.DRINK_BOTTLE_OF_FIERCE_HATCHLING_MOONSHINE],
        CraftTimeSeconds = 600,
        Repeatable = false,
    }
);
Check(
    circleEdited.Warnings.Count == 0
        && circleEdited.Detail == "1 changed, 1 removed, 1 added; 43 direct rewards",
    "Change, removal and addition are counted: " + circleEdited.Detail
);
Check(
    Snapshot(circleEdited.Table) == Snapshot(circleExpected),
    "A change matches its Original in any order and keeps what it doesn't set; Remove takes out only that alternative; an added recipe is appended, keeps repeated items and is one-time by default; everything else stays in order"
);

var circleBad = ApplyCultist(
    new CultistData
    {
        Recipes =
        [
            new CultistEntry { Original = MatchOf(circleFirst), Reward = ["NOT_AN_ITEM"] },
            new CultistEntry
            {
                Original = new CultistMatch { Sacrifice = ["BARTER_BOLTS"], Reward = ["BARTER_BOLTS"] },
                Time = 1,
            },
            new CultistEntry { Original = MatchOf(circleGroup[0]), Time = 1 },
            new CultistEntry { Original = MatchOf(circleGroup[0]), Time = 2 },
            new CultistEntry { Sacrifice = [""], Reward = ["BARTER_BOLTS"], Time = 5 },
            new CultistEntry { Sacrifice = ["BARTER_BOLTS"], Reward = ["BARTER_BOLTS"] },
            new CultistEntry { Sacrifice = [], Reward = ["BARTER_BOLTS"], Time = 5 },
            new CultistEntry { Original = MatchOf(vanillaCircle[1]), Time = -1 },
        ],
    }
);
string[] circleProblems =
[
    "unknown item 'NOT_AN_ITEM'; left unchanged",
    "no direct reward with this sacrifice and reward",
    "an earlier entry already changes the only matching direct reward",
    "an item left empty; not added",
    "no Time; not added",
    "no sacrifice; not added",
    "a negative Time (-1); left unchanged",
];
Check(
    circleBad.Warnings.Count == circleProblems.Length
        && circleProblems.All(problem => circleBad.Warnings.Any(warning => warning.Contains(problem))),
    "Every bad entry is reported: " + string.Join(" | ", circleBad.Warnings)
);
Check(
    circleBad.Detail == "1 changed, 0 removed, 0 added; 43 direct rewards"
        && SameRecord(circleBad.Table[0], circleFirst)
        && circleBad.Table[0].CraftTimeSeconds == circleFirst.CraftTimeSeconds
        && circleBad.Table[1].CraftTimeSeconds == vanillaCircle[1].CraftTimeSeconds
        && circleBad.Table.Single(record => SameRecord(record, circleGroup[0])).CraftTimeSeconds == 1,
    "A bad entry is skipped as a whole and leaves its record as found; the first claim of a record wins"
);

var circleTwins = new List<DirectRewardSettings> { Clone(circleFirst), Clone(circleFirst) };
var twinResult = ApplyCultist(
    new CultistData
    {
        Recipes =
        [
            new CultistEntry { Original = MatchOf(circleFirst), Time = 7 },
            new CultistEntry { Original = MatchOf(circleFirst), Time = 8 },
        ],
    },
    circleTwins
);
Check(
    circleTwins.Select(record => record.CraftTimeSeconds).SequenceEqual([7, 8])
        && twinResult.Warnings.Count == 0,
    "Each entry takes its own copy of identical direct rewards"
);

foreach (var (cultistOn, circleSpeed) in new[] { (true, 10d), (false, 10d), (true, 1d) })
{
    var localState = new SoftcoreState();
    localState.Config.Hideout.CultistRecipes = cultistOn;
    localState.Config.Hideout.CultistCircleSpeed = circleSpeed;
    localState.Cultist = Clone(cultistEdits);
    var hideoutConfig = Read<HideoutConfig>(System.IO.Path.Combine(data, "configs/hideout.json"));
    var run = new FeatureRunner(null, false);
    new HideoutModule(
        localState,
        Hideout(),
        Read<GlobalTable>(System.IO.Path.Combine(data, "database/globals.json")),
        hideoutConfig,
        templates
    ).Apply(run);
    var circle = hideoutConfig.CultistCircle.DirectRewards;
    var features = run.Results.Select(result => result.Feature).ToList();
    Check(
        features.IndexOf("Cultist recipes") >= 0
            && features.IndexOf("Cultist recipes") < features.IndexOf("Cultist circle speed")
            && run.Results.Single(result => result.Feature == "Cultist recipes").Status
                == (cultistOn ? FeatureStatus.Applied : FeatureStatus.Disabled),
        "Cultist recipes runs before the circle speed-up, only when switched on"
    );
    Check(
        circle[0].CraftTimeSeconds
                == (int)Math.Ceiling((cultistOn ? 120 : circleFirst.CraftTimeSeconds) / circleSpeed)
            && circle.Any(record => record.RequiredItems.All(id => id == ItemTpl.BARTER_BOLTS))
                == cultistOn
            && circle.Count == 43,
        "Edited and added cultist times get Cultist circle speed like the vanilla ones"
    );
}

foreach (var allRepeatable in new[] { true, false })
{
    var localState = new SoftcoreState();
    localState.Config.Hideout.CultistAllRepeatable = allRepeatable;
    localState.Cultist = Clone(cultistEdits);
    var hideoutConfig = Read<HideoutConfig>(System.IO.Path.Combine(data, "configs/hideout.json"));
    var run = new FeatureRunner(null, false);
    new HideoutModule(
        localState,
        Hideout(),
        Read<GlobalTable>(System.IO.Path.Combine(data, "database/globals.json")),
        hideoutConfig,
        templates
    ).Apply(run);
    var circle = hideoutConfig.CultistCircle.DirectRewards;
    var features = run.Results.Select(result => result.Feature).ToList();
    var repeatableStep = run.Results.Single(result => result.Feature == "All cultist recipes repeatable");
    Check(
        features.IndexOf("Cultist recipes") < features.IndexOf("All cultist recipes repeatable")
            && features.IndexOf("All cultist recipes repeatable") < features.IndexOf("Cultist circle speed")
            && repeatableStep.Status == (allRepeatable ? FeatureStatus.Applied : FeatureStatus.Disabled),
        "All cultist recipes repeatable runs after the cultist edits, only when switched on"
    );
    // The edits make the first record one-time explicitly and add a one-time recipe; one vanilla record is removed.
    var oneTimeAfterEdits = vanillaCircle.Count(record => !record.Repeatable && !ReferenceEquals(record, circleDoubled))
        + (circleFirst.Repeatable ? 1 : 0)
        + 1;
    Check(
        allRepeatable
            ? circle.All(record => record.Repeatable)
                && repeatableStep.Detail == $"{oneTimeAfterEdits} of {circle.Count} direct rewards were one-time"
            : circle.Count(record => !record.Repeatable) == oneTimeAfterEdits,
        allRepeatable
            ? "Every direct reward ends up repeatable, edited and added ones included: " + repeatableStep.Detail
            : "Off leaves the one-time flags alone"
    );
}
Check(
    !new SoftcoreConfig().Hideout.CultistAllRepeatable && shippedSettings.Hideout.CultistAllRepeatable,
    "All cultist recipes repeatable: off as the fallback for a missing key, on in the shipped config"
);

Check(
    Read<CultistData>(System.IO.Path.Combine(source, "data/cultist.jsonc")).Recipes.Count == 0
        && new SoftcoreConfig().Hideout.CultistRecipes,
    "The shipped cultist data changes nothing and the switch defaults to on"
);
files.Save(SoftcoreFiles.CultistFile, cultistEdits);
var cultistText = File.ReadAllText(files.PathOf(SoftcoreFiles.CultistFile));
Check(
    Snapshot(files.Load<CultistData>(SoftcoreFiles.CultistFile, [])) == Snapshot(cultistEdits)
        && cultistText.StartsWith("// Cultist circle direct rewards")
        && !cultistText.Contains("null"),
    "Cultist data round-trips through its file, header first, unset fields left out"
);

// Review lines and the page's handlers, with real English names and no web host.
var englishLocales = new SPTarkov.Server.Core.Services.Locales.LocaleService(
    Silent<SPTarkov.Server.Core.Services.Locales.LocaleService>.Create(),
    new LocaleTable
    {
        Global = new()
        {
            ["en"] = new LazyLoad<GlobalLocaleDictionary>(
                () =>
                    Read<GlobalLocaleDictionary>(
                        System.IO.Path.Combine(data, "database/locales/global/en.json")
                    ),
                cacheValue: true
            ),
        },
        Menu = [],
        Languages = [],
    },
    null!
);
files.Save(SoftcoreFiles.CultistFile, new CultistData());
var cultistState = new SoftcoreState
{
    VanillaCultistRewards = vanillaCircle,
    Cultist = new CultistData(),
};
var cultistWeb = new SoftcoreWeb(
    cultistState,
    files,
    templates,
    originalHideout,
    englishLocales,
    cloner,
    null!
);
var cultistSession = new DraftSession(cultistState, files, cultistWeb);
Check(
    cultistSession.File("cultist") is { Page: "/softcore/cultist", Title: "Cultist recipes" }
        && cultistSession.Files.ToList().IndexOf(cultistSession.Cultist)
            == cultistSession.Files.ToList().IndexOf(cultistSession.Recipes) + 1,
    "The cultist file is in the editor session, after the new recipes"
);
var circleHelper = new CultistWeb(
    cultistState,
    cultistWeb,
    Read<HideoutConfig>(System.IO.Path.Combine(data, "configs/hideout.json")),
    templates,
    null!,
    null!,
    Construct<SaveServer>([]),
    new HashUtil(null!)
);
var cultistPageType = typeof(Softcore.Web.Pages.Cultist);
var cultistPage = Activator.CreateInstance(cultistPageType)!;
typeof(SessionPage)
    .GetProperty("Session", BindingFlags.Instance | BindingFlags.NonPublic)!
    .SetValue(cultistPage, cultistSession);
typeof(SessionPage)
    .GetProperty("Web", BindingFlags.Instance | BindingFlags.NonPublic)!
    .SetValue(cultistPage, cultistWeb);
cultistPageType
    .GetProperty("Circle", BindingFlags.Instance | BindingFlags.NonPublic)!
    .SetValue(cultistPage, circleHelper);
List<CultistRow> PageRows() =>
    (List<CultistRow>)
        cultistPageType
            .GetField("_rows", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(cultistPage)!;
void PageEdit(Action<CultistRow, CultistEntry> edit) => Invoke(cultistPage, "EditEntry", edit);
var draftCultist = cultistSession.Cultist.Value.Recipes;
Invoke(cultistPage, "Rebuild");
Check(PageRows().Count == 43, "The page lists every direct reward as found");
Invoke(cultistPage, "Select", PageRows()[0]);
PageEdit((_, entry) => entry.Time = 300);
Check(
    draftCultist.Single() is { Time: 300, Sacrifice: null, Reward: null, Repeatable: null } timeEntry
        && CultistRecipes.Same(
            timeEntry.Original!.Sacrifice.Select(reference =>
                Refs.TryItem(reference, out var id) ? id : MongoId.Empty()
            ),
            circleFirst.RequiredItems
        ),
    "Editing a recipe as found writes an entry with its Original and only the changed field"
);
var timeChange = cultistSession.Changes().Single();
Check(
    timeChange.File == "Cultist recipes"
        && timeChange.Before is null
        && timeChange.After == "5m 00s"
        && timeChange.What.Contains(" → ")
        && timeChange.What.Contains(cultistWeb.Find(RefKind.Item, Refs.ItemName(circleFirst.Reward[0]))!.Name)
        && !timeChange.What.Contains(circleFirst.Reward[0].ToString()),
    "The review line names the recipe in English and says what changes: "
        + timeChange.What
        + ": "
        + timeChange.After
);
PageEdit((_, entry) => entry.Time = circleFirst.CraftTimeSeconds);
Check(
    draftCultist.Count == 0 && !cultistSession.IsDirty,
    "Setting a value back to the found one drops the empty entry"
);
Invoke(
    cultistPage,
    "EditRows",
    true,
    (Func<List<(string Ref, int Count)>, bool>)(
        rows =>
        {
            rows.Add(("BARTER_BOLTS", 2));
            return true;
        }
    )
);
Check(
    draftCultist.Single().Reward is { } rewardRefs
        && rewardRefs.Count == circleFirst.Reward.Count + 2
        && rewardRefs.Count(reference => reference == "BARTER_BOLTS") == 2,
    "Item rows with a count write that many references"
);
PageEdit((_, entry) => entry.Remove = true);
Check(
    PageRows()[0].IsRemoved && cultistSession.Changes().Single().After == "removed",
    "Remove keeps the entry and takes the recipe out"
);
Check(
    cultistSession.SaveAll().Count == 0 && !cultistSession.IsDirty && cultistSession.NeedsRestart,
    "Saved cultist edits wait for a restart"
);
Invoke(cultistPage, "BackToFound");
Check(draftCultist.Count == 0 && cultistSession.IsDirty, "Back to as found drops the entry");
Invoke(cultistPage, "Undo");
Check(
    draftCultist.Single().Remove is true && !cultistSession.IsDirty,
    "Undo puts back the saved entry"
);
Invoke(cultistPage, "AddRecipe");
var addedRow = PageRows().Single(row => row.IsAdded);
Check(
    addedRow.Result is null
        && addedRow.Warnings.Single().Contains("an item left empty")
        && cultistSession.Changes().Any(change => change.What.StartsWith("new: ")),
    "A new recipe starts with empty item rows and says so until they're picked"
);
Invoke(cultistPage, "DeleteEntry");
Check(!cultistSession.IsDirty, "Deleting the new recipe leaves only the saved entries");

// 18: Raid section on the vanilla maps: raid time, trains, paid co-op extracts, extraction timers, the raid pass and
// the map picker. Every run gets a fresh copy of the location files.
LocationTable Locations()
{
    var root = System.IO.Path.Combine(data, "database/locations");
    var table = new System.Text.Json.Nodes.JsonObject
    {
        ["base"] = System.Text.Json.Nodes.JsonNode.Parse(
            File.ReadAllText(System.IO.Path.Combine(root, "base.json"))
        ),
    };
    foreach (var directory in Directory.GetDirectories(root))
    {
        var location = new System.Text.Json.Nodes.JsonObject();
        foreach (var (file, key) in new[] { ("base.json", "base"), ("allExtracts.json", "allExtracts") })
        {
            var path = System.IO.Path.Combine(directory, file);
            if (File.Exists(path))
            {
                location[key] = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path));
            }
        }
        table[System.IO.Path.GetFileName(directory)] = location;
    }
    return table.Deserialize<LocationTable>(options)!;
}
LocationBase MapOf(LocationTable table, string id) => table.GetLocation(id)!.Base;
Exit ExitOf(LocationTable table, string map, string name) =>
    MapOf(table, map).Exits.Single(exit => exit.Name == name);
var locationConfig = Read<LocationConfig>(System.IO.Path.Combine(data, "configs/location.json"));
var shippedRaid = Read<RaidData>(System.IO.Path.Combine(source, "data/raid.jsonc"));
Check(
    shippedRaid.CoopPayments is [{ Map: "default", Item: "MONEY_DOLLARS", Count: 1000 }],
    "raid.jsonc ships one default co-op payment of 1,000 dollars"
);
bool RaidOff(RaidOptions raid) =>
    raid is
    {
        Enabled: false,
        RaidTimeMultiplier: 1,
        ScaleTrainSchedule: false,
        PaidCoopExtracts: false,
        CarExtractTime: null,
        CoopExtractTime: null,
        ExtractTime: null,
    };
Check(
    RaidOff(new RaidOptions()) && RaidOff(shippedSettings.Raid),
    "Raid ships off: section switch, raid length, trains, paid co-op extracts and every timer"
);
// The tests below start from the values Raid shipped with until 2026-11-30: x2 raids, trains follow, paid co-op
// extracts and 10-second car extracts.
SoftcoreState RaidState(List<ExtractPayment>? payments = null)
{
    var local = new SoftcoreState { Raid = new RaidData { CoopPayments = payments ?? Clone(shippedRaid.CoopPayments) } };
    local.Config.Raid.Enabled = true;
    local.Config.Raid.RaidTimeMultiplier = 2;
    local.Config.Raid.ScaleTrainSchedule = true;
    local.Config.Raid.PaidCoopExtracts = true;
    local.Config.Raid.CarExtractTime = 10;
    return local;
}
{
    var local = new SoftcoreState { Raid = Clone(shippedRaid) };
    var table = Locations();
    var run = Runner();
    new RaidModule(local, table, locationConfig, templates).ApplyRaidTime(run);
    new RaidModule(local, table, locationConfig, templates).Apply(run);
    Check(
        run.Results.Count == 6
            && run.Results.All(result => result.Status == FeatureStatus.Disabled)
            && Snapshot(table) == Snapshot(Locations()),
        "With the shipped Raid values every raid feature is off and the maps stay vanilla"
    );
}
var vanillaMaps = Locations();
var vanillaCoops = vanillaMaps
    .GetDictionary()
    .Values.SelectMany(location =>
        location.Base.Exits.Where(exit => exit.PassageRequirement == RequirementState.ScavCooperation)
            .Select(exit => (Map: location.Base.Id.ToLowerInvariant(), exit.Name, exit.ExfiltrationTime))
    )
    .ToList();
var vanillaCars = vanillaMaps
    .GetDictionary()
    .Values.SelectMany(location =>
        location.Base.Exits.Where(exit => exit.PassageRequirement == RequirementState.TransferItem)
            .Select(exit => (Map: location.Base.Id.ToLowerInvariant(), exit.Name))
    )
    .Where(car => car.Map != "develop")
    .ToList();
// Both Ground Zero variants have a Sandbox_VExit, which inraid.json's carExtracts lists once.
Check(
    vanillaCoops.Count == 9 && vanillaCars.Count == 8,
    $"Fixture: 9 co-op and 8 car extracts in 4.1.6, found {vanillaCoops.Count} ({string.Join(", ", vanillaCoops.Select(coop => coop.Map))}) and {vanillaCars.Count} ({string.Join(", ", vanillaCars.Select(car => car.Map))})"
);
(SoftcoreState State, LocationTable Table, FeatureRunner Run) Raid(
    Action<RaidOptions> configure,
    List<ExtractPayment>? payments = null
)
{
    var local = RaidState(payments);
    configure(local.Config.Raid);
    var table = Locations();
    var run = Runner();
    new RaidModule(local, table, locationConfig, templates).ApplyRaidTime(run);
    new RaidModule(local, table, locationConfig, templates).Apply(run);
    return (local, table, run);
}
FeatureResult ResultOf(FeatureRunner run, string feature) =>
    run.Results.Single(result => result.Feature == feature);
bool TrainFits(LocationBase map, Exit train) =>
    train.MaxTime
        + locationConfig.ScavRaidTimeSettings.Settings.TrainArrivalDelayObservedSeconds
        + train.Count
        + train.ExfiltrationTime
    <= map.EscapeTimeLimit * 60;

// Defaults.
{
    var (_, table, run) = Raid(_ => { });
    Check(
        run.Results.All(result => result.Warnings.Count == 0 && result.Status != FeatureStatus.Failed),
        "Raid defaults run without warnings on vanilla maps"
    );
    Check(
        ResultOf(run, "Co-op extract time").Status == FeatureStatus.Disabled
            && ResultOf(run, "Other extract time").Status == FeatureStatus.Disabled,
        "Null timers are off"
    );
    var customs = MapOf(table, "bigmap");
    Check(
        customs is { EscapeTimeLimit: 80, EscapeTimeLimitPVE: 80, EscapeTimeLimitCoop: 50, AveragePlayTime: 50 },
        "Customs: raid time, its twins and the map screen's average x2"
    );
    Check(
        MapOf(table, "factory4_day").EscapeTimeLimit == 40
            && MapOf(table, "factory4_night").EscapeTimeLimit == 50
            && MapOf(table, "tarkovstreets").EscapeTimeLimit == 100
            && MapOf(table, "labyrinth").EscapeTimeLimit == 80,
        "Every raid map is stretched, Night Factory and Labyrinth included"
    );
    Check(
        MapOf(table, "hideout").EscapeTimeLimit == 99999
            && MapOf(table, "develop").EscapeTimeLimit == 60000
            && MapOf(table, "terminal").EscapeTimeLimit == 0,
        "Placeholder and locked maps keep their times"
    );
    var reserve = ExitOf(table, "rezervbase", "EXFIL_Train");
    var lighthouse = ExitOf(table, "lighthouse", "EXFIL_Train");
    Check(
        reserve is { MinTime: 2900, MaxTime: 3400, MinTimePVE: 2900, MaxTimePVE: 3400, Count: 400 }
            && lighthouse is { MinTime: 2600, MaxTime: 2840, Count: 300 },
        "Train arrival windows are stretched like the raid; the wait stays"
    );
    foreach (var (map, name, time) in vanillaCoops)
    {
        var exit = ExitOf(table, map, name!);
        Check(
            exit is
            {
                PassageRequirement: RequirementState.TransferItem,
                ExfiltrationType: ExfiltrationType.SharedTimer,
                Count: 1000,
                CountPVE: 1000,
                PlayersCount: 0,
                RequirementTip: "EXFIL_Item",
            }
                && exit.Id == ItemTpl.MONEY_DOLLARS.ToString()
                && exit.ExfiltrationTime == time,
            $"{map} {name}: paid with 1,000 dollars on a shared timer, its own countdown kept"
        );
    }
    foreach (var (map, name) in vanillaCars)
    {
        Check(
            ExitOf(table, map, name!) is { ExfiltrationTime: 10, ExfiltrationTimePVE: 10, Count: 5000 },
            $"{map} {name}: car countdown 10 s, price unchanged"
        );
    }
    Check(
        ExitOf(table, "bigmap", "Crossroads").ExfiltrationTime == 8 && reserve.ExfiltrationTime == 5,
        "Other extracts and trains keep their timers"
    );
    Check(
        Snapshot(table.GetLocation("bigmap")!.AllExtracts) == Snapshot(vanillaMaps.GetLocation("bigmap")!.AllExtracts),
        "AllExtracts is left alone without an other-extract time"
    );
}

// Rounding, trains off, per-map payments, bad entries, co-op and other timers.
{
    var (_, table, run) = Raid(
        raid =>
        {
            raid.RaidTimeMultiplier = 1.5;
            raid.ScaleTrainSchedule = false;
            raid.CarExtractTime = null;
            raid.CoopExtractTime = 5;
            raid.ExtractTime = 3;
        },
        [
            new() { Map = "woods", Item = "MONEY_GP_COIN", Count = 2 },
            new() { Map = "Woods", Item = "MONEY_ROUBLES", Count = 1 },
            new() { Map = "shoreline", Item = "DRINK_BOTTLE_OF_TARKOVSKAYA_VODKA", Count = 2 },
            new() { Map = "atlantis", Item = "MONEY_ROUBLES", Count = 1 },
            new() { Map = "RezervBase", Item = "DRINK_BOTTLE_OF_TARKOVSKAYA_VODKA", Count = 1 },
            new() { Map = "default", Item = "MONEY_EUROS", Count = 40 },
        ]
    );
    Check(
        MapOf(table, "laboratory").EscapeTimeLimit == 53 && MapOf(table, "bigmap").EscapeTimeLimit == 60,
        "Raid times round half away from zero to whole minutes (Labs 52.5 -> 53)"
    );
    Check(
        ResultOf(run, "Train schedule").Status == FeatureStatus.Disabled
            && ExitOf(table, "rezervbase", "EXFIL_Train") is { MinTime: 1450, MaxTime: 1700 },
        "Trains keep vanilla times when they don't follow"
    );
    var payWarnings = ResultOf(run, "Paid co-op extracts").Warnings;
    Check(
        payWarnings.Count == 3
            && payWarnings.Any(warning => warning.Contains("second payment for woods"))
            && payWarnings.Any(warning => warning.Contains("can't be paid") && warning.Contains("1 to 1"))
            && payWarnings.Any(warning => warning.Contains("unknown map 'atlantis'")),
        "Duplicate maps, unpayable counts and unknown maps are reported"
    );
    Check(
        ExitOf(table, "woods", "Factory Gate") is { Count: 2, ExfiltrationTime: 5 }
            && ExitOf(table, "woods", "Factory Gate").Id == ItemTpl.MONEY_GP_COIN.ToString(),
        "A map's own payment wins (map names in any case), co-op timer applied"
    );
    Check(
        ExitOf(table, "shoreline", "Smugglers_Trail_coop").Id == ItemTpl.MONEY_EUROS.ToString()
            && ExitOf(table, "rezervbase", "EXFIL_ScavCooperation").Id
                == ItemTpl.DRINK_BOTTLE_OF_TARKOVSKAYA_VODKA.ToString()
            && ExitOf(table, "rezervbase", "EXFIL_ScavCooperation").Count == 1,
        "An unpayable entry falls back to the default; one non-stackable item is payable"
    );
    var customs = table.GetLocation("bigmap")!;
    Check(
        ExitOf(table, "bigmap", "Crossroads").ExfiltrationTime == 3
            && customs.Base.SecretExits!.All(exit => exit.ExfiltrationTime == 3)
            && customs.AllExtracts.Where(exit => exit.Side == "Scav").All(exit => exit.ExfiltrationTime == 3)
            && customs.AllExtracts.Where(exit => exit.Side != "Scav").All(exit => exit.ExfiltrationTime != 3),
        "Other extract time covers PMC, secret and scav extracts, not AllExtracts' PMC copies"
    );
    Check(
        ExitOf(table, "rezervbase", "EXFIL_Train").ExfiltrationTime == 5
            && ExitOf(table, "bigmap", "Dorms V-Ex").ExfiltrationTime == 60
            && ExitOf(table, "woods", "South V-Ex").ExfiltrationTime == 60,
        "Trains, and cars without a car time, keep their timers"
    );
}

// Short raids: trains that no longer fit arrive early enough; ones that can't fit at all are reported.
{
    var (_, table, run) = Raid(raid => raid.RaidTimeMultiplier = 0.25);
    var reserve = MapOf(table, "rezervbase");
    var reserveTrain = ExitOf(table, "rezervbase", "EXFIL_Train");
    var lighthouseTrain = ExitOf(table, "lighthouse", "EXFIL_Train");
    Check(
        reserve.EscapeTimeLimit == 10
            && TrainFits(reserve, reserveTrain)
            && reserveTrain.MinTime <= reserveTrain.MaxTime
            && TrainFits(MapOf(table, "lighthouse"), lighthouseTrain)
            && ResultOf(run, "Train schedule").Warnings.Count == 0,
        "A train is pulled forward until it can leave before the raid ends"
    );
    var (_, tiny, tinyRun) = Raid(raid => raid.RaidTimeMultiplier = 0.1);
    Check(
        ResultOf(tinyRun, "Train schedule").Warnings.Count == 2
            && ExitOf(tiny, "rezervbase", "EXFIL_Train") is { MinTime: 1450, MaxTime: 1700 },
        "A train that can't fit at all is reported and left alone"
    );
}

// The two raid passes: BPS sees the longer raid before trains and extracts change, and the summary is written once.
int LoadPriority<T>() => typeof(T).GetCustomAttribute<SPTarkov.DI.Annotations.Injectable>()!.TypePriority;
const int postLoad = SPTarkov.Server.Core.DI.OnLoadOrder.PostLoad;
Check(
    postLoad + 101 < LoadPriority<SoftcoreRaidTimeLoad>()
        && LoadPriority<SoftcoreRaidTimeLoad>() < postLoad + 69420
        && postLoad + 90000 < LoadPriority<SoftcoreRaidLoad>()
        && LoadPriority<SoftcoreRaidLoad>() < postLoad + 500000,
    "Raid length runs after FumsCustoms and before BPS; extracts run after EnableLabyrinth and before MapVariants"
);
foreach (var (softcoreOn, raidOn) in new[] { (true, true), (true, false), (false, true) })
{
    var local = RaidState();
    local.Config.General.Enabled = softcoreOn;
    local.Config.Raid.Enabled = raidOn;
    var earlier = new FeatureResult("Hideout", "Earlier", FeatureStatus.Applied, null, []);
    local.Results = [earlier];
    var table = Locations();
    var customs = MapOf(table, "bigmap");
    customs.EscapeTimeLimit = 35; // FumsCustoms' backported duration.
    var logger = Silent<SoftcoreMod>.Create();
    var earlyLoad = new SoftcoreRaidTimeLoad(logger, local, new RaidModule(local, table, locationConfig, templates));
    var lateLoad = new SoftcoreRaidLoad(logger, files, local, new RaidModule(local, table, locationConfig, templates));
    await earlyLoad.OnLoadAsync(CancellationToken.None);
    var enabled = softcoreOn && raidOn;
    Check(
        customs.EscapeTimeLimit == (enabled ? 70 : 35)
            && ExitOf(table, "rezervbase", "EXFIL_Train").MinTime == 1450
            && ExitOf(table, "bigmap", "Dorms V-Ex").ExfiltrationTime == 60,
        "The early pass stretches the backported raid length before BPS, without editing trains or car extracts"
    );
    Check(
        local.AppliedAt is null && local.Results.Count == (enabled ? 2 : 1),
        "The early pass reports only raid length when enabled and does not write a summary"
    );
    await lateLoad.OnLoadAsync(CancellationToken.None);
    var raidResults = local.Results.Where(result => result.Module == "Raid").ToList();
    Check(local.Results[0] == earlier, "The raid passes keep the earlier results first");
    Check(
        softcoreOn
            ? raidOn
                ? raidResults.Count == 6 && raidResults[0].Feature == "Raid time" && raidResults[1].Feature == "Train schedule"
                : raidResults is [{ Feature: "(whole section)", Status: FeatureStatus.Disabled }]
            : raidResults.Count == 0,
        $"Raid reports with Softcore {softcoreOn} and Raid {raidOn}"
    );
    Check(
        (local.AppliedAt is not null) == softcoreOn
            && customs.EscapeTimeLimit == (enabled ? 70 : 35)
            && ExitOf(table, "rezervbase", "EXFIL_Train").MinTime == (enabled ? 2900 : 1450)
            && ExitOf(table, "bigmap", "Dorms V-Ex").ExfiltrationTime == (enabled ? 10 : 60),
        "The late pass writes the summary if Softcore is on, changes extracts under both switches, and never stretches raid time again"
    );
}

// Late map edits: use the current train window and the actual rounded ratio; leave a changed raid length alone.
{
    var local = RaidState();
    local.Config.Raid.RaidTimeMultiplier = 1.5;
    var table = Locations();
    MapOf(table, "rezervbase").EscapeTimeLimit = 41;
    var run = Runner();
    new RaidModule(local, table, locationConfig, templates).ApplyRaidTime(run);
    var reserveTrain = ExitOf(table, "rezervbase", "EXFIL_Train");
    reserveTrain.MinTime = 1000;
    reserveTrain.MaxTime = 1100;
    MapOf(table, "lighthouse").EscapeTimeLimit = 65;
    new RaidModule(local, table, locationConfig, templates).Apply(run);
    Check(
        reserveTrain is { MinTime: 1512, MaxTime: 1663 },
        "The late pass applies the rounded raid ratio (62/41) to the latest train window"
    );
    Check(
        MapOf(table, "lighthouse").EscapeTimeLimit == 65
            && ExitOf(table, "lighthouse", "EXFIL_Train") is { MinTime: 1300, MaxTime: 1420 }
            && ResultOf(run, "Train schedule").Warnings is [var warning]
            && warning.Contains("lighthouse: raid time changed"),
        "A later change to raid length is not overwritten, and only that map's train schedule is skipped with a warning"
    );
}

{
    var (_, table, run) = Raid(raid => raid.RaidTimeMultiplier = 1);
    Check(
        ResultOf(run, "Raid time").Status == FeatureStatus.Disabled
            && ResultOf(run, "Train schedule").Status == FeatureStatus.Disabled
            && ExitOf(table, "rezervbase", "EXFIL_Train").MinTime == 1450
            && ExitOf(table, "bigmap", "Dorms V-Ex").ExfiltrationTime == 10,
        "A multiplier of 1 skips raid time and trains without disabling the other extract edits"
    );
}

// The map picker: "default" and the raid maps by their English names.
{
    var mapState = new SoftcoreState();
    var mapWeb = new SoftcoreWeb(
        mapState,
        files,
        templates,
        originalHideout,
        englishLocales,
        cloner,
        new RaidModule(mapState, Locations(), locationConfig, templates)
    );
    var maps = mapWeb.Options(RefKind.Map);
    Check(
        maps.Any(option => option is { Ref: "default" })
            && mapWeb.Find(RefKind.Map, "bigmap")?.Name == "Customs"
            && mapWeb.Find(RefKind.Map, "sandbox_high") is not null
            && maps.Count == 14
            && mapWeb.Find(RefKind.Map, "hideout") is null,
        "The map picker offers default and the 13 raid maps"
    );
}

// "Vanilla" (null) on a setting whose default isn't null (Hideout.MusclePainGymEffectivity 0.75, Miscellaneous.ExamineTime 0.2)
// survives the draft copy and the save: SPT's JSON options leave nulls out when writing.
{
    var nullState = new SoftcoreState();
    var nullSession = new DraftSession(
        nullState,
        files,
        new SoftcoreWeb(nullState, files, templates, originalHideout, null!, cloner, null!)
    );
    nullSession.Config.Value.Hideout.MusclePainGymEffectivity = null;
    nullSession.Config.Value.Miscellaneous.ExamineTime = null;
    Check(
        files.Clone(nullSession.Config.Value) is { Hideout.MusclePainGymEffectivity: null, Miscellaneous.ExamineTime: null },
        "A draft copy keeps explicit nulls"
    );
    Check(
        nullSession.Config.IsDirty
            && nullSession.Config.Save() is null
            && !nullSession.Config.IsDirty,
        "Saving vanilla for a setting with a non-null default leaves nothing unsaved"
    );
    Check(
        files.Load<SoftcoreConfig>(SoftcoreFiles.ConfigFile, [])
            is { Hideout.MusclePainGymEffectivity: null, Miscellaneous.ExamineTime: null },
        "The saved file keeps null, not the default"
    );
}

// Class lists ([Ref(RefKind.Class)]) match an item by its parent classes only; SPT's ItemBaseClassService never lists
// an item as its own class, so an item id in one matches nothing (the AGS-30 in the scav case list until 2026-11-30).
// Every shipped entry must be a class node of vanilla 4.1.6.
{
    var notClasses = new List<string>();
    void WalkClassRefs(object? node, string path)
    {
        switch (node)
        {
            case null or string:
                return;
            case System.Collections.IDictionary dictionary:
                foreach (System.Collections.DictionaryEntry entry in dictionary)
                {
                    WalkClassRefs(entry.Value, $"{path}.{entry.Key}");
                }
                return;
            case System.Collections.IEnumerable list:
                var index = 0;
                foreach (var element in list)
                {
                    WalkClassRefs(element, $"{path}[{index++}]");
                }
                return;
        }
        if (node.GetType().Namespace?.StartsWith("Softcore") != true)
        {
            return;
        }
        foreach (var property in node.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var value = property.GetValue(node);
            if (property.GetCustomAttribute<RefAttribute>()?.Kind != RefKind.Class)
            {
                WalkClassRefs(value, $"{path}.{property.Name}");
                continue;
            }
            List<string> texts = value switch
            {
                string text => [text],
                IEnumerable<string> many => [.. many],
                _ => [],
            };
            notClasses.AddRange(
                texts
                    .Where(text => !Refs.TryClass(text, out var id) || templates.Items.GetValueOrDefault(id)?.Type != "Node")
                    .Select(text => $"{path}.{property.Name}: {text}")
            );
        }
    }
    var dataFiles = new (string File, Type Type)[]
    {
        (SoftcoreFiles.PricesFile, typeof(PriceData)),
        (SoftcoreFiles.FleaFile, typeof(FleaData)),
        (SoftcoreFiles.TradersFile, typeof(TraderData)),
        (SoftcoreFiles.CraftsFile, typeof(CraftData)),
        (SoftcoreFiles.RecipesFile, typeof(RecipeData)),
        (SoftcoreFiles.CultistFile, typeof(CultistData)),
        (SoftcoreFiles.ScavCaseFile, typeof(ScavCaseData)),
        (SoftcoreFiles.ItemsFile, typeof(ItemData)),
        (SoftcoreFiles.RaidFile, typeof(RaidData)),
    };
    foreach (var (file, type) in dataFiles)
    {
        WalkClassRefs(
            JsonSerializer.Deserialize(File.ReadAllText(System.IO.Path.Combine(source, file)), type, options),
            file
        );
    }
    Check(
        dataFiles.Length == Directory.GetFiles(System.IO.Path.Combine(source, "data"), "*.jsonc").Length
            && notClasses.Count == 0,
        $"Every class in the shipped data files is a class, not an item: {string.Join(", ", notClasses)}"
    );
}

Console.WriteLine(
    $"PASS: {checks} assertions covering the 15 reviewed findings, Skier currency toggles, cultist recipes, raid changes, vanilla requirement round-trips, invalid input, atomic write failures, shared saves and stale tabs. No deployment, server or profile access."
);
Directory.Delete(scratch, recursive: true);

static string FindWorkspace()
{
    for (
        var current = new DirectoryInfo(Environment.CurrentDirectory);
        current is not null;
        current = current.Parent
    )
    {
        if (Directory.Exists(System.IO.Path.Combine(current.FullName, "mods/Softcore/Server")))
        {
            return current.FullName;
        }
    }
    throw new DirectoryNotFoundException("Run from the SPT workspace or pass its absolute path.");
}

sealed class ExplodingData
{
    public int Count => throw new InvalidOperationException("Deliberate serialization failure");
}

sealed class JsonCloner(JsonSerializerOptions options) : ICloner
{
    public T? Clone<T>(T? value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, options), options);
}

public class Silent<T> : DispatchProxy
{
    public static ISptLogger<T> Create() => DispatchProxy.Create<ISptLogger<T>, Silent<T>>();

    protected override object? Invoke(MethodInfo? method, object?[]? arguments) =>
        method!.ReturnType == typeof(bool) ? false : null;
}
