using Microsoft.AspNetCore.Components;

namespace Softcore.Web.Editing;

/// <summary>Base of the Softcore pages: the editor session and lookups, and a re-render whenever a draft changes.</summary>
public abstract class SessionPage : ComponentBase, IDisposable
{
    [Inject]
    protected DraftSession Session { get; set; } = default!;

    [Inject]
    protected SoftcoreWeb Web { get; set; } = default!;

    protected override void OnInitialized() => Session.Changed += Rerender;

    public void Dispose()
    {
        Session.Changed -= Rerender;
        GC.SuppressFinalize(this);
    }

    /// <summary>Call after editing a draft: every page and the layout re-render.</summary>
    protected void Changed() => Session.NotifyChanged();

    /// <summary>
    /// Runs before the re-render that follows any change, including saves, discards and reloads started elsewhere
    /// (which replace the draft objects, so pages holding on to parts of a draft must let go).
    /// </summary>
    protected virtual void OnSessionChanged() { }

    private void Rerender() =>
        InvokeAsync(() =>
        {
            OnSessionChanged();
            StateHasChanged();
        });
}
