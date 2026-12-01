namespace Bale.Core.Settings;

/// <summary>
/// Settings › General › Profile at Launch (TVGeneralSettingsView.swift:40-49; TvSettingsScreen.kt): whether Bale opens the
/// last selected profile at launch or shows Who's Watching. Bale honors two of the official policies, Automatic and Every
/// Time (ProfileLaunchPreferences.kt; ProfileLaunchBehavior.swift's automatic / askEveryLaunch); stored on this Xbox.
/// </summary>
public static class ProfileLaunch
{
    /// <summary>The row's label and the picker title (settings_control_profileSelection).</summary>
    public const string Title = "Profile Selection";

    /// <summary>The picker ids: ProfileLaunchBehavior.swift's raw values.</summary>
    public const string Automatic = "automatic";
    public const string EveryTime = "askEveryLaunch";

    public static string Label(bool automatic) => automatic ? "Automatic" : "Every Time";

    /// <summary>The footer under the row, and each choice's line in the picker (ProfileLaunchBehavior.tvDescription).</summary>
    public static string Description(bool automatic) => automatic
        ? "Use the last selected profile when Bale launches. A protected profile can reopen without its PIN."
        : "Show Who's Watching each time Bale launches.";

    /// <summary>True for Automatic, false for Every Time, null for anything else.</summary>
    public static bool? FromId(string? id) => id switch
    {
        Automatic => true,
        EveryTime => false,
        _ => null,
    };

    /// <summary>
    /// The picker (TVSettingsComponents.swift:33-36 TVSettingsOptions.profileLaunch: each choice with its description):
    /// Automatic, then Every Time; the stored policy is checked.
    /// </summary>
    public static SettingsPickerModel Picker(bool automatic) => new(Title,
        [new(Automatic, Label(true), Description(true)), new(EveryTime, Label(false), Description(false))],
        automatic ? Automatic : EveryTime);
}
