using Softcore.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Softcore.Modules;

/// <summary>
/// Prices. Runs first: SPT builds its handbook price cache on the first lookup and never rebuilds it, so every
/// handbook edit has to land before any other module (or SPT) asks for a price.
/// </summary>
[Injectable]
public sealed class EconomyModule(
    SoftcoreState state,
    TemplateTable templates,
    RagfairConfig ragfairConfig
) : ISoftcoreModule
{
    public string Name => "Economy";

    public bool IsEnabled(SoftcoreConfig config) => config.Economy.Enabled;

    public void Apply(FeatureRunner run)
    {
        var options = state.Config.Economy;
        var handbook = templates
            .Handbook.Items.DistinctBy(item => item.Id)
            .ToDictionary(item => item.Id);

        run.Feature(
            "Handbook price fixes",
            options.HandbookPriceFixes,
            () => SetHandbookPrices(handbook, run)
        );
        run.Feature(
            "Bitcoin price",
            options.BitcoinPrice is not null,
            () => SetPrice(handbook, ItemTpl.BARTER_PHYSICAL_BITCOIN, options.BitcoinPrice!.Value)
        );
        run.Feature(
            "Ammo box prices from contents",
            options.AmmoBoxPricesFromContents,
            () => AmmoBoxPrices(handbook)
        );
        run.Feature(
            "Flea prices from handbook",
            options.FleaPricesFromHandbook,
            () => FleaPricesFromHandbook(options, handbook)
        );
    }

    private string SetHandbookPrices(Dictionary<MongoId, HandbookItem> handbook, FeatureRunner run)
    {
        var changed = 0;
        foreach (var entry in state.Prices.HandbookPrices)
        {
            if (run.Item(entry.Item, "HandbookPrices") is not { } id)
            {
                continue;
            }

            if (!handbook.TryGetValue(id, out var item))
            {
                run.Warn($"HandbookPrices: {entry.Item} is not in the handbook");
                continue;
            }

            item.Price = entry.Price;
            changed++;
        }

        return $"{changed} prices set";
    }

    private static void SetPrice(
        Dictionary<MongoId, HandbookItem> handbook,
        MongoId id,
        double price
    )
    {
        if (!handbook.TryGetValue(id, out var item))
        {
            throw new InvalidOperationException($"{Refs.ItemName(id)} is not in the handbook");
        }

        item.Price = price;
    }

    /// <summary>
    /// Vanilla handbook prices ammo boxes at a flat value; this makes them worth the rounds they hold.
    /// 3.11 did this inside the scav case option, as a side effect; it changes every price derived from the handbook.
    /// </summary>
    private string AmmoBoxPrices(Dictionary<MongoId, HandbookItem> handbook)
    {
        var changed = 0;
        foreach (
            var box in templates.Items.Values.Where(item => item.Parent == BaseClasses.AMMO_BOX)
        )
        {
            var slot = box.Properties?.StackSlots?.FirstOrDefault();
            var ammo = slot?.Properties?.Filters?.FirstOrDefault()?.Filter?.FirstOrDefault();
            if (slot?.MaxCount is not { } count || ammo is not { } ammoId)
            {
                continue;
            }

            if (
                handbook.TryGetValue(box.Id, out var boxEntry)
                && handbook.TryGetValue(ammoId, out var ammoEntry)
                && ammoEntry.Price is { } roundPrice
            )
            {
                boxEntry.Price = Math.Round(roundPrice * count);
                changed++;
            }
        }

        return $"{changed} ammo boxes";
    }

    /// <summary>
    /// Flea base prices from the handbook, through SPT's own generation (RagfairPriceService, startup priority 900000):
    /// handbook × multiplier, plus a markup for craft ingredients, never below the best trader price. It runs after
    /// every mod, so it sees the handbook edits above and items other mods add later. 3.x priced the flea from the
    /// live-market dump in prices.json; SPT 4.x does this by default, and the settings left empty keep its values.
    /// SPT 4.1.6 bug: the generation writes with DictionaryExtensions.AddOrUpdate, which adds to an existing value
    /// instead of replacing it, so every item in prices.json would end up at dump price + generated price. Removing
    /// those entries first leaves the generated price alone. SPT's fixed rouble prices (itemPriceOverrideRouble) would be
    /// summed the same way; PostDbLoadService wrote them into the price table at 200000, before Softcore, so clearing
    /// the table removes them for items with a handbook price. They are dropped from the config list as well, so the
    /// config matches what is served; SPT meant the generation to replace them anyway.
    /// </summary>
    private string FleaPricesFromHandbook(EconomyOptions options, Dictionary<MongoId, HandbookItem> handbook)
    {
        bool Priced(MongoId id) => handbook.GetValueOrDefault(id)?.Price is > 0;
        var cleared = templates.Prices.Keys.Where(Priced).ToList();
        foreach (var id in cleared)
        {
            templates.Prices.Remove(id);
        }

        var overrides = ragfairConfig.Dynamic.ItemPriceOverrideRouble;
        foreach (var id in overrides.Keys.Where(Priced).ToList())
        {
            overrides.Remove(id);
        }

        var generation = ragfairConfig.Dynamic.GenerateBaseFleaPrices;
        generation.UseHandbookPrice = true;
        generation.PreventPriceBeingBelowTraderBuyPrice = options.NeverBelowTraderPrice;
        if (options.FleaBaseMultiplier is { } multiplier)
        {
            generation.PriceMultiplier = multiplier;
        }

        if (options.CraftIngredientMarkup is { } markup)
        {
            generation.UseHideoutCraftMultiplier = markup > 0;
            generation.HideoutCraftMultiplier = markup;
        }

        var craftMarkup = generation.UseHideoutCraftMultiplier ? generation.HideoutCraftMultiplier : 0;
        var floor = generation.PreventPriceBeingBelowTraderBuyPrice ? "on" : "off";
        return $"handbook × {generation.PriceMultiplier}, craft ingredients +{craftMarkup}, never below trader price {floor}, {generation.ItemTplMultiplierOverride.Count} item and {generation.ItemTypeMultiplierOverride.Count} class exceptions, {cleared.Count} live-dump prices cleared";
    }
}
