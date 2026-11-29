using Softcore.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Softcore.Modules;

/// <summary>
/// The flea market: what can be bought ("pacifist" listings), what offers ask for (barter-only economy) and the
/// market rules. Runs after Economy, so it works on handbook-based flea prices.
/// </summary>
[Injectable]
public sealed class FleaModule(
    SoftcoreState state,
    TemplateTable templates,
    GlobalTable globals,
    RagfairConfig ragfairConfig,
    ItemHelper itemHelper
) : ISoftcoreModule
{
    public string Name => "Flea";

    public bool IsEnabled(SoftcoreConfig config) => config.Flea.Enabled;

    public void Apply(FeatureRunner run)
    {
        var options = state.Config.Flea;
        var data = state.Flea;
        var ragfair = globals.Configuration.RagFair;
        _handbook = templates
            .Handbook.Items.DistinctBy(item => item.Id)
            .ToDictionary(item => item.Id, item => item.Price ?? 0);

        if (options.Disabled)
        {
            run.Feature("Flea disabled (opens at level 99)", true, () => ragfair.MinUserLevel = 99);
            return;
        }

        run.Feature(
            "Opens at level",
            options.OpenAtLevel is not null,
            () => ragfair.MinUserLevel = options.OpenAtLevel!.Value
        );

        // Listings: everything outside the allowed handbook categories is blacklisted, then the allow-lists punch holes.
        // Items they open stay valid barter requests even if BSG keeps them off the flea.
        var opened = new HashSet<MongoId>();
        run.Feature("Pacifist listings", options.PacifistListings, () => PacifistListings(run));
        run.Feature(
            "Allow-listed items",
            options.AllowListedItems,
            () =>
                AllowOnFlea(
                    data.AllowListed,
                    options.AllowListedPriceMultiplier,
                    opened,
                    run,
                    "AllowListed"
                )
        );
        run.Feature(
            "Quest keys",
            options.QuestKeys,
            () =>
                AllowOnFlea(
                    data.QuestKeys,
                    options.QuestKeysPriceMultiplier,
                    opened,
                    run,
                    "QuestKeys"
                )
        );
        run.Feature(
            "Marked keys",
            options.MarkedKeys,
            () =>
                AllowOnFlea(
                    data.MarkedKeys,
                    options.MarkedKeysPriceMultiplier,
                    opened,
                    run,
                    "MarkedKeys"
                )
        );

        // Harden only BSG's own bans, after the allow-lists have opened their exceptions.
        run.Feature(
            "BSG blacklist hardening",
            options.BsgBlacklistHardening && state.BsgFleaBannedItems.Count > 0,
            () => HardenBsgBlacklist(opened)
        );

        // Barters: after the allow-lists, because items they make sellable become valid barter requests too.
        var barter = ragfairConfig.Dynamic.Barter;
        run.Feature("Barter-only economy", options.BarterOnly, () => BarterOnly(opened, run));
        run.Feature(
            "Barter tuning",
            options.BarterOnly,
            () =>
            {
                barter.ChancePercent = 100 - options.CashOfferPercent;
                barter.PriceRangeVariancePercent = options.BarterPriceVariancePercent;
                barter.ItemCountMax = options.BarterMaxItemCount;
                ragfairConfig.Dynamic.OfferItemCount["default"] = new MinMax<int>(
                    options.OfferItemCount.Min,
                    options.OfferItemCount.Max
                );
                ragfairConfig.Dynamic.NonStackableCount = new MinMax<int>(
                    options.NonStackableCount.Min,
                    options.NonStackableCount.Max
                );
            }
        );

        run.Feature(
            "Offer price multiplier",
            options.PriceMultiplier != 1,
            () =>
            {
                ragfairConfig.Dynamic.PriceRanges.Default.Min *= options.PriceMultiplier;
                ragfairConfig.Dynamic.PriceRanges.Default.Max *= options.PriceMultiplier;
            }
        );
        run.Feature(
            "Pristine offers only",
            options.PristineOnly,
            () =>
            {
                foreach (var condition in ragfairConfig.Dynamic.Condition.Values)
                {
                    condition.ConditionChance = 0;
                }
            }
        );
        run.Feature(
            "Found-in-raid only barters",
            options.FoundInRaidOnlyBarters,
            () => ragfair.IsOnlyFoundInRaidAllowed = true
        );
        run.Feature(
            "Player offers never sell",
            options.DisablePlayerSales,
            () =>
            {
                ragfairConfig.Sell.Chance.Base = 0;
                ragfairConfig.Sell.Chance.MaxSellChancePercent = 0;
            }
        );
    }

    private string PacifistListings(FeatureRunner run)
    {
        var allowedCategories = state
            .Flea.ListingCategories.Select(category => category.Id)
            .Where(MongoId.IsValidMongoId)
            .Select(id => new MongoId(id))
            .ToHashSet();
        if (allowedCategories.Count != state.Flea.ListingCategories.Count)
        {
            run.Warn("ListingCategories: entries that are not 24-character hex ids were ignored");
        }

        var blacklist = ragfairConfig.Dynamic.Blacklist.Custom;
        var banned = 0;
        foreach (var entry in templates.Handbook.Items)
        {
            var questItem =
                templates.Items.GetValueOrDefault(entry.Id)?.Properties?.QuestItem == true;
            if (!allowedCategories.Contains(entry.ParentId) || questItem)
            {
                banned += blacklist.Add(entry.Id) ? 1 : 0;
            }
        }

        return $"{banned} items blacklisted";
    }

    /// <summary>
    /// Uses only the vanilla snapshot. A mod-added item can change its flag after Softcore without inheriting a
    /// permanent custom ban from hardening; the pacifist filter and barter rules still apply independently.
    /// SPT's generated-offer validation resets the sellable flag when it meets a custom-banned item.
    /// </summary>
    private string HardenBsgBlacklist(HashSet<MongoId> opened)
    {
        var blacklist = ragfairConfig.Dynamic.Blacklist.Custom;
        var bsgBans = state.BsgFleaBannedItems;
        var added = bsgBans.Where(id => !opened.Contains(id)).Count(blacklist.Add);
        return $"{added} items added to the flea blacklist, {opened.Count(bsgBans.Contains)} opened by the allow-lists";
    }

    private string AllowOnFlea(
        IEnumerable<string> names,
        double priceMultiplier,
        HashSet<MongoId> opened,
        FeatureRunner run,
        string context
    )
    {
        var allowed = 0;
        foreach (var id in run.Items(names, context))
        {
            if (!templates.Items.TryGetValue(id, out var item) || item.Properties is null)
            {
                run.Warn($"{context}: {Refs.ItemName(id)} is not in the item database");
                continue;
            }

            MultiplyFleaPrice(id, priceMultiplier);
            item.Properties.CanSellOnRagfair = true;
            ragfairConfig.Dynamic.Blacklist.Custom.Remove(id);
            opened.Add(id);
            allowed++;
        }

        return $"{allowed} items";
    }

    /// <summary>
    /// Offers ask only for items of the allowed classes. Quest items and BSG-flea-banned items of those classes are
    /// never asked for, unless an allow-list above opened them; BarterRequestPrices then allows or blocks single items
    /// explicitly. BSG's list comes from SPT's vanilla items.json (BsgFleaBlacklist), so a mod that unlocks the flea
    /// doesn't turn bitcoins or secure containers into barter requests.
    /// 3.11 blocked items by setting their flea price to 0; 4.1 has a proper ItemTplBlacklist for that.
    /// </summary>
    private string BarterOnly(HashSet<MongoId> opened, FeatureRunner run)
    {
        var barter = ragfairConfig.Dynamic.Barter;
        var allowedClasses = run.Classes(state.Flea.BarterRequestClasses, "BarterRequestClasses");

        // Every class node in the database that isn't allowed, so classes added by future patches are blocked too.
        var blockedClasses = templates
            .Items.Values.Where(item => item.Type == "Node" && !allowedClasses.Contains(item.Id))
            .Select(item => item.Id)
            .ToHashSet();
        barter.ItemTypeBlacklist = blockedClasses;
        barter.MinRoubleCostToBecomeBarter = 100;

        var blockedItems = 0;
        foreach (var item in templates.Items.Values)
        {
            if (
                item.Type != "Item"
                || item.Parent == BaseClasses.MONEY
                || itemHelper.IsOfBaseclasses(item.Id, blockedClasses)
            )
            {
                continue;
            }

            if (
                item.Properties?.QuestItem == true
                || item.Properties?.CanSellOnRagfair != true
                || (state.FleaBannedItems.Contains(item.Id) && !opened.Contains(item.Id))
            )
            {
                blockedItems += barter.ItemTplBlacklist.Add(item.Id) ? 1 : 0;
            }
        }

        var explicitRules = 0;
        foreach (var entry in state.Flea.BarterRequestPrices)
        {
            if (run.Item(entry.Item, "BarterRequestPrices") is not { } id)
            {
                continue;
            }

            if (entry.Price <= 0)
            {
                barter.ItemTplBlacklist.Add(id);
            }
            else
            {
                barter.ItemTplBlacklist.Remove(id);
                SetFleaPrice(id, entry.Price);
            }

            explicitRules++;
        }

        return $"{blockedClasses.Count} classes and {blockedItems} items never requested, {explicitRules} explicit rules";
    }

    // Flea prices. SPT regenerates the flea price of every item with a handbook price after Softcore has run
    // (RagfairPriceService, startup priority 900000; Economy → "Flea prices from handbook" tunes it). A change then goes
    // in as the item's handbook multiplier, which that generation reads, and the item's entry in the price table is
    // removed: the 4.1.6 generation adds to an existing entry instead of replacing it (see EconomyModule). Relative
    // changes are exact. An absolute price (BarterRequestPrices) gets SPT's craft-ingredient markup on top, and
    // "never below trader price" can raise it. Without the generation, the price table is written directly.

    private Dictionary<MongoId, double> _handbook = [];

    /// <summary>True if SPT's flea price generation will price the item (it skips items without a handbook price).</summary>
    private bool Generated(MongoId id, out double handbookPrice)
    {
        handbookPrice = _handbook.GetValueOrDefault(id);
        return ragfairConfig.Dynamic.GenerateBaseFleaPrices.UseHandbookPrice && handbookPrice > 0;
    }

    private void MultiplyFleaPrice(MongoId id, double multiplier)
    {
        if (Generated(id, out _))
        {
            ragfairConfig.Dynamic.GenerateBaseFleaPrices.ItemTplMultiplierOverride[id] =
                HandbookMultiplier(id) * multiplier;
            templates.Prices.Remove(id);
        }
        else if (templates.Prices.TryGetValue(id, out var price))
        {
            templates.Prices[id] = Math.Round(price * multiplier);
        }
    }

    private void SetFleaPrice(MongoId id, double price)
    {
        if (Generated(id, out var handbookPrice))
        {
            ragfairConfig.Dynamic.GenerateBaseFleaPrices.ItemTplMultiplierOverride[id] =
                price / handbookPrice;
            templates.Prices.Remove(id);
        }
        else
        {
            templates.Prices[id] = price;
        }
    }

    /// <summary>The multiplier SPT's flea price generation applies to the item's handbook price.</summary>
    private double HandbookMultiplier(MongoId id)
    {
        var generation = ragfairConfig.Dynamic.GenerateBaseFleaPrices;
        if (generation.ItemTplMultiplierOverride.TryGetValue(id, out var own))
        {
            return own;
        }

        foreach (var (type, multiplier) in generation.ItemTypeMultiplierOverride)
        {
            if (itemHelper.IsOfBaseclass(id, type))
            {
                return multiplier;
            }
        }

        return generation.PriceMultiplier;
    }
}
