using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;

namespace Bale.Xbox.Controls;

/// <summary>Fades and scales a top-bar dropdown around its tab, with an immediate logical close.</summary>
internal sealed class TopMenuPanelMotion
{
    // TVMainTabView.swift:805-822 and SiloTheme.swift:243,247.
    private const double RestingScale = 0.96;
    private static readonly TimeSpan TransitionDuration = TimeSpan.FromMilliseconds(120);
    private readonly FrameworkElement _host;
    private readonly Control[] _panels;
    private readonly ScaleTransform _scale = new() { ScaleX = RestingScale, ScaleY = RestingScale };
    private Storyboard? _motion;

    public TopMenuPanelMotion(FrameworkElement host, params Control[] panels)
    {
        _host = host;
        _panels = panels;
        host.RenderTransform = _scale;
        host.Opacity = 0;
        host.Unloaded += (_, _) => Finish();
    }

    public bool IsOpen { get; private set; }

    public void Open(double centerX, bool newTab = false)
    {
        _scale.CenterX = centerX;
        SetOpen(true, newTab);
    }

    public void Close() => SetOpen(false);

    private void SetOpen(bool open, bool restart = false)
    {
        if (IsOpen == open && !restart) return;
        IsOpen = open;
        _host.IsHitTestVisible = open;
        foreach (var panel in _panels) panel.IsEnabled = open;

        var opacity = restart ? 0 : _host.Opacity;
        var scale = restart ? RestingScale : _scale.ScaleX;
        Stop();
        if (!new UISettings().AnimationsEnabled)
        {
            Finish();
            return;
        }

        if (open) _host.Visibility = Visibility.Visible;
        var motion = new Storyboard();
        AddAnimation(motion, _host, nameof(UIElement.Opacity), opacity, open ? 1 : 0);
        AddAnimation(motion, _scale, nameof(ScaleTransform.ScaleX), scale, open ? 1 : RestingScale);
        AddAnimation(motion, _scale, nameof(ScaleTransform.ScaleY), scale, open ? 1 : RestingScale);
        motion.Completed += OnCompleted;
        _motion = motion;
        motion.Begin();
    }

    private void OnCompleted(object? sender, object args)
    {
        if (ReferenceEquals(_motion, sender)) Finish();
    }

    private void Stop()
    {
        if (_motion is not { } motion) return;
        _motion = null;
        motion.Completed -= OnCompleted;
        motion.Stop();
    }

    private void Finish()
    {
        Stop();
        _scale.ScaleX = _scale.ScaleY = IsOpen ? 1 : RestingScale;
        _host.Opacity = IsOpen ? 1 : 0;
        _host.Visibility = IsOpen ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void AddAnimation(Storyboard motion, DependencyObject target, string property, double from, double to)
    {
        var animation = new DoubleAnimation
        {
            From = from,
            To = to,
            Duration = new Duration(TransitionDuration),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        motion.Children.Add(animation);
    }
}
