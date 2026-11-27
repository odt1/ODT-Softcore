using Softcore.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Enums.Hideout;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils.Json;

namespace Softcore.Modules;

/// <summary>
/// Long-term progression: the stash, secure containers earned through crafts, the reworked Collector and quest tweaks.
/// Runs before Hideout so the secure container recipes get the craft speed-up, as in 3.11.
/// </summary>
[Injectable]
public sealed class ProgressionModule(
    SoftcoreState state,
    TemplateTable templates,
    TradersTable traders,
    HideoutTable hideout,
    HideoutConfig hideoutConfig,
    LocaleTable locales
) : ISoftcoreModule
{
    private static readonly MongoId CollectorQuest = new("5c51aac186f77432ea65c552");
    private static readonly MongoId CollectorGammaCondition = new("639135534b15ca31f76bc319");
    private static readonly MongoId CollectorLevelCondition = new("51d33b2d4fad9e61441772c0");

    private static readonly HashSet<MongoId> StartingStashes =
    [
        ItemTpl.STASH_STANDARD_STASH_10X30,
        ItemTpl.STASH_LEFT_BEHIND_STASH_10X40,
        ItemTpl.STASH_PREPARE_FOR_ESCAPE_STASH_10X50,
        ItemTpl.STASH_EDGE_OF_DARKNESS_STASH_10X68,
        ItemTpl.STASH_THE_UNHEARD_EDITION_STASH_10X72,
    ];

    public string Name => "Progression";

    public bool IsEnabled(SoftcoreConfig config) => config.Progression.Enabled;

    public void Apply(FeatureRunner run)
    {
        var options = state.Config.Progression;
        var stashStages = hideout
            .Areas.Where(Db.IsStashArea)
            .SelectMany(area => area.Stages?.Values ?? Enumerable.Empty<Stage>())
            .ToList();
        run.Feature("Progressive stash", options.ProgressiveStash, ProgressiveStash);
        run.Feature(
            "Bigger stash",
            options.BiggerStash,
            () =>
                $"{Db.SetGrids(templates.Items, state.Items.Grids.Stashes, run, "Grids.Stashes")} stashes"
        );
        run.Feature(
            "Cheaper stash upgrades",
            options.StashCurrencyDivisor != 1,
            () =>
            {
                foreach (
                    var requirement in stashStages.SelectMany(stage => stage.Requirements ?? [])
                )
                {
                    if (
                        (
                            requirement.TemplateId == ItemTpl.MONEY_ROUBLES
                            || requirement.TemplateId == ItemTpl.MONEY_EUROS
                        ) && requirement.Count is { } count
                    )
                    {
                        requirement.Count = (int)Math.Round(count / options.StashCurrencyDivisor);
                    }
                }
            }
        );
        run.Feature(
            "Easier stash loyalty",
            options.StashLoyaltyReduction != 0,
            () =>
            {
                foreach (
                    var requirement in stashStages.SelectMany(stage => stage.Requirements ?? [])
                )
                {
                    if (requirement.LoyaltyLevel is { } level)
                    {
                        requirement.LoyaltyLevel = level - options.StashLoyaltyReduction;
                    }
                }
            }
        );

        run.Feature(
            "Start with a waist pouch",
            options.ProgressiveSecureContainers,
            StartWithWaistPouch
        );
        run.Feature(
            "No Beta container at Peacekeeper",
            options.ProgressiveSecureContainers,
            RemoveBetaFromPeacekeeper
        );
        run.Feature(
            "Cultist circle: no waist pouch reward",
            options.ProgressiveSecureContainers,
            CultistWaistPouch
        );
        run.Feature(
            "Secure container recipes",
            options.ProgressiveSecureContainers,
            () =>
                Db.AddRecipes(
                    hideout.Production,
                    state.Recipes.Recipes,
                    group => group == "containers",
                    templates,
                    run
                )
        );
        run.Feature(
            "Collector redone",
            options.CollectorRedone,
            () => CollectorRedone(options.CollectorStartLevel)
        );
        run.Feature(
            "Bigger secure containers",
            options.BiggerSecureContainers,
            () =>
                $"{Db.SetGrids(templates.Items, state.Items.Grids.SecureContainers, run, "Grids.SecureContainers")} containers"
        );
        run.Feature("Quest tweaks", options.QuestTweaks, () => QuestTweaks(run));
    }

    /// <summary>
    /// Every profile template starts at stash level 1 with the standard stash, whatever the edition.
    /// The StashSize bonus is replaced too, otherwise Unheard profiles keep their bigger stash.
    /// </summary>
    private string ProgressiveStash()
    {
        var sides = 0;
        foreach (
            var side in templates.Profiles.Values.SelectMany(profile =>
                new[] { profile.Bear, profile.Usec }
            )
        )
        {
            if (side?.Character is not { } character)
            {
                continue;
            }

            foreach (var area in character.Hideout?.Areas ?? [])
            {
                if (area.Type == HideoutAreas.Stash)
                {
                    area.Level = 1;
                }
            }

            foreach (var item in character.Inventory?.Items ?? [])
            {
                if (StartingStashes.Contains(item.Template))
                {
                    item.Template = ItemTpl.STASH_STANDARD_STASH_10X30;
                }
            }

            character.Bonuses ??= [];
            character.Bonuses.RemoveAll(bonus => bonus.Type == BonusType.StashSize);
            character.Bonuses.Add(
                new Bonus
                {
                    Id = new MongoId("64f5b9e5fa34f11b380756c0"),
                    TemplateId = ItemTpl.STASH_STANDARD_STASH_10X30,
                    Type = BonusType.StashSize,
                }
            );
            sides++;
        }

        return $"{sides} profile templates";
    }

    private string StartWithWaistPouch()
    {
        var changed = 0;
        foreach (
            var side in templates.Profiles.Values.SelectMany(profile =>
                new[] { profile.Bear, profile.Usec }
            )
        )
        {
            foreach (var item in side?.Character?.Inventory?.Items ?? [])
            {
                if (item.SlotId == "SecuredContainer")
                {
                    item.Template = ItemTpl.SECURE_WAIST_POUCH;
                    changed++;
                }
            }
        }

        return $"{changed} profile templates";
    }

    /// <summary>Sold out for good instead of removed: deleting assort entries breaks other code.</summary>
    private string RemoveBetaFromPeacekeeper()
    {
        var offers =
            traders[Traders.PEACEKEEPER]
                .Assort?.Items.Where(item => item.Template == ItemTpl.SECURE_CONTAINER_BETA)
                .ToList()
            ?? [];
        foreach (var offer in offers)
        {
            offer.Upd ??= new Upd();
            offer.Upd.UnlimitedCount = false;
            offer.Upd.StackObjectsCount = 0;
            offer.Upd.BuyRestrictionMax = 0;
        }

        return offers.Count == 0 ? "no Beta offer found" : $"{offers.Count} offers";
    }

    /// <summary>3.11 had a cultist circle reward that took a waist pouch; it was pointed at Kappa so the pouch can't be turned into it.</summary>
    private string CultistWaistPouch()
    {
        var changed = 0;
        foreach (var reward in hideoutConfig.CultistCircle.DirectRewards)
        {
            for (var i = 0; i < reward.RequiredItems.Count; i++)
            {
                if (reward.RequiredItems[i] == ItemTpl.SECURE_WAIST_POUCH)
                {
                    reward.RequiredItems[i] = ItemTpl.SECURE_CONTAINER_KAPPA;
                    changed++;
                }
            }
        }

        return changed == 0
            ? "no reward takes a waist pouch in this SPT version, nothing to do"
            : $"{changed} rewards";
    }

    /// <summary>Collector starts at a level with no quest prerequisites, and also asks for two [REDACTED] end-game items.</summary>
    private string CollectorRedone(int startLevel)
    {
        var collector = templates.Quests[CollectorQuest];
        var finish = collector.Conditions.AvailableForFinish ??= [];
        if (finish.All(condition => condition.Id != CollectorGammaCondition))
        {
            finish.Add(
                new QuestCondition
                {
                    Id = CollectorGammaCondition,
                    ConditionType = "HandoverItem",
                    DynamicLocale = false,
                    DogtagLevel = 0,
                    Index = finish.Count,
                    MaxDurability = 100,
                    MinDurability = 0,
                    ParentId = "",
                    GlobalQuestCounterId = "",
                    IsEncoded = false,
                    OnlyFoundInRaid = false,
                    Target = new ListOrT<string>([ItemTpl.SECURE_CONTAINER_GAMMA.ToString()], null),
                    Value = 2,
                    VisibilityConditions = [],
                }
            );
        }

        var removedPrerequisites = collector.Conditions.AvailableForStart?.Count ?? 0;
        collector.Conditions.AvailableForStart =
        [
            new QuestCondition
            {
                Id = CollectorLevelCondition,
                ConditionType = "Level",
                CompareMethod = ">=",
                DynamicLocale = false,
                GlobalQuestCounterId = "",
                Index = 0,
                ParentId = "",
                Value = startLevel,
                VisibilityConditions = [],
            },
        ];

        // English already reads "Hand over the storage device"; the Russian text needs the fix.
        if (locales.Global.TryGetValue("ru", out var russian))
        {
            russian.AddTransformer(texts =>
            {
                if (texts is not null)
                {
                    texts[CollectorGammaCondition.ToString()] = "Передать носитель";
                }

                return texts;
            });
        }

        return $"start at level {startLevel} (replaced {removedPrerequisites} start conditions), 2 Gamma to finish";
    }

    private string QuestTweaks(FeatureRunner run)
    {
        var quests = templates.Quests;
        var changed = 0;

        // Crisis: second start condition is the level requirement.
        if (
            quests
                .GetValueOrDefault(new MongoId("60e71c48c1bfa3050473b8e5"))
                ?.Conditions.AvailableForStart
                is { Count: > 1 } crisis
            && crisis[1].ConditionType == "Level"
        )
        {
            crisis[1].Value = 30;
            changed++;
        }
        else
        {
            run.Warn("Crisis: level start condition not where 3.11 expected it");
        }

        // Drip-Out (both factions, both parts): fewer items and kills.
        foreach (
            var quest in quests.Values.Where(quest => quest.QuestName?.Contains("Drip-Out") == true)
        )
        {
            foreach (var condition in quest.Conditions.AvailableForFinish ?? [])
            {
                condition.Value = condition.ConditionType switch
                {
                    "HandoverItem" => 10,
                    "CounterCreator" => 20,
                    _ => condition.Value,
                };
            }

            changed++;
        }

        // Circulate: first finish condition is the sell-to-trader counter.
        if (
            quests
                .GetValueOrDefault(new MongoId("6663149f1d3ec95634095e75"))
                ?.Conditions.AvailableForFinish is
            { Count: > 0 } circulate
        )
        {
            circulate[0].Value = 50;
            changed++;
        }
        else
        {
            run.Warn("Circulate: finish condition not found");
        }

        // Colleagues - Part 3: the Labs keycards no longer need to be found in raid.
        var colleagues =
            quests
                .GetValueOrDefault(new MongoId("5edac34d0bb72a50635c2bfa"))
                ?.Conditions.AvailableForFinish
            ?? [];
        foreach (
            var conditionId in new[] { "5f07025e27cec53d5d24fe25", "5f04935cde3b9e0ecf03d864" }
        )
        {
            if (
                colleagues.FirstOrDefault(condition => condition.Id == new MongoId(conditionId)) is
                { } condition
            )
            {
                condition.OnlyFoundInRaid = false;
                changed++;
            }
            else
            {
                run.Warn($"Colleagues - Part 3: condition {conditionId} not found");
            }
        }

        return $"{changed} quest edits";
    }
}
