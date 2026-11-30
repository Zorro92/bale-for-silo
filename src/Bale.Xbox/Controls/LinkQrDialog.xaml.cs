using Bale.Core.Settings;
using Bale.Xbox.Services;
using Windows.Storage.Streams;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Bale.Xbox.Controls;

/// <summary>
/// TvPrivacyPolicyDialog (TvDiagnosticsSettingsPane.kt:421): a title, a hint, a link as a QR code and as text, and Done.
/// Settings › Server › About opens it for the privacy policy and the licenses. SettingsConfirmDialog's focus and key
/// handling with a single action: Done takes focus, Back (on release) or an outside tap dismisses, focus never leaves.
/// </summary>
public sealed partial class LinkQrDialog : UserControl
{
    private UIElement? _focusRoot;
    private bool _backPressed;
    private string? _qrUrl;

    public LinkQrDialog()
    {
        InitializeComponent();
        Unloaded += (_, _) => Hide();
    }

    public event Action? Dismissed;
    public bool IsOpen => ModalLayer.Visibility == Visibility.Visible;

    public void Show(string title, string message, string url, string qrName)
    {
        if (IsOpen) return;
        TitleText.Text = title;
        MessageText.Text = message;
        AddressText.Text = url;
        AutomationProperties.SetName(QrImage, qrName);
        _backPressed = false;
        _focusRoot = Window.Current.Content;
        if (_focusRoot is not null) _focusRoot.GettingFocus += OnRootGettingFocus;
        ModalLayer.Visibility = Visibility.Visible;
        IsHitTestVisible = true;
        LoadQr(url);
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

    private async void LoadQr(string url)
    {
        if (_qrUrl == url) return;
        _qrUrl = url;
        QrImage.Source = null;
        try
        {
            // The sign-in QR's path: managed PNG bytes, decoded by BitmapImage through UWP, not GDI+.
            using var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(AboutLinks.QrPng(url));
                await writer.StoreAsync();
                writer.DetachStream();
            }
            stream.Seek(0);
            var image = new BitmapImage();
            await image.SetSourceAsync(stream);
            if (_qrUrl == url) QrImage.Source = image;
        }
        catch (Exception ex)
        {
            // The address below the code still reads; the next open tries again.
            if (_qrUrl == url) _qrUrl = null;
            Log.Error("About link QR", ex);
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
            Log.Error("About link dialog focus", ex);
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
