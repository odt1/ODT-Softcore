using Softcore.Core;
using Softcore.Modules;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;

namespace Softcore;

/// <summary>
/// Stretches raid lengths after FumsCustoms replaces Customs (PostLoad + 101), but before Bot Placement System
/// builds its initial spawn schedules (PostLoad + 69420 in BPS 2.1.0). Train schedules and exits are edited later.
/// </summary>
[Injectable(TypePriority = OnLoadOrder.PostLoad + 69000)]
public sealed class SoftcoreRaidTimeLoad(
    ISptLogger<SoftcoreMod> logger,
    SoftcoreState state,
    RaidModule raid
) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!state.Config.General.Enabled || !raid.IsEnabled(state.Config))
        {
            return Task.CompletedTask;
        }

        var run = new FeatureRunner(logger, state.Config.General.Debug) { Module = raid.Name };
        raid.ApplyRaidTime(run);
        state.Results = [.. state.Results, .. run.Results];
        return Task.CompletedTask;
    }
}
