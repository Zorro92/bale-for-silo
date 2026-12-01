using Bale.Xbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox.Controls;

/// <summary>
/// Settings' value row, shared by the Settings panes and Settings › Accounts: the label on the left, the current value and
/// a chevron on the right (TVSettingsComponents.swift:306-330 TVSettingsPickerRow and :335-356 TVSettingsToggleRow;
/// TvSettingsScreen.kt:2815 SettingsValueRow). Without a value it is the plain action row (TvSettingsScreen.kt:2878
/// SettingsActionRow). A footer stays a separate SkylineSettingsFooterStyle text after the row, as TVSettingsFooter is a
/// separate view in the pane (TVSettingsComponents.swift:446-459), so the focus platter and the pane's pivot reveal cover
/// the row alone. Template and geometry are Skyline.xaml's implicit SettingsValueRow style, so a row built in code needs no
/// resource lookup. It is a Button: the pages move focus to it, show and hide it, and handle its Click as before.
/// </summary>
public sealed partial class SettingsValueRow : Button
{
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(SettingsValueRow), new PropertyMetadata(string.Empty, OnTextChanged));

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(string), typeof(SettingsValueRow), new PropertyMetadata(string.Empty, OnTextChanged));

    // The accessible name this row gave itself; a different one was set in markup and is kept.
    private string? _automationName;

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <summary>The current value; empty hides it (TvSettingsScreen.kt SettingsValueRow: value.isNotBlank()).</summary>
    public string Value
    {
        get => (string)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        UpdateValueState();
    }

    private static void OnTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is not SettingsValueRow row) return;
        try
        {
            row.UpdateValueState();
            row.UpdateAutomationName();
        }
        catch (Exception error)
        {
            Log.Error("Settings value row", error);
        }
    }

    private void UpdateValueState() => VisualStateManager.GoToState(this, string.IsNullOrEmpty(Value) ? "WithoutValue" : "WithValue", false);

    /// <summary>Read as "Label, Value" (Settings › Accounts did this by hand), unless markup named the row.</summary>
    private void UpdateAutomationName()
    {
        var current = AutomationProperties.GetName(this);
        if (!string.IsNullOrEmpty(current) && current != _automationName) return;
        _automationName = string.IsNullOrEmpty(Value) ? Label : Label + ", " + Value;
        AutomationProperties.SetName(this, _automationName);
    }
}
