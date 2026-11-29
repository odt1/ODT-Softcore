using Softcore.Core;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Web.Models.Configs;
using SPTarkov.Server.Web.Services;

namespace Softcore.Web;

/// <summary>
/// Lists config.jsonc and every data file in SPT's built-in web config editor (/configs), as a raw fallback to the
/// Softcore editor (/softcore). Saving there drops the comments (the Softcore editor writes config.jsonc's back on
/// its next save); "apply to runtime" does nothing, because Softcore's changes are made once at startup. A server
/// restart applies saved edits.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class SoftcoreConfigProvider(
    SoftcoreState state,
    SoftcoreFiles files,
    ISptLogger<SoftcoreConfigProvider> logger
) : IConfigEditorConfigProvider
{
    public IEnumerable<ConfigEditorConfigRegistration> GetConfigs()
    {
        yield return Register(
            "config",
            "Softcore: settings",
            state.Config,
            SoftcoreFiles.ConfigFile
        );
        yield return Register(
            "crafts",
            "Softcore: craft changes",
            state.Crafts,
            SoftcoreFiles.CraftsFile
        );
        yield return Register(
            "recipes",
            "Softcore: new recipes",
            state.Recipes,
            SoftcoreFiles.RecipesFile
        );
        yield return Register(
            "cultist",
            "Softcore: cultist recipes",
            state.Cultist,
            SoftcoreFiles.CultistFile
        );
        yield return Register("flea", "Softcore: flea lists", state.Flea, SoftcoreFiles.FleaFile);
        yield return Register(
            "traders",
            "Softcore: traders",
            state.Traders,
            SoftcoreFiles.TradersFile
        );
        yield return Register(
            "prices",
            "Softcore: handbook prices",
            state.Prices,
            SoftcoreFiles.PricesFile
        );
        yield return Register(
            "scavcase",
            "Softcore: scav case",
            state.ScavCase,
            SoftcoreFiles.ScavCaseFile
        );
        yield return Register("items", "Softcore: item data", state.Items, SoftcoreFiles.ItemsFile);
        yield return Register("raid", "Softcore: raid data", state.Raid, SoftcoreFiles.RaidFile);
    }

    private ConfigEditorConfigRegistration Register<T>(
        string id,
        string displayName,
        T runtime,
        string relativePath
    )
        where T : notnull =>
        ConfigEditorConfigRegistration.Create(
            $"{ModInfo.Guid}.{id}",
            displayName,
            runtime,
            files.PathOf(relativePath)
        ) with
        {
            ApplyToRuntimeAsync = (_, _) =>
            {
                logger.Info(
                    $"[Softcore] {displayName}: Softcore applies its changes at startup; save to disk and restart the server."
                );
                return ValueTask.CompletedTask;
            },
        };
}
