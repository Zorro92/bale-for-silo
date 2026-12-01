namespace Bale.Core.Settings;

/// <summary>
/// One row of a settings picker: its id (what is stored), its label and an optional line under the label
/// (TVSettingsOption, TVSettingsComponents.swift:7-11; Profile at Launch explains each of its choices).
/// </summary>
public sealed record SettingsChoice(string Id, string Label, string? Detail = null)
{
    /// <summary>
    /// The id of "Use profile setting", the lead of a profile-layered picker: checked while this device has no value of its
    /// own, and choosing it deletes that value (TVSettingsComponents.swift:21-26 TVSettingsOptions.useProfileSetting;
    /// TvSettingsScreen.kt UseProfileSettingId). Never on the wire.
    /// </summary>
    public const string UseProfileId = "profile";

    /// <summary>That lead row, labelled settings_useProfile.</summary>
    public static SettingsChoice UseProfile { get; } = new(UseProfileId, ConnectionSettings.UseProfileSetting);
}

/// <summary>
/// A picker sheet: its title, its rows in order and the checked row's id (null when none is). Every Settings picker is one
/// of these, shown by the one shared sheet (Bale.Xbox Controls/SettingsPickerSheet; tvOS TVSettingsPickerSheet).
/// </summary>
public sealed record SettingsPickerModel(string Title, IReadOnlyList<SettingsChoice> Options, string? SelectedId)
{
    /// <summary>TvSettingsPickerSheet: focus starts on the checked row, else the first.</summary>
    public int FocusIndex => Math.Max(0, Options.ToList().FindIndex(option => option.Id == SelectedId));
}
