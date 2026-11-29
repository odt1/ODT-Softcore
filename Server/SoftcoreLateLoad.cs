using Softcore.Core;
using Softcore.Modules;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Utils.Cloners;

namespace Softcore;

/// <summary>
/// Runs after ordinary PostLoad content mods: recipes they added after the main pass (HideoutBackport's pending
/// crafts at 999999, CratesInAirdrop at PostLoad + 1) and the absolute Miscellaneous edits, without repeating the
/// early price, skill or stack multipliers. Mods that deliberately load later than this priority can still override
/// the results.
/// </summary>
[Injectable(TypePriority = OnLoadOrder.PostLoad + 100)]
public sealed class SoftcoreLateLoad(
    ISptLogger<SoftcoreMod> logger,
    SoftcoreFiles files,
    SoftcoreState state,
    ICloner cloner,
    CraftingModule crafting,
    HideoutModule hideoutModule,
    MiscellaneousModule miscellaneous
) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        // Like VanillaRecipes, also when Softcore is off, so the craft editor lists these recipes.
        state.LateRecipes = crafting.FindLateRecipes(cloner);
        if (!state.Config.General.Enabled)
        {
            return Task.CompletedTask;
        }

        var run = new FeatureRunner(logger, state.Config.General.Debug);
        if (crafting.IsEnabled(state.Config))
        {
            run.Module = crafting.Name;
            crafting.ApplyLate(run, hideoutModule);
        }

        if (miscellaneous.IsEnabled(state.Config))
        {
            run.Module = miscellaneous.Name;
            miscellaneous.ApplyLate(run);
        }

        state.Results = [.. state.Results, .. run.Results];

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

        return Task.CompletedTask;
    }
}
