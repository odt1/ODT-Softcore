using Softcore.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils.Cloners;

namespace Softcore.Modules;

/// <summary>
/// Recipe rebalance (data/crafts.jsonc) and new recipes (data/recipes.jsonc). Recipes other mods add after the main
/// pass get their changes from the late pass (Crafting.LateRecipes).
/// </summary>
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

    /// <summary>
    /// Recipes other mods added after the main pass, taken from the running server: their craft changes, then the
    /// Hideout recipe speeds the main pass gave every other recipe. Called by SoftcoreLateLoad.
    /// </summary>
    public void ApplyLate(FeatureRunner run, HideoutModule hideoutModule) =>
        run.Feature(
            "Recipes added later",
            state.Config.Crafting.LateRecipes,
            () => LateRecipes(run, hideoutModule)
        );

    /// <summary>
    /// The running server's recipes that were neither there for the main pass nor added by Softcore. Copies, so
    /// the craft editor can show them as their mods made them.
    /// </summary>
    public List<HideoutProduction> FindLateRecipes(ICloner cloner)
    {
        var known = state
            .VanillaRecipes.Select(recipe => recipe.Id.ToString())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        known.UnionWith(state.Recipes.Recipes.Select(recipe => recipe.Id));
        return (hideout.Production.Recipes ?? [])
            .Where(recipe => !known.Contains(recipe.Id.ToString()))
            .Select(recipe => cloner.Clone(recipe)!)
            .ToList();
    }

    private string CraftChanges(FeatureRunner run)
    {
        var recipes = (hideout.Production.Recipes ?? []).ToDictionary(recipe => recipe.Id);
        var changed = 0;
        var deferred = 0;
        foreach (var change in state.Crafts.Crafts)
        {
            var context = $"craft {change.Recipe} ({change.Product})";
            if (!MongoId.IsValidMongoId(change.Recipe))
            {
                run.Warn($"{context}: recipe not found");
                continue;
            }

            if (!recipes.TryGetValue(new MongoId(change.Recipe), out var recipe))
            {
                // A mod may add it after the main pass; the late pass applies it or warns.
                if (state.Config.Crafting.LateRecipes)
                {
                    deferred++;
                }
                else
                {
                    run.Warn($"{context}: recipe not found");
                }
                continue;
            }

            if (ApplyToProduct(recipe, change, run, context))
            {
                changed++;
            }
        }

        return $"{changed} of {state.Crafts.Crafts.Count} recipes changed"
            + (deferred > 0 ? $", {deferred} left for Recipes added later" : "");
    }

    private string LateRecipes(FeatureRunner run, HideoutModule hideoutModule)
    {
        var live = (hideout.Production.Recipes ?? []).ToDictionary(recipe => recipe.Id);
        // state.LateRecipes holds copies for the craft editor; edit the server's own objects.
        var late = state
            .LateRecipes.Select(recipe => live.GetValueOrDefault(recipe.Id))
            .OfType<HideoutProduction>()
            .ToDictionary(recipe => recipe.Id);

        var changed = 0;
        if (state.Config.Crafting.CraftChanges)
        {
            foreach (var change in state.Crafts.Crafts)
            {
                if (!MongoId.IsValidMongoId(change.Recipe))
                {
                    continue; // the main pass warned
                }

                var context = $"craft {change.Recipe} ({change.Product})";
                var id = new MongoId(change.Recipe);
                if (late.TryGetValue(id, out var recipe))
                {
                    if (ApplyToProduct(recipe, change, run, context))
                    {
                        changed++;
                    }
                }
                else if (!live.ContainsKey(id))
                {
                    run.Warn($"{context}: recipe not found, also not among recipes added later");
                }
            }
        }

        var speeds = hideoutModule.IsEnabled(state.Config)
            ? $"{hideoutModule.SpeedUpLate(late.Values)} sped up"
            : "no speed-up (Hideout off)";
        return $"{late.Count} recipes: {changed} changed, {speeds}";
    }

    /// <summary>Applies a change to a recipe after checking that the recipe makes the change's product.</summary>
    private bool ApplyToProduct(
        HideoutProduction recipe,
        CraftChange change,
        FeatureRunner run,
        string context
    )
    {
        if (Db.ExistingItem(change.Product, templates, run, context) is not { } product)
        {
            return false;
        }

        if (recipe.EndProduct != product)
        {
            run.Warn(
                $"{context}: recipe makes {Refs.ItemName(recipe.EndProduct)}, not {change.Product}; skipped"
            );
            return false;
        }

        return Apply(recipe, change, templates, run, context);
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
