using Softcore.Core;
using Softcore.Modules;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils.Cloners;

namespace Softcore;

/// <summary>A game system Softcore changes. Each feature inside is one FeatureRunner.Feature call.</summary>
public interface ISoftcoreModule
{
    string Name { get; }

    bool IsEnabled(SoftcoreConfig config);

    void Apply(FeatureRunner run);
}

/// <summary>
/// Entry point. Preload + 1 is SPT 4.1's equivalent of the 3.x postDBLoad hook: the database and configs are loaded,
/// and nothing has generated flea offers, Fence assorts or the handbook price cache yet.
/// </summary>
[Injectable(TypePriority = OnLoadOrder.Preload + 1)]
public sealed class SoftcoreMod(
    ISptLogger<SoftcoreMod> logger,
    SoftcoreFiles files,
    SoftcoreState state,
    TemplateTable templates,
    HideoutTable hideout,
    RagfairConfig ragfairConfig,
    ICloner cloner,
    EconomyModule economy,
    FleaModule flea,
    TraderModule traders,
    InsuranceModule insurance,
    ProgressionModule progression,
    HideoutModule hideoutModule,
    CraftingModule crafting,
    ScavCaseModule scavCase,
    MiscellaneousModule miscellaneous
) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        files.LoadAll(state);
        // Browsing/editing vanilla recipes remains available when the overhaul is disabled.
        state.VanillaRecipes = cloner.Clone(hideout.Production.Recipes) ?? [];
        if (!state.Config.General.Enabled)
        {
            logger.Info(
                $"[Softcore] {ModInfo.Version} disabled in {files.PathOf(SoftcoreFiles.ConfigFile)}"
            );
            return Task.CompletedTask;
        }

        var run = new FeatureRunner(logger, state.Config.General.Debug);

        // Flea (barter requests) and Traders (Fence) rely on it.
        run.Module = "General";
        run.Feature("BSG flea blacklist", true, () => LoadFleaBlacklist(run));

        // Order matters:
        // - Economy first: SPT's handbook price cache is built on the first price lookup and never rebuilt,
        //   so every handbook edit must happen before anything reads a price (Traders, ScavCase).
        // - Progression and vanilla craft changes run before Hideout, so their times receive the speed-up.
        //   Crafting's new non-container recipes run after Hideout and retain their written times.
        ISoftcoreModule[] modules =
        [
            economy,
            flea,
            traders,
            insurance,
            progression,
            hideoutModule,
            crafting,
            scavCase,
            miscellaneous,
        ];

        foreach (var module in modules)
        {
            if (ReferenceEquals(module, hideoutModule) && crafting.IsEnabled(state.Config))
            {
                run.Module = crafting.Name;
                crafting.ApplyChangesBeforeHideout(run);
            }
            run.Module = module.Name;
            if (module.IsEnabled(state.Config))
            {
                module.Apply(run);
            }
            else
            {
                run.Feature("(whole section)", false, () => { });
            }
        }

        state.Results = run.Results;
        // The late item pass appends its results and writes the single final summary.
        return Task.CompletedTask;
    }

    private string LoadFleaBlacklist(FeatureRunner run)
    {
        if (BsgFleaBlacklist.Load(templates.Items) is not { } blacklist)
        {
            state.FleaBannedItems = BsgFleaBlacklist.FromDatabase(templates.Items);
            run.Warn(
                $"{Path.GetFullPath(BsgFleaBlacklist.VanillaItemsPath)} not found; using the loaded database instead, where mods that unlocked the flea before Softcore can't be told apart"
            );
            return $"{state.FleaBannedItems.Count} items (loaded database)";
        }

        state.FleaBannedItems = blacklist.Items;
        if (blacklist.Unlocked.Count > 0)
        {
            var examples = string.Join(
                ", ",
                blacklist.Unlocked.Take(5).Select(id => Refs.ItemName(id))
            );
            run.Warn(
                $"{blacklist.Unlocked.Count} of them are already sellable on the flea, so another mod unlocked them ({examples}, ...). Softcore still keeps them out of barter requests and Fence's assort."
            );
        }

        if (!ragfairConfig.Dynamic.Blacklist.EnableBsgList)
        {
            run.Warn(
                "SPT's ragfair enableBsgList is off, so SPT makes every item sellable on the flea after Softcore has run. Softcore still keeps BSG's flea-banned items out of barter requests and Fence's assort."
            );
        }

        var fromMods = blacklist.Items.Count - blacklist.Vanilla;
        return $"{blacklist.Vanilla} items from SPT's items.json, {fromMods} added by mods";
    }
}
