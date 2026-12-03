using Windows.UI.Xaml;

namespace Bale.Xbox.Services;

/// <summary>Restores Detail's XAML before the v1 layout is attached if the preview setup fails.</summary>
internal sealed class LayoutV2Setup
{
    private readonly Stack<Action> _undo = new();

    internal void Remember(DependencyObject element, params DependencyProperty[] properties)
    {
        foreach (var property in properties)
        {
            var value = element.ReadLocalValue(property);
            OnRollback(() =>
            {
                if (value == DependencyProperty.UnsetValue) element.ClearValue(property);
                else element.SetValue(property, value);
            });
        }
    }

    internal void OnRollback(Action undo) => _undo.Push(undo);

    internal void RollBack()
    {
        while (_undo.TryPop(out var undo))
        {
            try { undo(); }
            catch (Exception ex) { Log.Error("Detail layout rollback", ex); }
        }
    }
}
