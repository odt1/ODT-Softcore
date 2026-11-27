using Softcore.Core;
using Softcore.Modules;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;

namespace Softcore;

/// <summary>
/// Absolute Miscellaneous edits run after ordinary PostLoad content mods, without repeating the early price, skill
/// or stack multipliers. Mods that deliberately load later than this priority can still override the results.
/// </summary>
[Injectable(TypePriority = OnLoadOrder.PostLoad + 100)]
public sealed class SoftcoreLateLoad(
    ISptLogger<SoftcoreMod> logger,
    SoftcoreFiles files,
    SoftcoreState state,
    MiscellaneousModule miscellaneous
) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!state.Config.General.Enabled)
        {
            return Task.CompletedTask;
        }

        if (miscellaneous.IsEnabled(state.Config))
        {
            var run = new FeatureRunner(logger, state.Config.General.Debug)
            {
                Module = miscellaneous.Name,
            };
            miscellaneous.ApplyLate(run);
            state.Results = [.. state.Results, .. run.Results];
        }

        state.AppliedAt = DateTimeOffset.Now;
        var applied = state.Results.Count(result =>
            result.Status is FeatureStatus.Applied or FeatureStatus.Warning
        );
        var warned = state.Results.Count(result => result.Status == FeatureStatus.Warning);
        var failed = state.Results.Count(result => result.Status == FeatureStatus.Failed);
        var source = files.IsDevLink ? $" (files from {files.Root})" : "";
        var summary =
            $"[Softcore] {ModInfo.Version}: {applied} features applied, {warned} with warnings, {failed} failed{source}. Details: /softcore";
        if (failed > 0 || warned > 0 || state.LoadWarnings.Count > 0)
        {
            logger.Warning(summary);
        }
        else
        {
            logger.Success(summary);
        }

        return Task.CompletedTask;
    }
}
