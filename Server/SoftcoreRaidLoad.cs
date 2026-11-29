using Softcore.Core;
using Softcore.Modules;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;

namespace Softcore;

/// <summary>
/// Softcore's last pass: trains, extract requirements and timers, then the startup summary. It runs after map mods
/// have edited their extracts, including FumsCustoms (PostLoad + 101) and EnableLabyrinth (1090000), and before
/// MapVariants takes its snapshot (1500000). Raid lengths are set earlier by SoftcoreRaidTimeLoad.
/// </summary>
[Injectable(TypePriority = OnLoadOrder.PostLoad + 200000)]
public sealed class SoftcoreRaidLoad(
    ISptLogger<SoftcoreMod> logger,
    SoftcoreFiles files,
    SoftcoreState state,
    RaidModule raid
) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!state.Config.General.Enabled)
        {
            return Task.CompletedTask;
        }

        var run = new FeatureRunner(logger, state.Config.General.Debug) { Module = raid.Name };
        if (raid.IsEnabled(state.Config))
        {
            raid.Apply(run);
        }
        else
        {
            run.Feature("(whole section)", false, () => { });
        }

        state.Results = [.. state.Results, .. run.Results];
        Summarize();
        return Task.CompletedTask;
    }

    private void Summarize()
    {
        state.AppliedAt = DateTimeOffset.Now;
        var applied = state.Results.Count(result =>
            result.Status is FeatureStatus.Applied or FeatureStatus.Warning
        );
        var warned = state.Results.Count(result => result.Status == FeatureStatus.Warning);
        var failed = state.Results.Count(result => result.Status == FeatureStatus.Failed);
        var summary =
            $"[Softcore] {ModInfo.Version}: {applied} features applied, {warned} with warnings, {failed} failed (files from {files.Root}). Details: /softcore";
        if (failed > 0 || warned > 0 || state.LoadWarnings.Count > 0)
        {
            logger.Warning(summary);
        }
        else
        {
            logger.Success(summary);
        }
    }
}
