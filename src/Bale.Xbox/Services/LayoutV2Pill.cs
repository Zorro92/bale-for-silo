using System.Runtime.CompilerServices;
using Bale.Core.Layout;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox.Services;

/// <summary>B.4 selector pills. The template draws the inside cursor independently of selection.</summary>
internal sealed class LayoutV2Pill
{
    private static readonly ConditionalWeakTable<ButtonBase, LayoutV2Pill> Pills = new();
    private static readonly SolidColorBrush RestFill = Brush(LayoutColors.FillOnDark, LayoutColors.PillFillOpacity);
    private static readonly SolidColorBrush SelectedFill = Brush(LayoutColors.FillOnDark, LayoutColors.PillSelectedOpacity);
    private static readonly SolidColorBrush RestLabel = Brush(LayoutColors.TextPrimary, LayoutColors.PillLabelOpacity);
    private static readonly SolidColorBrush BrightLabel = Brush(LayoutColors.TextPrimary);
    private static readonly SolidColorBrush Cursor = Brush(LayoutColors.FocusRing);

    private readonly ButtonBase _button;
    private readonly TextBlock[] _labels;
    private bool _active;

    internal static LayoutV2Pill Attach(ButtonBase button, ControlTemplate template, params TextBlock[] labels)
    {
        if (Pills.TryGetValue(button, out var pill)) return pill;
        pill = new LayoutV2Pill(button, template, labels);
        Pills.Add(button, pill);
        return pill;
    }

    private LayoutV2Pill(ButtonBase button, ControlTemplate template, TextBlock[] labels)
    {
        _button = button;
        _labels = labels;
        var tokens = LayoutV2.Tokens;
        LayoutV2.SizePill(button);
        button.MinWidth = 0;
        button.CornerRadius = new CornerRadius(tokens.PillRadius);
        button.FontWeight = FontWeights.Normal;
        button.BorderBrush = Cursor;
        button.BorderThickness = new Thickness(tokens.FocusLine);
        button.UseSystemFocusVisuals = false;
        if (labels.Length == 0)
            button.Padding = new Thickness(tokens.GapMedium, 0, tokens.GapMedium, tokens.ButtonLabelMarginBottom);
        foreach (var label in labels)
        {
            LayoutV2.CenterButtonLabel(label);
            label.FontWeight = FontWeights.Normal;
        }

        if (button is ToggleButton toggle)
        {
            _active = toggle.IsChecked == true;
            toggle.RegisterPropertyChangedCallback(ToggleButton.IsCheckedProperty,
                (_, _) => SetActive(toggle.IsChecked == true));
        }
        button.GotFocus += (_, _) => UpdateLabel(focused: true);
        button.LostFocus += (_, _) => UpdateLabel(focused: false);
        Update();
        button.Template = template;
    }

    internal void SetActive(bool active)
    {
        if (_active == active) return;
        _active = active;
        Update();
    }

    private void Update()
    {
        _button.Background = _active ? SelectedFill : RestFill;
        UpdateLabel(_button.FocusState != FocusState.Unfocused);
    }

    private void UpdateLabel(bool focused)
    {
        var brush = _active || focused ? BrightLabel : RestLabel;
        _button.Foreground = brush;
        foreach (var label in _labels) label.Foreground = brush;
    }

    private static SolidColorBrush Brush(uint argb, double opacity = 1) =>
        new(LayoutV2.FromArgb(argb)) { Opacity = opacity };
}
