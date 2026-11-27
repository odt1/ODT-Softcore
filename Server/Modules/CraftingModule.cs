using Softcore.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Softcore.Modules;

/// <summary>Recipe rebalance (data/crafts.jsonc) and new recipes (data/recipes.jsonc).</summary>
[Injectable]
public sealed class CraftingModule(
    SoftcoreState state,
    HideoutTable hideout,
    TemplateTable templates
) : ISoftcoreModule
{
    public string Name => "Crafting";

    public bool IsEnabled(SoftcoreConfig config) => config.Crafting.Enabled;

    /// <summary>Vanilla changes run before Hideout so explicit times receive the configured speed.</summary>
    public void ApplyChangesBeforeHideout(FeatureRunner run) =>
        run.Feature("Craft changes", state.Config.Crafting.CraftChanges, () => CraftChanges(run));

    /// <summary>New non-container recipes run after Hideout and retain their written times.</summary>
    public void Apply(FeatureRunner run)
    {
        var options = state.Config.Crafting;
        run.Feature(
            "New recipes",
            options.NewRecipes,
            () =>
                Db.AddRecipes(
                    hideout.Production,
                    state.Recipes.Recipes,
                    group => group != "containers",
                    templates,
                    run
                )
        );
    }

    private string CraftChanges(FeatureRunner run)
    {
        var recipes = (hideout.Production.Recipes ?? []).ToDictionary(recipe => recipe.Id);
        var changed = 0;
        foreach (var change in state.Crafts.Crafts)
        {
            var context = $"craft {change.Recipe} ({change.Product})";
            if (
                !MongoId.IsValidMongoId(change.Recipe)
                || !recipes.TryGetValue(new MongoId(change.Recipe), out var recipe)
            )
            {
                run.Warn($"{context}: recipe not found");
                continue;
            }

            if (Db.ExistingItem(change.Product, templates, run, context) is not { } product)
            {
                continue;
            }

            if (recipe.EndProduct != product)
            {
                run.Warn(
                    $"{context}: recipe makes {Refs.ItemName(recipe.EndProduct)}, not {change.Product}; skipped"
                );
                continue;
            }

            if (Apply(recipe, change, templates, run, context))
            {
                changed++;
            }
        }

        return $"{changed} of {state.Crafts.Crafts.Count} recipes changed";
    }

    /// <summary>Order: Requirements, Need, Swap, AllCounts, Add, then Count, Time, AreaLevel (see CraftChange).</summary>
    public static bool Apply(
        HideoutProduction recipe,
        CraftChange change,
        TemplateTable templates,
        FeatureRunner run,
        string context
    )
    {
        // Work on copies; an invalid cost/prerequisite must not leave a partially edited recipe.
        var requirements = change.Requirements is null
            ? (recipe.Requirements ?? []).Select(requirement => requirement with { }).ToList()
            : Db.BuildRequirements(change.Requirements, templates, run, context);
        var additions = change.Add is null
            ? []
            : Db.BuildRequirements(change.Add, templates, run, context);
        if (requirements is null || additions is null)
        {
            return false;
        }

        foreach (var (name, count) in change.Need ?? [])
        {
            if (FindItemRequirement(requirements, name, run, context) is not { } requirement)
            {
                return false;
            }
            requirement.Count = count;
        }

        foreach (var (from, to) in change.Swap ?? [])
        {
            if (
                FindItemRequirement(requirements, from, run, context) is not { } requirement
                || Db.ExistingItem(to, templates, run, context) is not { } replacement
            )
            {
                return false;
            }
            requirement.TemplateId = replacement;
        }

        if (change.AllCounts is { } allCounts)
        {
            foreach (var requirement in requirements.Where(requirement => requirement.Count is > 0))
            {
                requirement.Count = allCounts;
            }
        }

        requirements.AddRange(additions);

        if (change.AreaLevel is { } areaLevel)
        {
            if (requirements.FirstOrDefault(requirement => requirement.Type == "Area") is { } area)
            {
                area.RequiredLevel = areaLevel;
            }
            else
            {
                run.Warn($"{context}: no area requirement to set AreaLevel on; skipped");
                return false;
            }
        }

        recipe.Requirements = requirements;
        recipe.Count = change.Count ?? recipe.Count;
        recipe.ProductionTime = change.Time ?? recipe.ProductionTime;
        return true;
    }

    private static Requirement? FindItemRequirement(
        List<Requirement> requirements,
        string name,
        FeatureRunner run,
        string context
    )
    {
        if (run.Item(name, context) is not { } id)
        {
            return null;
        }

        var requirement = requirements.FirstOrDefault(requirement => requirement.TemplateId == id);
        if (requirement is null)
        {
            run.Warn($"{context}: recipe has no requirement {name}");
        }

        return requirement;
    }
}
