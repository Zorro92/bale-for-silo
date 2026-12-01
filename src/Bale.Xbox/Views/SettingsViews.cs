using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox.Views;

/// <summary>
/// A row of the Settings picker sheet (Controls/SettingsPickerSheet): a Bale.Core SettingsChoice and whether it is checked.
/// The detail line shows only when the choice has one (TVSettingsComponents.swift:900-905).
/// </summary>
public sealed partial class SettingsPickerOptionView(string id, string label, string? detail, bool selected, int index)
{
    public string Id { get; } = id;
    public string Label { get; } = label;
    public string Detail { get; } = detail ?? string.Empty;
    public Visibility DetailVisibility => string.IsNullOrEmpty(Detail) ? Visibility.Collapsed : Visibility.Visible;
    public bool Selected { get; } = selected;
    public int Index { get; } = index;

    /// <summary>The row's button once its template loaded (rows are not virtualised: the panel is a StackPanel).</summary>
    internal Control? Row { get; set; }
}
