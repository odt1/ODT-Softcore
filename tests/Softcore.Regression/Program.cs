using System.Reflection;
using System.Text.Json;
using Softcore;
using Softcore.Core;
using Softcore.Modules;
using Softcore.Web;
using Softcore.Web.Editing;
using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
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
Check(
    files.Load<SoftcoreConfig>(SoftcoreFiles.ConfigFile, []).Miscellaneous.SkillExpBuffs == false,
    "Skill buffs remain opt-in"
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

// 5: native crafting-XP interval is always positive, including extreme valid multipliers.
foreach (var multiplier in new[] { 100000d, double.MaxValue, 10d, 1d, 0.0000001d })
{
    var localState = new SoftcoreState();
    localState.Config.Hideout.HideoutSkillExpMultiplier = multiplier;
    var hideoutConfig = Read<HideoutConfig>(System.IO.Path.Combine(data, "configs/hideout.json"));
    var globals = Read<GlobalTable>(System.IO.Path.Combine(data, "database/globals.json"));
    new HideoutModule(localState, Hideout(), globals, hideoutConfig).Apply(Runner());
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
            Read<HideoutConfig>(System.IO.Path.Combine(data, "configs/hideout.json"))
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
                Read<HideoutConfig>(System.IO.Path.Combine(data, "configs/hideout.json"))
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

// 16: BSG blacklist hardening keeps banned items off the flea whatever their flag; allow-list openings stay.
var fleaData = Read<FleaData>(System.IO.Path.Combine(source, "data/flea.jsonc"));
var banned = BsgFleaBlacklist.FromDatabase(templates.Items);
var bitcoin = ItemTpl.BARTER_PHYSICAL_BITCOIN;
var knossos = ItemTpl.KEY_KNOSSOS_LLC_FACILITY;
Check(banned.Contains(bitcoin) && banned.Contains(knossos), "Bitcoin and Knossos key are BSG-banned in vanilla");
foreach (var hardening in new[] { true, false })
{
    var fleaTemplates = new TemplateTable
    {
        Items = Read<Dictionary<MongoId, TemplateItem>>(
            System.IO.Path.Combine(data, "database/templates/items.json")
        ),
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
    var fleaState = new SoftcoreState { Flea = Clone(fleaData), FleaBannedItems = [.. banned] };
    fleaState.Config.Flea.BarterOnly = false;
    fleaState.Config.Flea.BsgBlacklistHardening = hardening;
    var fleaRagfair = Read<RagfairConfig>(System.IO.Path.Combine(data, "configs/ragfair.json"));
    // No ItemHelper offline: class multipliers are the only part of the price code that needs it.
    fleaRagfair.Dynamic.GenerateBaseFleaPrices.ItemTypeMultiplierOverride.Clear();
    var fleaRun = Runner();
    new FleaModule(
        fleaState,
        fleaTemplates,
        Read<GlobalTable>(System.IO.Path.Combine(data, "database/globals.json")),
        fleaRagfair,
        null!
    ).Apply(fleaRun);
    var custom = fleaRagfair.Dynamic.Blacklist.Custom;
    var opened = fleaRun
        .Items(fleaData.AllowListed.Concat(fleaData.QuestKeys).Concat(fleaData.MarkedKeys), "test")
        .ToHashSet();
    var result = fleaRun.Results.Single(r => r.Feature == "BSG blacklist hardening");
    Check(
        result.Status == (hardening ? FeatureStatus.Applied : FeatureStatus.Disabled),
        "Hardening runs only when enabled"
    );
    Check(!custom.Contains(knossos), "Allow-listed BSG-banned key stays on the flea");
    Check(custom.Contains(bitcoin) == hardening, "Banned item inside the pacifist categories is blacklisted only with hardening");
    Check(
        !hardening || banned.Where(id => !opened.Contains(id)).All(custom.Contains),
        "Hardening blacklists every banned item the allow-lists don't open"
    );
    Check(opened.Where(banned.Contains).All(id => !custom.Contains(id)), "No allow-list opening is blacklisted");
    // A mod unlocking the item after Softcore doesn't get it offered.
    fleaTemplates.Items[bitcoin].Properties!.CanSellOnRagfair = true;
    Check(custom.Contains(bitcoin) == hardening, "Later unlock leaves the hardened blacklist intact");
}

// 14: actual disabled startup still exposes an unchanged vanilla recipe snapshot.
var disabled = new SoftcoreConfig();
disabled.General.Enabled = false;
files.Save(SoftcoreFiles.ConfigFile, disabled);
var disabledState = new SoftcoreState();
var disabledHideout = Hideout();
var disabledMod = Construct<SoftcoreMod>(
    new()
    {
        ["logger"] = Silent<SoftcoreMod>.Create(),
        ["files"] = files,
        ["state"] = disabledState,
        ["templates"] = templates,
        ["hideout"] = disabledHideout,
        ["cloner"] = cloner,
    }
);
await disabledMod.OnLoadAsync(CancellationToken.None);
Check(
    disabledState.VanillaRecipes.Count == originalHideout.Production.Recipes.Count
        && disabledState.Results.Count == 0,
    "Disabled startup snapshots vanilla recipes without applying features"
);
Check(
    Snapshot(disabledState.VanillaRecipes) == Snapshot(disabledHideout.Production.Recipes),
    "Disabled snapshot is unchanged"
);

// 8/10: use real shared files and real craft page handlers without starting a web host.
files.Save(SoftcoreFiles.CraftsFile, new CraftData());
var webState = new SoftcoreState { VanillaRecipes = originalHideout.Production.Recipes };
var web = new SoftcoreWeb(webState, files, templates, originalHideout, null!, cloner);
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

Console.WriteLine(
    $"PASS: {checks} assertions covering all 15 reviewed findings; vanilla requirement round-trips, invalid input, atomic write failures, shared saves and stale tabs. No deployment, server or profile access."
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
