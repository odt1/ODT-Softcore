using MudBlazor;

namespace Softcore.Web;

/// <summary>Theme, icons and the small styling the Softcore pages share.</summary>
public static class SoftcoreUi
{
    public static readonly MudTheme Theme = new()
    {
        PaletteDark = new PaletteDark
        {
            Primary = "#c9a227",
            PrimaryDarken = "#a8861c",
            PrimaryLighten = "#dcbb4a",
            Secondary = "#7fa36b",
            Tertiary = "#5f9ea0",
            Background = "#0e1012",
            BackgroundGray = "#14171a",
            Surface = "#171b1f",
            AppbarBackground = "#0b0d0f",
            AppbarText = "#e8e4da",
            DrawerBackground = "#0b0d0f",
            DrawerText = "#cfcabe",
            DrawerIcon = "#9a958a",
            TextPrimary = "#ece8de",
            TextSecondary = "#a19c90",
            ActionDefault = "#8a857a",
            Divider = "#262b30",
            LinesDefault = "#262b30",
            TableLines = "#262b30",
            Info = "#4fa3c7",
            Success = "#6fae5b",
            Warning = "#d99a2b",
            Error = "#d0553f",
        },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = ["Figtree", "Roboto", "sans-serif"] },
        },
        LayoutProperties = new LayoutProperties { DrawerWidthLeft = "270px" },
    };

    public static string SectionIcon(string key) =>
        key switch
        {
            "General" => Icons.Material.Filled.Tune,
            "Economy" => Icons.Material.Filled.Payments,
            "Flea" => Icons.Material.Filled.Storefront,
            "Traders" => Icons.Material.Filled.Handshake,
            "Insurance" => Icons.Material.Filled.Shield,
            "Hideout" => Icons.Material.Filled.Home,
            "Crafting" => Icons.Material.Filled.Construction,
            "ScavCase" => Icons.Material.Filled.Inventory2,
            "Progression" => Icons.Material.Filled.TrendingUp,
            "Miscellaneous" => Icons.Material.Filled.Category,
            "Raid" => Icons.Material.Filled.Timer,
            _ => Icons.Material.Filled.Settings,
        };

    public static string FileIcon(string key) =>
        key switch
        {
            "crafts" => Icons.Material.Filled.Build,
            "recipes" => Icons.Material.Filled.PlaylistAdd,
            "cultist" => Icons.Material.Filled.LocalFireDepartment,
            "prices" => Icons.Material.Filled.PriceChange,
            "flea" => Icons.Material.Filled.Storefront,
            "traders" => Icons.Material.Filled.Handshake,
            "scavcase" => Icons.Material.Filled.Inventory2,
            "items" => Icons.Material.Filled.GridView,
            "raid" => Icons.Material.Filled.Paid,
            _ => Icons.Material.Filled.Description,
        };

    /// <summary>Plain CSS for the Softcore layout (the workspace builds without scoped CSS).</summary>
    public const string Styles = """
        .sc-setting { display: flex; gap: 24px; align-items: center; padding: 12px 16px; border-bottom: 1px solid var(--mud-palette-lines-default); }
        .sc-setting:last-child { border-bottom: none; }
        .sc-setting.sc-featured { background: var(--mud-palette-background-gray); border-inline-start: 3px solid var(--mud-palette-primary); padding-inline-start: 13px; }
        .sc-setting.sc-pending { box-shadow: inset 0 -2px 0 var(--mud-palette-warning); }
        .sc-featured-badge, .sc-edited-badge { font-size: .75rem; font-weight: 600; }
        .sc-featured-badge { color: var(--mud-palette-primary); border: 1px solid currentColor; padding: 0 6px; border-radius: 4px; }
        .sc-edited-badge { color: var(--mud-palette-warning); }
        .sc-setting-note { border-inline-start: 2px solid var(--mud-palette-info); padding-inline-start: 8px; margin-block: 6px; font-size: .875rem; overflow-wrap: anywhere; }
        .sc-setting-actions { display: flex; align-items: center; }
        .sc-setting.sc-inactive .sc-setting-text { opacity: .55; }
        .sc-setting-text { flex: 1 1 auto; min-width: 0; }
        .sc-setting-label { font-weight: 600; display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
        .sc-help { color: var(--mud-palette-text-secondary); font-size: .875rem; margin-top: 2px; }
        .sc-reason { font-style: italic; }
        .sc-setting-control { flex: 0 0 auto; display: flex; align-items: center; gap: 4px; justify-content: flex-end; }
        .sc-number { width: 170px; }
        .sc-range { width: 110px; }
        .sc-group-title { margin: 0; padding: 10px 16px; border-bottom: 1px solid var(--mud-palette-lines-default); font-weight: 650; font-size: 1rem; }
        @media (max-width: 780px) {
            .sc-setting { align-items: flex-start; flex-direction: column; gap: 8px; }
            .sc-setting-control { flex-wrap: wrap; justify-content: flex-start; }
        }
        .sc-ref { color: var(--mud-palette-text-secondary); font-size: .75rem; margin-left: 6px; }
        .sc-card { height: 100%; cursor: pointer; transition: border-color .15s; }
        .sc-card:hover { border-color: var(--mud-palette-primary); }
        .sc-entry { border: 1px solid var(--mud-palette-lines-default); border-radius: 6px; padding: 8px 12px; }
        .sc-field-help { color: var(--mud-palette-text-secondary); font-size: .8rem; }
        .mud-nav-link.active { border-left: 3px solid var(--mud-palette-primary); }
        """;
}
