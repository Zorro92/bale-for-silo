using Bale.Core.Connection;
using Bale.Xbox.Services;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox.Controls;

/// <summary>AccountRemovalConfirmation.swift / TVSettingsConfirmationOverlay keep/remove confirmation, shared by the picker, shell, settings and server list.</summary>
public sealed partial class SignOutDialog : UserControl
{
    public SignOutDialog()
    {
        InitializeComponent();
        Dialog.DestructiveClicked += () => { IsHitTestVisible = false; SignOutRequested?.Invoke(false); };
        Dialog.AdditionalDestructiveClicked += () => { IsHitTestVisible = false; SignOutRequested?.Invoke(true); };
        Dialog.Dismissed += () => { IsHitTestVisible = false; Dismissed?.Invoke(); };
        Unloaded += (_, _) => Hide();
    }

    public event Action<bool>? SignOutRequested;
    public event Action? Dismissed;
    public bool IsOpen => Dialog.IsOpen;

    /// <summary>
    /// Names the account and server (the open ones by default). Sign Out leaves the other accounts
    /// and the server; Sign Out &amp; Remove Server is offered only for the server's last account.
    /// </summary>
    public void Show(SavedAccount? account = null)
    {
        if (IsOpen) return;
        var servers = AppSettings.Servers;
        account ??= servers.ActiveAccount;
        var serverId = account?.ServerId ?? servers.Active?.Id;
        var server = servers.Snapshot.Entries.FirstOrDefault(s => s.Id == serverId)?.DisplayName;
        var name = account?.Username is { } username && !string.IsNullOrWhiteSpace(username) ? username : null;
        var offerRemoveServer = serverId is not null && servers.AccountsOn(serverId).Count <= 1;
        var title = (name, server) switch
        {
            ({ } a, { } s) => $"Sign out of {a} on {s}?",
            ({ } a, null) => $"Sign out of {a}?",
            (null, { } s) => $"Sign out of {s}?",
            _ => "Sign Out?",
        };
        var message = offerRemoveServer
            ? "This account's profiles and settings leave this TV. Sign Out keeps the server saved, so you can sign in again; Sign Out & Remove Server removes it too."
            : "This account's profiles and settings leave this TV. The server stays saved, so you can sign in again.";
        IsHitTestVisible = true;
        Dialog.ShowModal(
            title: title,
            message: message,
            primaryLabel: "Cancel",
            destructiveLabel: "Sign Out",
            additionalDestructiveLabel: offerRemoveServer ? "Sign Out & Remove Server" : null,
            initialFocus: SkylineModalDialogAction.Primary,
            primaryDismisses: true,
            automationName: "Sign Out");
    }

    public void Hide()
    {
        Dialog.Hide();
        IsHitTestVisible = false;
    }

#if DEBUG_SERVER
    internal XamlFocusRouter.Binding RouterZone() => Dialog.RouterActions();
#endif

    public bool Dismiss() => Dialog.Dismiss();
}
