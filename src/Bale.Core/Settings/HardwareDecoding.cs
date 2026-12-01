namespace Bale.Core.Settings;

/// <summary>
/// A device-local Bale deviation, owner-approved 2026-11-30 (option renamed to "4K Only" on 2026-12-01;
/// stored value stays "above_1080p" for compatibility). Neither TvSettingsScreen.kt nor TVPlaybackSettingsView.swift
/// has a decoder preference. Uses their value-row and picker style; never a profile/server preference.
/// </summary>
public static class HardwareDecoding
{
    public const string Title = "Hardware Decoding";
    public const string On = "on";
    public const string Above1080p = "above_1080p";
    public const string Description = "4K Only uses software for supported video at 1080p and below, and hardware for larger video or when software cannot play it. HDR and Dolby Vision still work. Only on this Xbox.";

    /// <summary>Missing, unknown or wrongly typed stored values keep today's decoder policy.</summary>
    public static string FromStored(string? value) => value == Above1080p ? Above1080p : On;

    public static string Label(string? value) => FromStored(value) == Above1080p ? "4K Only" : "On";

    public static SettingsPickerModel Picker(string? value) => new(Title,
        [new(On, Label(On)), new(Above1080p, Label(Above1080p))], FromStored(value));
}
