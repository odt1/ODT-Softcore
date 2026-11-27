using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Enums.Hideout;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Softcore.Core;

/// <summary>Small helpers for the database shapes several modules touch: item grids, slot filters, hideout requirements.</summary>
public static class Db
{
    /// <summary>Allowed-items filter of an item's first grid, or null if it has none.</summary>
    public static HashSet<MongoId>? GridFilter(TemplateItem? item) =>
        item?.Properties?.Grids?.FirstOrDefault()?.Properties?.Filters?.FirstOrDefault()?.Filter;

    /// <summary>Applies grid sizes from data; returns how many items changed.</summary>
    public static int SetGrids(
        Dictionary<MongoId, TemplateItem> items,
        IEnumerable<GridEntry> entries,
        FeatureRunner run,
        string context
    )
    {
        var changed = 0;
        foreach (var entry in entries)
        {
            if (run.Item(entry.Item, context) is not { } id)
            {
                continue;
            }

            var grid = items.GetValueOrDefault(id)?.Properties?.Grids?.FirstOrDefault()?.Properties;
            if (grid is null)
            {
                run.Warn($"{context}: {entry.Item} has no grid");
                continue;
            }

            grid.CellsH = entry.CellsH ?? grid.CellsH;
            grid.CellsV = entry.CellsV ?? grid.CellsV;
            changed++;
        }

        return changed;
    }

    /// <summary>Allows an item in every slot of the given pockets.</summary>
    public static void AllowInSlots(
        Dictionary<MongoId, TemplateItem> items,
        IEnumerable<MongoId> pockets,
        MongoId allowed
    )
    {
        foreach (var pocket in pockets)
        {
            foreach (var slot in items.GetValueOrDefault(pocket)?.Properties?.Slots ?? [])
            {
                slot.Properties?.Filters?.FirstOrDefault()?.Filter?.Add(allowed);
            }
        }
    }

    /// <summary>Resolves an item reference only when its concrete template is loaded.</summary>
    public static MongoId? ExistingItem(
        string? name,
        TemplateTable templates,
        FeatureRunner run,
        string context
    )
    {
        if (run.Item(name, context) is not { } id)
        {
            return null;
        }
        if (templates.Items.TryGetValue(id, out var item) && item.Type == "Item")
        {
            return id;
        }
        run.Warn($"{context}: item '{name}' has no loaded item template; skipped");
        return null;
    }

    /// <summary>Builds one requirement without losing native metadata, or null if any reference is invalid.</summary>
    public static Requirement? BuildRequirement(
        RequirementData? data,
        TemplateTable templates,
        FeatureRunner run,
        string context
    )
    {
        if (data is null)
        {
            run.Warn($"{context}: null requirement");
            return null;
        }
        var kinds = new[] { data.Item, data.Tool, data.Resource, data.Area, data.Quest }.Count(
            value => value is not null
        );
        if (kinds > 1 || (kinds == 0 && data.Native is null))
        {
            run.Warn(
                $"{context}: requirement must have exactly one of Item, Tool, Resource, Area or Quest"
            );
            return null;
        }
        var built = data.Native is { } native
            ? native with
            {
                GameVersions = native.GameVersions is null ? null : [.. native.GameVersions],
            }
            : new Requirement();
        if ((data.Item ?? data.Tool ?? data.Resource) is { } name)
        {
            if (ExistingItem(name, templates, run, context) is not { } item)
            {
                return null;
            }
            built.TemplateId = item;
            built.Type =
                data.Item is not null ? "Item"
                : data.Tool is not null ? "Tool"
                : "Resource";
            if (data.Item is not null)
            {
                built.Count = data.Count ?? (data.Native is null ? 1 : null);
                if (data.Native is null)
                {
                    built.IsFunctional = false;
                    built.IsEncoded = false;
                }
            }
            else if (data.Resource is not null)
            {
                built.Resource = data.Count ?? (data.Native is null ? 1 : null);
            }
        }
        else if (data.Area is not null)
        {
            if (run.Area(data.Area, context) is not { } area || area == HideoutAreas.NotSet)
            {
                run.Warn($"{context}: invalid area requirement");
                return null;
            }
            built.Type = "Area";
            built.AreaType = (int)area;
            built.RequiredLevel = data.Level ?? (data.Native is null ? 1 : null);
        }
        else if (data.Quest is not null)
        {
            if (!MongoId.IsValidMongoId(data.Quest))
            {
                run.Warn($"{context}: quest '{data.Quest}' is not an id");
                return null;
            }
            built.Type = "QuestComplete";
            built.QuestId = new MongoId(data.Quest);
        }

        // Preserved native requirements still need valid references; they are not a validation escape hatch.
        if (
            built.TemplateId is { } tpl
            && ExistingItem(tpl.ToString(), templates, run, context) is null
        )
        {
            return null;
        }
        if (built.QuestId is { } quest && !templates.Quests.ContainsKey(quest))
        {
            run.Warn($"{context}: quest '{quest}' is not loaded");
            return null;
        }
        if (string.IsNullOrWhiteSpace(built.Type))
        {
            run.Warn($"{context}: requirement has no type");
            return null;
        }
        return built;
    }

    /// <summary>All requirements must resolve; never silently remove a recipe's cost or prerequisite.</summary>
    public static List<Requirement>? BuildRequirements(
        IEnumerable<RequirementData>? data,
        TemplateTable templates,
        FeatureRunner run,
        string context
    )
    {
        if (data is null)
        {
            run.Warn($"{context}: requirements must not be null; skipped");
            return null;
        }
        var built = new List<Requirement>();
        foreach (var entry in data)
        {
            if (BuildRequirement(entry, templates, run, context) is not { } requirement)
            {
                run.Warn($"{context}: invalid requirement; entire recipe/change skipped");
                return null;
            }
            built.Add(requirement);
        }
        return built;
    }

    /// <summary>Builds a production recipe from data/recipes.jsonc, or null (with a warning) if it doesn't resolve.</summary>
    public static HideoutProduction? BuildRecipe(
        NewRecipe recipe,
        TemplateTable templates,
        FeatureRunner run
    )
    {
        var context = $"recipe {recipe.Id} ({recipe.Product})";
        if (!MongoId.IsValidMongoId(recipe.Id))
        {
            run.Warn($"{context}: Id must be a 24-character hex id");
            return null;
        }

        if (
            run.Area(recipe.Area, context) is not { } area
            || ExistingItem(recipe.Product, templates, run, context) is not { } product
            || BuildRequirements(recipe.Requirements, templates, run, context)
                is not { } requirements
        )
        {
            return null;
        }

        return new HideoutProduction
        {
            Id = new MongoId(recipe.Id),
            AreaType = area,
            EndProduct = product,
            Count = recipe.Count,
            ProductionTime = recipe.Time,
            Requirements = requirements,
            NeedFuelForAllProductionTime = recipe.NeedFuel,
            Continuous = recipe.Continuous,
            ProductionLimitCount = recipe.ProductionLimit,
            Locked = recipe.Locked,
            IsEncoded = false,
            IsCodeProduction = false,
        };
    }

    /// <summary>Adds recipes of the given groups, skipping disabled entries and ids that already exist.</summary>
    public static string AddRecipes(
        HideoutProductionData production,
        IEnumerable<NewRecipe> recipes,
        Func<string, bool> group,
        TemplateTable templates,
        FeatureRunner run
    )
    {
        production.Recipes ??= [];
        var existing = production.Recipes.Select(recipe => recipe.Id).ToHashSet();
        var added = 0;
        var disabled = 0;
        foreach (var recipe in recipes.Where(recipe => group(recipe.Group)))
        {
            if (recipe.Disabled)
            {
                disabled++;
                continue;
            }

            if (BuildRecipe(recipe, templates, run) is not { } built)
            {
                continue;
            }

            if (!existing.Add(built.Id))
            {
                run.Warn($"recipe {recipe.Id} ({recipe.Product}): id already exists, skipped");
                continue;
            }

            production.Recipes.Add(built);
            added++;
        }

        return disabled > 0 ? $"{added} added, {disabled} disabled in data" : $"{added} added";
    }

    public static bool IsStashArea(HideoutArea area) => area.Type == HideoutAreas.Stash;
}
