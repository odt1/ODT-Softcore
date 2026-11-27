using Softcore.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Softcore.Modules;

/// <summary>
/// Hideout pacing: much faster construction and crafts, paid for with fuel, and the bitcoin farm.
/// Crafting runs after this module, so the recipes it adds keep the times written in recipes.jsonc.
/// </summary>
[Injectable]
public sealed class HideoutModule(
    SoftcoreState state,
    HideoutTable hideout,
    GlobalTable globals,
    HideoutConfig hideoutConfig
) : ISoftcoreModule
{
    /// <summary>Products with their own speed setting, left out of Hideout.CraftSpeed.</summary>
    private static readonly HashSet<MongoId> OwnSpeed =
    [
        ItemTpl.BARTER_PHYSICAL_BITCOIN,
        ItemTpl.DRINK_BOTTLE_OF_FIERCE_HATCHLING_MOONSHINE,
        ItemTpl.DRINK_CANISTER_WITH_PURIFIED_WATER,
    ];

    public string Name => "Hideout";

    public bool IsEnabled(SoftcoreConfig config) => config.Hideout.Enabled;

    public void Apply(FeatureRunner run)
    {
        var options = state.Config.Hideout;
        var recipes = hideout.Production.Recipes ?? [];

        run.Feature(
            "Construction speed",
            options.ConstructionSpeed != 1,
            () =>
            {
                foreach (
                    var stage in hideout.Areas.SelectMany(area =>
                        area.Stages?.Values ?? Enumerable.Empty<Stage>()
                    )
                )
                {
                    stage.ConstructionTime = Math.Round(
                        (stage.ConstructionTime ?? 0) / options.ConstructionSpeed
                    );
                }
            }
        );
        run.Feature(
            "Craft speed",
            options.CraftSpeed != 1,
            () =>
                SpeedUp(
                    recipes.Where(recipe => !OwnSpeed.Contains(recipe.EndProduct)),
                    options.CraftSpeed
                )
        );
        run.Feature(
            "Moonshine speed",
            options.MoonshineSpeed != 1,
            () =>
                SpeedUp(
                    Producing(recipes, ItemTpl.DRINK_BOTTLE_OF_FIERCE_HATCHLING_MOONSHINE),
                    options.MoonshineSpeed
                )
        );
        run.Feature(
            "Purified water speed",
            options.PurifiedWaterSpeed != 1,
            () =>
                SpeedUp(
                    Producing(recipes, ItemTpl.DRINK_CANISTER_WITH_PURIFIED_WATER),
                    options.PurifiedWaterSpeed
                )
        );
        run.Feature(
            "Cultist circle speed",
            options.CultistCircleSpeed != 1,
            () => CultistCircle(options.CultistCircleSpeed)
        );
        run.Feature(
            "Crafting skill exp",
            options.HideoutSkillExpMultiplier != 1,
            () =>
            {
                if (
                    !double.IsFinite(options.HideoutSkillExpMultiplier)
                    || options.HideoutSkillExpMultiplier <= 0
                )
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(options.HideoutSkillExpMultiplier),
                        "Crafting XP multiplier must be finite and positive."
                    );
                }
                // An int in SPT 4.1; its native consumer divides by this interval.
                hideoutConfig.HoursForSkillCrafting = (int)
                    Math.Clamp(
                        Math.Round(
                            hideoutConfig.HoursForSkillCrafting / options.HideoutSkillExpMultiplier
                        ),
                        1,
                        int.MaxValue
                    );
                return $"{hideoutConfig.HoursForSkillCrafting}";
            }
        );
        run.Feature(
            "Bitcoin farm speed",
            options.BitcoinSpeed != 1,
            () =>
            {
                foreach (var recipe in Producing(recipes, ItemTpl.BARTER_PHYSICAL_BITCOIN))
                {
                    recipe.ProductionTime = Math.Round(
                        (recipe.ProductionTime ?? 0) / options.BitcoinSpeed
                    );
                }
            }
        );
        run.Feature(
            "GPU efficiency",
            options.GpuBoostRate is not null,
            () => hideout.Settings.GpuBoostRate = options.GpuBoostRate
        );
        run.Feature(
            "Fuel consumption",
            options.FuelConsumptionMultiplier != 1,
            () => hideout.Settings.GeneratorFuelFlowRate *= options.FuelConsumptionMultiplier
        );
        run.Feature(
            "Gym with severe muscle pain",
            options.MusclePainGymEffectivity is not null,
            () =>
                globals.Configuration.Health.Effects.SevereMusclePain.GymEffectivity = options
                    .MusclePainGymEffectivity!
                    .Value
        );
    }

    private static IEnumerable<HideoutProduction> Producing(
        IEnumerable<HideoutProduction> recipes,
        MongoId product
    ) => recipes.Where(recipe => recipe.EndProduct == product);

    private static string SpeedUp(IEnumerable<HideoutProduction> recipes, double speed)
    {
        var changed = 0;
        foreach (var recipe in recipes)
        {
            recipe.ProductionTime = Math.Ceiling((recipe.ProductionTime ?? 0) / speed);
            changed++;
        }

        return $"{changed} recipes";
    }

    private void CultistCircle(double speed)
    {
        var circle = hideoutConfig.CultistCircle;
        circle.HideoutTaskRewardTimeSeconds = (int)
            Math.Ceiling(circle.HideoutTaskRewardTimeSeconds / speed);
        foreach (var threshold in circle.CraftTimeThresholds)
        {
            threshold.CraftTimeSeconds = (int)Math.Ceiling(threshold.CraftTimeSeconds / speed);
        }

        foreach (var reward in circle.DirectRewards)
        {
            reward.CraftTimeSeconds = (int)Math.Ceiling(reward.CraftTimeSeconds / speed);
        }
    }
}
