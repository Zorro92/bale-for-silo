using Bale.Core.Settings;
using Bale.Xbox.Services;
using Windows.Storage.Streams;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Bale.Xbox.Controls;

/// <summary>
/// TvPrivacyPolicyDialog (TvDiagnosticsSettingsPane.kt:421), opened from Settings › Server › About. SettingsConfirmDialog's
/// focus and key handling with a single action: Done takes focus, Back (on release) or an outside tap dismisses, focus
/// never leaves.
/// </summary>
public sealed partial class PrivacyPolicyDialog : UserControl
{
    private UIElement? _focusRoot;
    private bool _backPressed;
    private bool _qrLoaded;

    public PrivacyPolicyDialog()
    {
        InitializeComponent();
        AddressText.Text = PrivacyPolicy.Url;
        Unloaded += (_, _) => Hide();
    }

    public event Action? Dismissed;
    public bool IsOpen => ModalLayer.Visibility == Visibility.Visible;

    public void Show()
    {
        if (IsOpen) return;
        _backPressed = false;
        _focusRoot = Window.Current.Content;
        if (_focusRoot is not null) _focusRoot.GettingFocus += OnRootGettingFocus;
        ModalLayer.Visibility = Visibility.Visible;
        IsHitTestVisible = true;
        LoadQr();
        FocusRetry.Until(this, () => !IsOpen || (DoneButton.Focus(FocusState.Programmatic) && DoneButton.FocusState != FocusState.Unfocused));
    }

    public void Hide()
    {
        ModalLayer.Visibility = Visibility.Collapsed;
        IsHitTestVisible = false;
        _backPressed = false;
        if (_focusRoot is not null) _focusRoot.GettingFocus -= OnRootGettingFocus;
        _focusRoot = null;
    }

    public bool Dismiss()
    {
        if (!IsOpen) return false;
        Hide();
        Dismissed?.Invoke();
        return true;
    }

    private async void LoadQr()
    {
        if (_qrLoaded) return;
        _qrLoaded = true;
        try
        {
            // The sign-in QR's path: managed PNG bytes, decoded by BitmapImage through UWP, not GDI+.
            using var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(PrivacyPolicy.QrPng());
                await writer.StoreAsync();
                writer.DetachStream();
            }
            stream.Seek(0);
            var image = new BitmapImage();
            await image.SetSourceAsync(stream);
            QrImage.Source = image;
        }
        catch (Exception ex)
        {
            // The address below the code still reads; the next open tries again.
            _qrLoaded = false;
            Log.Error("Privacy policy QR", ex);
        }
    }

    private void OnRootGettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        try
        {
            if (IsOpen && !IsWithin(args.NewFocusedElement) && !args.TrySetNewFocusedElement(DoneButton)) args.Cancel = true;
        }
        catch (Exception ex)
        {
            Log.Error("Privacy policy dialog focus", ex);
        }
    }

    private bool IsWithin(DependencyObject? element)
    {
        for (var node = element; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, this)) return true;
        }
        return false;
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key is VirtualKey.Escape or VirtualKey.Back or VirtualKey.GamepadB)
        {
            // Wait for release so a held Back cannot also leave the page.
            _backPressed = true;
            args.Handled = true;
        }
        else if (args.Key is VirtualKey.Up or VirtualKey.Down or VirtualKey.Left or VirtualKey.Right or VirtualKey.Tab
            or VirtualKey.GamepadDPadUp or VirtualKey.GamepadDPadDown or VirtualKey.GamepadDPadLeft or VirtualKey.GamepadDPadRight
            or VirtualKey.GamepadLeftThumbstickUp or VirtualKey.GamepadLeftThumbstickDown
            or VirtualKey.GamepadLeftThumbstickLeft or VirtualKey.GamepadLeftThumbstickRight)
        {
            // Done is the only focus stop.
            args.Handled = true;
        }
    }

    private void OnPreviewKeyUp(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key is not (VirtualKey.Escape or VirtualKey.Back or VirtualKey.GamepadB)) return;
        args.Handled = true;
        if (_backPressed) Dismiss();
    }

    private void OnBackgroundTapped(object sender, TappedRoutedEventArgs args)
    {
        if (ReferenceEquals(args.OriginalSource, ModalLayer))
        {
            args.Handled = true;
            Dismiss();
        }
    }

    private void OnDoneClick(object sender, RoutedEventArgs args) => Dismiss();
}
