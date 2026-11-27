using Softcore.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Softcore.Modules;

/// <summary>Prapor and Therapist insurance with different purposes, plus longer storage of returned items.</summary>
[Injectable]
public sealed class InsuranceModule(
    SoftcoreState state,
    TradersTable traders,
    InsuranceConfig insuranceConfig
) : ISoftcoreModule
{
    public string Name => "Insurance";

    public bool IsEnabled(SoftcoreConfig config) => config.Insurance.Enabled;

    public void Apply(FeatureRunner run)
    {
        var options = state.Config.Insurance;
        run.Feature(
            "Prapor",
            options.Prapor.Enabled,
            () => TraderInsurance(Traders.PRAPOR, options.Prapor)
        );
        run.Feature(
            "Therapist",
            options.Therapist.Enabled,
            () => TraderInsurance(Traders.THERAPIST, options.Therapist)
        );
        run.Feature(
            "Return checks, storage time, attachments",
            true,
            () =>
            {
                insuranceConfig.RunIntervalSeconds = options.RunIntervalSeconds;
                insuranceConfig.StorageTimeOverrideSeconds = options.StorageDays * 24 * 60 * 60;
                insuranceConfig.ChanceNoAttachmentsTakenPercent = options.AttachmentsKeptPercent;
            }
        );
    }

    private void TraderInsurance(MongoId traderId, TraderInsuranceOptions options)
    {
        var trader = traders[traderId];
        var insurance =
            trader.Base.Insurance
            ?? throw new InvalidOperationException(
                $"{Refs.TraderName(traderId)} has no insurance data"
            );
        insurance.MinReturnHour = options.ReturnHoursMin;
        insurance.MaxReturnHour = options.ReturnHoursMax;
        insuranceConfig.ReturnChancePercent[traderId] = options.ReturnChancePercent;
        foreach (var level in trader.Base.LoyaltyLevels ?? [])
        {
            level.InsurancePriceCoefficient = options.CostPercent;
        }
    }
}
