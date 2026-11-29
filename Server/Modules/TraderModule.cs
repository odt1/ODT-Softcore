using Softcore.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Softcore.Modules;

/// <summary>Trader sell prices, buy categories, Fence, barter costs, Skier in euros and buy limits.</summary>
[Injectable]
public sealed class TraderModule(
    SoftcoreState state,
    TemplateTable templates,
    TradersTable traders,
    TraderConfig traderConfig
) : ISoftcoreModule
{
    /// <summary>Vanilla traders. Buy limits only change for these, so custom traders from other mods stay as their authors made them.</summary>
    private static readonly MongoId[] VanillaTraders =
    [
        Traders.PRAPOR,
        Traders.THERAPIST,
        Traders.FENCE,
        Traders.SKIER,
        Traders.PEACEKEEPER,
        Traders.MECHANIC,
        Traders.RAGMAN,
        Traders.JAEGER,
        Traders.REF,
    ];

    public string Name => "Traders";

    public bool IsEnabled(SoftcoreConfig config) => config.Traders.Enabled;

    public void Apply(FeatureRunner run)
    {
        var options = state.Config.Traders;
        run.Feature("Better sell prices", options.BetterSellPrices, () => SellPrices(run));
        run.Feature(
            "Alternative buy categories",
            options.AlternativeBuyCategories,
            () => BuyCategories(run)
        );
        run.Feature(
            "Pacifist Fence",
            options.PacifistFence,
            () => PacifistFence(options.FenceOfferCount, run)
        );
        run.Feature("Fair case barters", options.FairCaseBarters, () => Barters(run));
        run.Feature("Skier uses euros", options.SkierUsesEuros, SkierUsesEuros);
        run.Feature(
            "Buy limits",
            options.BuyLimitMultiplier != 1,
            () => BuyLimits(options.BuyLimitMultiplier)
        );
    }

    private string SellPrices(FeatureRunner run)
    {
        var prices = state.Traders.SellPrices;
        var changed = 0;
        foreach (var (name, bonus) in prices.TraderBonus)
        {
            if (
                run.Trader(name, "SellPrices") is not { } id
                || !traders.TryGetValue(id, out var trader)
            )
            {
                continue;
            }

            var coefficient = prices.BaseCoefficient;
            foreach (var level in trader.Base.LoyaltyLevels ?? [])
            {
                level.BuyPriceCoefficient = coefficient + bonus;
                coefficient -= prices.StepPerLevel;
            }

            changed++;
        }

        return $"{changed} traders";
    }

    private string BuyCategories(FeatureRunner run)
    {
        foreach (var change in state.Traders.BuyCategories)
        {
            if (
                run.Trader(change.Trader, "BuyCategories") is not { } id
                || traders.GetValueOrDefault(id)?.Base.ItemsBuy?.Category is not { } categories
            )
            {
                continue;
            }

            categories.UnionWith(run.Classes(change.Add, $"BuyCategories {change.Trader}"));
            categories.ExceptWith(run.Classes(change.Remove, $"BuyCategories {change.Trader}"));
        }

        return $"{state.Traders.BuyCategories.Count} traders";
    }

    /// <summary>
    /// Fence sells only the allowed classes, no weapon or equipment presets. Fence's generator checks the
    /// item-type limits, the blacklist (items and classes) and quest items.
    /// </summary>
    private string PacifistFence(int offerCount, FeatureRunner run)
    {
        var fence = traderConfig.Fence;
        var allowed = run.Classes(state.Traders.FenceAllowedClasses, "FenceAllowedClasses");

        // Only classes that items actually have as parent; 3.11 found that class nodes in itemTypeLimits break Fence.
        var itemClasses = templates
            .Items.Values.Where(item => item.Type == "Item")
            .Select(item => item.Parent)
            .ToHashSet();

        // 3.11 workaround: MedicalSupplies in itemTypeLimits or preventDuplicateOffersOfCategory broke Fence. Not re-tested on 4.1.
        fence.ItemTypeLimits = itemClasses
            .Where(id => id != BaseClasses.MEDICAL_SUPPLIES)
            .ToDictionary(id => id, _ => offerCount);
        fence.PreventDuplicateOffersOfCategory = allowed
            .Where(id => id != BaseClasses.MEDICAL_SUPPLIES)
            .ToHashSet();

        var questItems = templates
            .Items.Values.Where(item => item.Properties?.QuestItem == true)
            .Select(item => item.Id);
        fence.Blacklist.UnionWith(questItems);
        fence.Blacklist.UnionWith(state.FleaBannedItems);
        fence.Blacklist.UnionWith(itemClasses.Where(id => !allowed.Contains(id)));
        fence.Blacklist.UnionWith(
            run.Items(state.Traders.FenceExtraBlacklist, "FenceExtraBlacklist")
        );

        fence.AssortSize = offerCount;
        fence.EquipmentPresetMinMax = new MinMax<int>(0, 0);
        fence.WeaponPresetMinMax = new MinMax<int>(0, 0);
        fence.ItemPriceMult = 1;
        fence.DiscountOptions.AssortSize = offerCount * 2;
        fence.DiscountOptions.ItemPriceMult = 0.82;
        fence.DiscountOptions.WeaponPresetMinMax = new MinMax<int>(0, 0);
        fence.DiscountOptions.EquipmentPresetMinMax = new MinMax<int>(0, 0);

        return $"{allowed.Count} classes allowed, {fence.Blacklist.Count} blacklist entries";
    }

    private string Barters(FeatureRunner run)
    {
        var changedSchemes = 0;
        foreach (var change in state.Traders.Barters)
        {
            var context = $"Barters {change.Trader} {change.Item}";
            var divisor = change.DivideBy ?? 1;
            if (
                change.SetCount is { } fixedCount
                    ? !double.IsFinite(fixedCount) || fixedCount < 0
                    : !double.IsFinite(divisor) || divisor <= 0 || !double.IsFinite(change.Add ?? 0)
            )
            {
                run.Warn($"{context}: invalid count/divisor/addition; barter change skipped");
                continue;
            }
            if (
                run.Trader(change.Trader, context) is not { } traderId
                || run.Item(change.Item, context) is not { } itemId
                || run.Item(change.IfRequires, context) is not { } requiredId
            )
            {
                continue;
            }

            if (traders.GetValueOrDefault(traderId)?.Assort is not { } assort)
            {
                run.Warn($"{context}: trader has no assort");
                continue;
            }

            var matched = 0;
            foreach (var offer in assort.Items.Where(item => item.Template == itemId))
            {
                if (
                    !assort.BarterScheme.TryGetValue(offer.Id, out var schemes)
                    || schemes.Count == 0
                )
                {
                    continue;
                }

                if (
                    !schemes.Any(scheme =>
                        scheme.Any(requirement => requirement.Template == requiredId)
                    )
                )
                {
                    continue;
                }

                var counts = schemes[0]
                    .Select(requirement =>
                        change.SetCount
                        ?? Math.Round((requirement.Count ?? 0) / divisor) + (change.Add ?? 0)
                    )
                    .ToArray();
                if (counts.Any(count => !double.IsFinite(count) || count < 0))
                {
                    run.Warn($"{context}: arithmetic produced an invalid count; offer unchanged");
                    continue;
                }
                for (var index = 0; index < counts.Length; index++)
                {
                    schemes[0][index].Count = counts[index];
                }

                matched++;
            }

            if (matched == 0)
            {
                run.Warn($"{context}: no barter for {change.Item} asks for {change.IfRequires}");
            }

            changedSchemes += matched;
        }

        return $"{changedSchemes} barters changed";
    }

    /// <summary>Skier's currency, loyalty thresholds, rouble barters and quest rouble rewards move to euros at the handbook euro price.</summary>
    private string SkierUsesEuros()
    {
        var skier = traders[Traders.SKIER];
        var euroPrice =
            SkierProfileCurrency.EuroPrice(templates)
            ?? throw new InvalidOperationException("Euro has no valid handbook price");
        var thresholds = (skier.Base.LoyaltyLevels ?? [])
            .Select(level =>
                (
                    Level: level,
                    Minimum: checked((long)Math.Round((level.MinSalesSum ?? 0) / euroPrice))
                )
            )
            .ToArray();

        skier.Base.Currency = CurrencyType.EUR;
        skier.Base.BalanceEuro = 700000;
        foreach (var (level, minimum) in thresholds)
        {
            level.MinSalesSum = minimum;
        }

        // Skier's euro offer stays priced in roubles, otherwise he would sell euros for euros.
        var euroOfferId = skier
            .Assort?.Items.FirstOrDefault(item => item.Template == ItemTpl.MONEY_EUROS)
            ?.Id;
        var barters = 0;
        foreach (var (offerId, schemes) in skier.Assort?.BarterScheme ?? [])
        {
            var price = schemes.FirstOrDefault()?.FirstOrDefault();
            if (offerId == euroOfferId || price?.Template != ItemTpl.MONEY_ROUBLES)
            {
                continue;
            }

            price.Count = Math.Round((price.Count ?? 0) / euroPrice * 100) / 100;
            price.Template = ItemTpl.MONEY_EUROS;
            barters++;
        }

        var rewards = 0;
        foreach (
            var quest in templates.Quests.Values.Where(quest => quest.TraderId == Traders.SKIER)
        )
        {
            foreach (var reward in quest.Rewards?.GetValueOrDefault("Success") ?? [])
            {
                foreach (var item in reward.Items ?? [])
                {
                    if (
                        item.Template != ItemTpl.MONEY_ROUBLES
                        || item.Upd?.StackObjectsCount is not { } count
                    )
                    {
                        continue;
                    }

                    item.Template = ItemTpl.MONEY_EUROS;
                    item.Upd.StackObjectsCount = Math.Ceiling(count / euroPrice);
                    if (reward.Value is { } value)
                    {
                        reward.Value = Math.Ceiling(value / euroPrice);
                    }

                    rewards++;
                }
            }
        }

        return $"euro = {euroPrice} RUB, {barters} barters, {rewards} quest rewards";
    }

    private string BuyLimits(double multiplier)
    {
        if (!double.IsFinite(multiplier) || multiplier < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(multiplier),
                "Buy limit multiplier must be finite and nonnegative."
            );
        }
        var changed = 0;
        foreach (var traderId in VanillaTraders)
        {
            foreach (var item in traders.GetValueOrDefault(traderId)?.Assort?.Items ?? [])
            {
                if (item.Upd?.BuyRestrictionMax is { } max and > 0)
                {
                    item.Upd.BuyRestrictionMax = (int)
                        Math.Min(
                            int.MaxValue,
                            Math.Round(max * multiplier, MidpointRounding.AwayFromZero)
                        );
                    changed++;
                }
            }
        }

        return $"{changed} offers";
    }
}
