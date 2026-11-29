using System.Text.Json;
using Softcore.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Softcore.Modules;

/// <summary>Keeps the saved PMC sales total in the currency Skier uses on this server run.</summary>
[Injectable(InjectionType.Singleton, TypePriority = OnLoadOrder.Routers)]
public sealed class SkierProfileCurrency(
    TemplateTable templates,
    TradersTable traders,
    GlobalTable globals
) : SaveLoadRouter
{
    internal const string CurrencyKey = "odtSoftcoreSkierSalesCurrency";
    private (TraderBase Trader, CurrencyType Currency, double EuroPrice)? _mode;

    internal static double? EuroPrice(TemplateTable templates) =>
        templates.Handbook.Items.FirstOrDefault(item => item.Id == ItemTpl.MONEY_EUROS)?.Price
            is > 0
                and var price
        && double.IsFinite(price)
            ? price
            : null;

    internal string Initialize(bool useEuros, IEnumerable<SptProfile> profiles, FeatureRunner run)
    {
        // SPT has already loaded the startup profiles. Don't process them in HandleLoadInternal until
        // Softcore has applied its settings and the trader and handbook are in their running state.
        var trader = traders.GetValueOrDefault(Traders.SKIER)?.Base;
        if (trader?.Currency != (useEuros ? CurrencyType.EUR : CurrencyType.RUB))
        {
            return "Skier currency not managed by Softcore; sales totals unchanged";
        }

        if (EuroPrice(templates) is not { } euroPrice)
        {
            run.Warn("Skier sales totals unchanged: no valid handbook euro price");
            return "no currency conversion";
        }

        var currency = trader.Currency.Value;
        _mode = (trader, currency, euroPrice);
        var changed = profiles.Count(Reconcile);
        return $"{changed} profile sales totals converted to {currency}";
    }

    protected override IEnumerable<HandledRoute> GetHandledRoutes() =>
        [new HandledRoute("odt-softcore-skier-currency", false)];

    protected override SptProfile HandleLoadInternal(SptProfile profile)
    {
        Reconcile(profile);
        return profile;
    }

    private bool Reconcile(SptProfile profile)
    {
        var pmc = profile.CharacterData?.PmcData;
        if (
            _mode is not { } mode
            || profile.ProfileInfo?.InvalidOrUnloadableProfile == true
            || pmc?.TradersInfo?.GetValueOrDefault(Traders.SKIER)
                is not { SalesSum: { } total } skier
            || !double.IsFinite(total)
        )
        {
            return false;
        }

        // Vanilla and new/wiped profiles have no marker and start in RUB. For older Softcore saves
        // already denominated in EUR, the README explains how to declare that before the first run.
        var data = profile.ExtensionData ??= [];
        var from = data.TryGetValue(CurrencyKey, out var stored)
            ? stored switch
            {
                string currency => currency,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => null,
            }
            : nameof(CurrencyType.RUB);
        var to = mode.Currency.ToString();
        if (from == to || from is not (nameof(CurrencyType.RUB) or nameof(CurrencyType.EUR)))
        {
            return false;
        }

        var converted =
            mode.Currency == CurrencyType.EUR ? total / mode.EuroPrice : total * mode.EuroPrice;
        if (!double.IsFinite(converted))
        {
            return false;
        }

        skier.SalesSum = converted;
        data[CurrencyKey] = to;
        if (pmc.Info is { } info && mode.Trader.LoyaltyLevels is { } levels)
        {
            // Match TraderHelper.LevelUp without changing the PMC level or rounding the saved standing.
            var level = (new PmcData { Info = info with { } }).CalculateLevel(
                globals.Configuration.Exp.Level.ExperienceTable
            );
            var standing = Math.Round(skier.Standing * 100 ?? 0, 2) / 100;
            var eligible = levels.Count(requirement =>
                requirement.MinLevel <= level
                && requirement.MinSalesSum <= converted
                && requirement.MinStanding <= standing
            );
            skier.LoyaltyLevel = Math.Clamp(eligible, 1, 4);
        }

        return true;
    }
}
