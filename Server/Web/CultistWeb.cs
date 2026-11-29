using Softcore.Core;
using Softcore.Modules;
using Softcore.Web.Editing;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;

namespace Softcore.Web;

/// <summary>Something the cultist editor points out about a recipe; Warning = the circle won't do what it says.</summary>
public sealed record CultistNote(bool Warning, string Text);

/// <summary>Read-only helpers for /softcore/cultist: the direct rewards as found and running, previews, profile claims.</summary>
[Injectable(InjectionType.Singleton)]
public sealed class CultistWeb(
    SoftcoreState state,
    SoftcoreWeb web,
    HideoutConfig hideoutConfig,
    TemplateTable templates,
    ItemHelper itemHelper,
    PresetHelper presets,
    SaveServer saves,
    HashUtil hashUtil
)
{
    /// <summary>Direct rewards as Softcore found them at startup, before its own changes.</summary>
    public IReadOnlyList<DirectRewardSettings> Found => state.VanillaCultistRewards;

    /// <summary>Direct rewards as the running server has them (Softcore's changes and speed included).</summary>
    public IReadOnlyList<DirectRewardSettings> Live => hideoutConfig.CultistCircle.DirectRewards;

    /// <summary>What a version of cultist.jsonc does to the recipes as found, exactly as the server would apply it.</summary>
    public List<CultistRow> Plan(CultistData data) =>
        CultistRecipes.Plan(Found, data, templates.Items);

    /// <summary>The running server's record with the same sacrifice and reward.</summary>
    public DirectRewardSettings? Running(DirectRewardSettings? recipe) =>
        recipe is null
            ? null
            : Live.FirstOrDefault(live =>
                CultistRecipes.Same(live.RequiredItems, recipe.RequiredItems)
                && CultistRecipes.Same(live.Reward, recipe.Reward)
            );

    /// <summary>The key SPT stores a claimed one-time reward under (CircleOfCultistService.CreateSacrificeCacheKey).</summary>
    public string SacrificeKey(IEnumerable<MongoId> sacrifice) =>
        hashUtil.GenerateHashForData(
            HashingAlgorithm.MD5,
            string.Join(",", sacrifice.OrderBy(item => item.ToString()))
        );

    /// <summary>
    /// Sacrifice keys of one-time rewards that profiles have already received, with the profile names. SPT then offers
    /// those profiles only the repeatable rewards of that sacrifice.
    /// </summary>
    public Dictionary<string, List<string>> Claimed()
    {
        var claimed = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        try
        {
            foreach (var profile in saves.GetProfiles().Values.ToList())
            {
                var name =
                    profile.ProfileInfo?.Username
                    ?? profile.ProfileInfo?.ProfileId?.ToString()
                    ?? "?";
                foreach (var key in profile.SptData?.CultistRewards?.Keys.ToList() ?? [])
                {
                    if (!claimed.TryGetValue(key, out var names))
                    {
                        claimed[key] = names = [];
                    }

                    names.Add(name);
                }
            }
        }
        catch (InvalidOperationException)
        {
            // A profile changed while it was being read; show what was read.
        }

        return claimed;
    }

    /// <summary>"Name ×2 + Name".</summary>
    public string Names(IEnumerable<MongoId>? items) =>
        CultistDiff.Items(items?.Select(item => Refs.ItemName(item)), web);

    /// <summary>Hideout → Cultist circle speed as the server applies it (rounded up).</summary>
    public static int WithSpeed(int seconds, double speed) =>
        speed == 1 ? seconds : (int)Math.Ceiling(seconds / speed);

    /// <summary>What SPT will do with a recipe that the recipe itself doesn't show.</summary>
    public IEnumerable<CultistNote> Notes(DirectRewardSettings recipe)
    {
        foreach (var item in recipe.RequiredItems.Distinct())
        {
            if (
                templates.Items.GetValueOrDefault(item)?.Properties is { } properties
                && (
                    properties.Slots?.Any() == true
                    || properties.Grids?.Any() == true
                    || properties.Cartridges?.Any() == true
                    || properties.StackSlots?.Any() == true
                    || properties.Chambers?.Any() == true
                )
            )
            {
                yield return new CultistNote(
                    false,
                    $"{web.ItemNameOf(item)} can hold or carry other items. Whatever is in or on it is sacrificed with it and counts as part of the sacrifice, so this recipe matches only when it's empty or bare."
                );
            }
        }

        foreach (var item in recipe.Reward.Distinct())
        {
            var preset =
                itemHelper.IsOfBaseclass(item, BaseClasses.WEAPON)
                || itemHelper.ArmorItemHasRemovableOrSoftInsertSlots(item);
            if (preset && presets.GetDefaultPreset(item) is null)
            {
                yield return new CultistNote(
                    true,
                    $"SPT gives weapons and armor as their default preset, and {web.ItemNameOf(item)} has none, so SPT skips this reward."
                );
            }
        }

        if (Cells() is { } grid)
        {
            if (Size(recipe.RequiredItems) > grid)
            {
                yield return new CultistNote(
                    true,
                    $"The sacrifice takes {Size(recipe.RequiredItems)} cells; the circle has {grid}."
                );
            }

            if (Size(recipe.Reward) > grid)
            {
                yield return new CultistNote(
                    true,
                    $"The rewards take at least {Size(recipe.Reward)} cells; the circle has {grid}. SPT drops rewards until the rest fit."
                );
            }
        }
    }

    private int? Cells() =>
        templates
            .Items.GetValueOrDefault(ItemTpl.HIDEOUTAREACONTAINER_CIRCLEOFCULTISTS_STASH_1)
            ?.Properties?.Grids?.FirstOrDefault()
            ?.Properties
            is { CellsH: { } width, CellsV: { } height }
            ? width * height
            : null;

    /// <summary>Base size of the items, without attachments a preset adds.</summary>
    private int Size(IEnumerable<MongoId> items) =>
        items.Sum(item =>
            templates.Items.GetValueOrDefault(item)?.Properties is { } properties
                ? (properties.Width ?? 1) * (properties.Height ?? 1)
                : 1
        );
}
