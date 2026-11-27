using Softcore.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Softcore.Modules;

/// <summary>
/// Item quality-of-life (container sizes, special slots, examining, stacks, restrictions), skill leveling and the
/// bot side of bigger ammo stacks. Multipliers run early once; absolute item edits run later through ApplyLate.
/// </summary>
[Injectable]
public sealed class MiscellaneousModule(
    SoftcoreState state,
    TemplateTable templates,
    GlobalTable globals,
    BotConfig botConfig
) : ISoftcoreModule
{
    public string Name => "Miscellaneous";

    public bool IsEnabled(SoftcoreConfig config) => config.Miscellaneous.Enabled;

    public void Apply(FeatureRunner run)
    {
        var options = state.Config.Miscellaneous;
        var items = templates.Items;

        run.Feature(
            "Bigger ammo stacks",
            options.AmmoStackMultiplier != 1,
            () =>
            {
                foreach (
                    var properties in items
                        .Values.Where(item => item.Parent == BaseClasses.AMMO)
                        .Select(item => item.Properties)
                )
                {
                    if (properties?.StackMaxSize is { } size and > 0)
                    {
                        properties.StackMaxSize = (int)
                            Math.Round(size * options.AmmoStackMultiplier);
                    }
                }
            }
        );
        run.Feature(
            "Skill exp buffs",
            options.SkillExpBuffs,
            () =>
            {
                var skills = globals.Configuration.SkillsSettings;
                skills.Vitality.DamageTakenAction *= 10;
                skills.Sniper.WeaponShotAction *= 10;
                skills.Surgery.SurgeryAction *= 10;
                skills.WeaponTreatment.SkillPointsPerRepair *= 100;

                // 3.11 meant to multiply these by 10 too, but its code never changed them (see PORTING.md).
                skills.MagDrills.RaidLoadedAmmoAction *= 10;
                skills.MagDrills.RaidUnloadedAmmoAction *= 10;
                skills.MagDrills.MagazineCheckAction *= 10;
            }
        );
        // 3.11 divided once per ammo item, which drove the value to 0; this divides once (see PORTING.md).
        run.Feature(
            "Bot ammo stack fix",
            options.BotAmmoStackFix && options.AmmoStackMultiplier > 1,
            () =>
            {
                botConfig.SecureContainerAmmoStackCount = Math.Max(
                    1,
                    (int)Math.Round(botConfig.SecureContainerAmmoStackCount / options.AmmoStackMultiplier)
                );
                return $"{botConfig.SecureContainerAmmoStackCount}";
            }
        );
    }

    /// <summary>
    /// Idempotent item/global edits, applied after ordinary PostLoad mods have added their content. Never calls Apply:
    /// multiplying ammo stacks, skills or the bot spare-ammo count twice would compound their changes.
    /// </summary>
    public void ApplyLate(FeatureRunner run)
    {
        var options = state.Config.Miscellaneous;
        var data = state.Items;
        var items = templates.Items;

        run.Feature(
            "Bigger hideout containers",
            options.BiggerHideoutContainers,
            () =>
                $"{Db.SetGrids(items, data.Grids.HideoutContainers, run, "Grids.HideoutContainers")} containers"
        );
        run.Feature("SICC case buff", options.SiccCaseBuff, () => SiccCase(run));

        var pockets = run.Items(data.SpecialSlotPockets, "SpecialSlotPockets");
        run.Feature(
            "Small cases in special slots",
            options.SmallCasesInSpecialSlots,
            () =>
            {
                foreach (var item in run.Items(data.SpecialSlotSmallCases, "SpecialSlotSmallCases"))
                {
                    Db.AllowInSlots(items, pockets, item);
                }
            }
        );

        run.Feature("Unexamined items", options.UnexaminedItems, () => UnexaminedItems(run));
        run.Feature(
            "Examine time",
            options.ExamineTime is not null,
            () =>
            {
                foreach (var properties in items.Values.Select(item => item.Properties))
                {
                    if (properties?.ExamineTime is > 0)
                    {
                        properties.ExamineTime = options.ExamineTime!.Value;
                    }
                }
            }
        );
        run.Feature(
            "No backpack restrictions",
            options.RemoveBackpackRestrictions,
            RemoveBackpackRestrictions
        );
        run.Feature(
            "No discard limit",
            options.RemoveDiscardLimit,
            () => globals.Configuration.DiscardLimitsEnabled = false
        );
        run.Feature(
            "Bigger currency stacks",
            options.CurrencyStacks,
            () =>
            {
                foreach (var entry in data.StackSizes)
                {
                    if (
                        run.Item(entry.Item, "StackSizes") is { } id
                        && items.GetValueOrDefault(id)?.Properties is { } properties
                    )
                    {
                        properties.StackMaxSize = entry.Size;
                    }
                }
            }
        );
        run.Feature(
            "No raid item limits",
            options.RemoveRaidItemLimits,
            () => globals.Configuration.RestrictionsInRaid = []
        );

    }

    /// <summary>The SICC takes everything the documents case takes, plus the extras (key tool).</summary>
    private string SiccCase(FeatureRunner run)
    {
        var documents = Db.GridFilter(
            templates.Items.GetValueOrDefault(ItemTpl.CONTAINER_DOCUMENTS_CASE)
        );
        var sicc = Db.GridFilter(templates.Items.GetValueOrDefault(ItemTpl.CONTAINER_SICC));
        if (documents is null || sicc is null)
        {
            throw new InvalidOperationException("documents case or SICC has no grid filter");
        }

        sicc.UnionWith(documents);
        sicc.UnionWith(run.Items(state.Items.SiccExtraItems, "SiccExtraItems"));
        return $"{sicc.Count} allowed entries";
    }

    /// <summary>BSG made almost everything examined by default; this reverts it, except for the listed classes and items.</summary>
    private string UnexaminedItems(FeatureRunner run)
    {
        var exceptions = state.Items.ExaminedExceptions;
        var keepClasses = run.Classes(exceptions.Classes, "ExaminedExceptions.Classes");
        var keepItems = run.Items(exceptions.Items, "ExaminedExceptions.Items");
        var changed = 0;
        foreach (var item in templates.Items.Values)
        {
            if (
                keepClasses.Contains(item.Parent)
                || keepItems.Contains(item.Id)
                || item.Properties?.ExaminedByDefault != true
            )
            {
                continue;
            }

            item.Properties.ExaminedByDefault = false;
            changed++;
        }

        return $"{changed} items";
    }

    /// <summary>
    /// Containers that refuse cases (backpacks: medicine case, item case, ..., and secure containers) accept everything
    /// instead. 3.11 recognized them by the ammunition case in their first grid's exclusion list; 4.1 no longer excludes
    /// the ammunition case anywhere, so any case (an item of class SimpleContainer) marks them now, and every grid is
    /// cleared, not only the first (see PORTING.md).
    /// </summary>
    private string RemoveBackpackRestrictions()
    {
        var cases = templates
            .Items.Values.Where(item => item.Parent == BaseClasses.SIMPLE_CONTAINER)
            .Select(item => item.Id)
            .ToHashSet();
        var changed = 0;
        foreach (var item in templates.Items.Values.Where(item => item.Type == "Item"))
        {
            var filters = (item.Properties?.Grids ?? [])
                .SelectMany(grid => grid.Properties?.Filters ?? [])
                .ToList();
            if (!filters.Any(filter => filter.ExcludedFilter?.Overlaps(cases) == true))
            {
                continue;
            }

            foreach (var filter in filters)
            {
                filter.ExcludedFilter?.Clear();
            }

            changed++;
        }

        return $"{changed} containers";
    }
}
