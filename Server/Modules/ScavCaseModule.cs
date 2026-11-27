using Softcore.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Items;
using SPTarkov.Server.Core.Services.Server;

namespace Softcore.Modules;

/// <summary>Scav case: a filtered reward pool, alcohol-only launches with new value tiers, and faster launches.</summary>
[Injectable]
public sealed class ScavCaseModule(
    SoftcoreState state,
    TemplateTable templates,
    TradersTable traders,
    HideoutTable hideout,
    ScavCaseConfig scavCaseConfig,
    ItemFilterService itemFilterService,
    SeasonalEventService seasonalEventService
) : ISoftcoreModule
{
    public string Name => "Scav case";

    public bool IsEnabled(SoftcoreConfig config) => config.ScavCase.Enabled;

    public void Apply(FeatureRunner run)
    {
        var options = state.Config.ScavCase;

        // Rebalance replaces the launches, Speed then applies to the new ones (same order as 3.11).
        run.Feature("Better rewards", options.BetterRewards, () => BetterRewards(run));
        run.Feature("Rebalance", options.Rebalance, () => Rebalance(run));
        run.Feature(
            "Speed",
            options.Speed != 1,
            () =>
            {
                foreach (var recipe in hideout.Production.ScavRecipes ?? [])
                {
                    recipe.ProductionTime = Math.Round(
                        (recipe.ProductionTime ?? 0) / options.Speed
                    );
                }
            }
        );
    }

    /// <summary>
    /// Keeps an item in the reward pool when it passes the filters below and is either not sold by any trader,
    /// worth at least MinPriceForBuyable, or of a whitelisted class. Everything else goes on SPT's reward blacklist.
    /// The intent is that a launch always gives something valuable or usable.
    /// </summary>
    private string BetterRewards(FeatureRunner run)
    {
        var data = state.ScavCase;
        var whitelist = run.Classes(data.RewardClassWhitelist, "RewardClassWhitelist");
        var blacklist = run.Items(data.RewardItemBlacklist, "RewardItemBlacklist");

        // Anything a trader sells (except Lightkeeper and built-in armor inserts) counts as easy to get.
        var buyable = traders
            .Where(trader => trader.Key != Traders.LIGHTHOUSEKEEPER)
            .SelectMany(trader => trader.Value.Assort?.Items ?? [])
            .Select(item => item.Template)
            .Where(tpl =>
                templates.Items.GetValueOrDefault(tpl)?.Parent != BaseClasses.BUILT_IN_INSERTS
            )
            .ToHashSet();

        scavCaseConfig.RewardItemParentBlacklist = run.Classes(
            data.ParentBlacklist,
            "ParentBlacklist"
        );

        // Do not hydrate SPT's shared handbook cache before Fence generation (700000); later mods may still edit it.
        var prices = templates
            .Handbook.Items.GroupBy(entry => entry.Id)
            .ToDictionary(group => group.Key, group => group.First().Price ?? 0);
        var removed = 0;
        foreach (var item in templates.Items.Values.Where(item => item.Type == "Item"))
        {
            var price = prices.GetValueOrDefault(item.Id);
            var keep =
                PassesFilters(item, price, blacklist)
                && (
                    !buyable.Contains(item.Id)
                    || price >= data.MinPriceForBuyable
                    || whitelist.Contains(item.Parent)
                );
            if (!keep && scavCaseConfig.RewardItemBlacklist.Add(item.Id))
            {
                removed++;
            }
        }

        return $"{removed} items removed from the reward pool";
    }

    private bool PassesFilters(TemplateItem item, double price, HashSet<MongoId> blacklist) =>
        !item.Parent.IsEmpty
        && item.Properties?.QuestItem != true
        && !blacklist.Contains(item.Id)
        && !itemFilterService.IsItemBlacklisted(item.Id)
        && !itemFilterService.IsBossItem(item.Id)
        && !itemFilterService.IsItemRewardBlacklisted(item.Id)
        && !seasonalEventService.ItemIsSeasonalRelated(item.Id)
        && price >= 2;

    private string Rebalance(FeatureRunner run)
    {
        var data = state.ScavCase;
        foreach (var (tier, range) in data.ValueRanges)
        {
            scavCaseConfig.RewardItemValueRangeRub[tier] = new MinMax<double>(range.Min, range.Max);
        }

        var recipes = new List<ScavRecipe>();
        foreach (var recipe in data.Recipes)
        {
            var context = $"scav case recipe {recipe.Id}";
            if (!MongoId.IsValidMongoId(recipe.Id))
            {
                run.Warn($"{context}: Id must be a 24-character hex id");
                continue;
            }

            if (
                Db.BuildRequirements(recipe.Requirements, templates, run, context)
                is not { } requirements
            )
            {
                continue;
            }
            recipes.Add(
                new ScavRecipe
                {
                    Id = new MongoId(recipe.Id),
                    Requirements = requirements,
                    ProductionTime = recipe.Time,
                    EndProducts = new EndProducts
                    {
                        Common = new MinMax<int>(recipe.Common.Min, recipe.Common.Max),
                        Rare = new MinMax<int>(recipe.Rare.Min, recipe.Rare.Max),
                        Superrare = new MinMax<int>(recipe.Superrare.Min, recipe.Superrare.Max),
                    },
                }
            );
        }

        if (recipes.Count == 0)
        {
            run.Warn("Recipes: none valid, vanilla scav case launches kept");
            return "vanilla launches kept";
        }

        hideout.Production.ScavRecipes = recipes;
        return $"{recipes.Count} launches, {data.ValueRanges.Count} value tiers";
    }
}
