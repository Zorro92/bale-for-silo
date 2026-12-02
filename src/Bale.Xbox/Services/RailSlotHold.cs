using Bale.Core.Browse;

namespace Bale.Xbox.Services;

/// <summary>
/// Where a whole-slot rail put its row, apart from the offset its ScrollViewer reports. The rail's virtualizing panel
/// only estimates its extent and moves the offset when the estimate changes: on 0.2.884 a 21-card row at its end
/// reported 2452 epx (one card width past the 2364 it lays out) while a card had focus, and as focus left for Detail the
/// extent fell back and the offset moved 1404 → 1316, which was then snapped to 1296 and saved. The slot the rail chose
/// is what the viewer saw, so it is what a step starts from and what Home saves, fixed when the page starts leaving.
/// No UWP types, so the sequence is tested on Linux.
/// </summary>
internal sealed class RailSlotPlace
{
    private double? _departed;

    /// <summary>The whole-slot offset the rail last put the row at; null until it chose one.</summary>
    public double? Slot { get; private set; }

    /// <summary>Where the ScrollViewer last came to rest while the row was on screen.</summary>
    public double? Resting { get; private set; }

    /// <summary>The page is leaving: the snapshot is fixed and nothing moves the row until the page is back.</summary>
    public bool Leaving { get; private set; }

    /// <summary>The rail put the row at <paramref name="offset"/> (a step, a jump or a return's offset).</summary>
    public void Put(double offset) => Slot = offset;

    /// <summary>A scroll came to rest at <paramref name="offset"/>: true when the panel moved the row off its slot.</summary>
    public bool Rested(double offset)
    {
        if (Leaving) return false;
        Resting = offset;
        return Slot is { } slot && Math.Abs(offset - slot) >= RailSlotLayout.OffsetTolerance;
    }

    /// <summary>The offset to save, before snapping: a return's held offset, else the slot, else where it rested or reports.</summary>
    public double? Snapshot(double? held, double? reported) => Leaving ? _departed : held ?? Slot ?? Resting ?? reported;

    /// <summary>The page starts leaving: <paramref name="snapshot"/> is what Home saves, whatever happens while it goes.</summary>
    public void Depart(double? snapshot)
    {
        if (Leaving) return;
        _departed = snapshot;
        Leaving = true;
    }

    /// <summary>The page is back on screen (or its departure never happened): the row moves with focus again.</summary>
    public void Back()
    {
        Leaving = false;
        _departed = null;
    }

    /// <summary>A new layout for the rail: nothing it chose before applies.</summary>
    public void Clear()
    {
        Back();
        Slot = null;
        Resting = null;
    }
}

/// <summary>What a layout pass found for a held whole-slot row.</summary>
internal enum HeldLayout
{
    /// <summary>The row does not show its offset yet: ask for it again once the extent allows.</summary>
    Waiting,

    /// <summary>The row shows its offset; the hold stays until focus comes back to it on purpose.</summary>
    Settled,

    /// <summary>The row shows its offset and focus came back to it: the hold is over.</summary>
    Released,

    /// <summary>The row never showed its offset within the budget: it is entered where it stands.</summary>
    GaveUp,
}

/// <summary>
/// Home's return for a whole-slot rail (Rail.TryRestoreSlotOffset): the saved offset a rebuilt row is held at until it
/// shows there and focus has come back to it on purpose. While held, no focus move scrolls the row, and the row keeps
/// asking for the offset as layout catches up. 0.2.883 let go as soon as the return's card took focus, shown or not,
/// and nothing asked again: an end row came back one pitch short. No UWP types, so the sequence is tested on Linux.
/// </summary>
internal sealed class RailSlotHold
{
    /// <summary>
    /// Layout passes a held row may spend not showing its offset before it is entered where it stands. Only passes count
    /// (none run while the app is idle), and the return's own burst of passes must not use them up before the row's
    /// extent reaches its end.
    /// </summary>
    internal const int LayoutBudget = 120;

    /// <summary>
    /// Layout passes without a view change before a held row asks again for a jump still standing as its destination:
    /// ScrollViewer raises no ViewChanged for a jump it clamped to the offset it already had. Never every pass, which
    /// could keep putting off a jump the ScrollViewer is still applying.
    /// </summary>
    internal const int QuietPasses = 3;

    private int _layoutsLeft;

    /// <summary>The saved offset the row is held at (RailSlotLayout.RestoreOffset's input); null when not held.</summary>
    public double? Saved { get; private set; }

    /// <summary>Focus came back to the row on purpose: the hold ends as soon as the row shows its offset.</summary>
    public bool FocusReturned { get; private set; }

    public void Hold(double saved)
    {
        Saved = saved;
        FocusReturned = false;
        _layoutsLeft = LayoutBudget;
    }

    public void Release()
    {
        Saved = null;
        FocusReturned = false;
    }

    /// <summary>Where the row has to stand: the saved offset, moved only for a remembered card no longer shown there.</summary>
    public double? Target(RailSlotLayout layout, int itemIndex, int itemCount) =>
        Saved is { } saved ? layout.RestoreOffset(saved, itemIndex, itemCount, double.PositiveInfinity, force: true) : null;

    /// <summary>Whether a row at <paramref name="offset"/> shows <paramref name="target"/>, laid out and still.</summary>
    public static bool Shows(double offset, double target, bool animating) =>
        !animating && Math.Abs(offset - target) < RailSlotLayout.OffsetTolerance;

    /// <summary>Focus came back to the row on purpose: the hold ends now if the row shows its offset, else once it does.</summary>
    public void ReturnFocus(bool shows)
    {
        if (shows) Release();
        else if (Saved is not null) FocusReturned = true;
    }

    /// <summary>A layout pass while held, given whether the row shows its offset now.</summary>
    public HeldLayout Layout(bool shows)
    {
        if (Saved is null) return HeldLayout.Released;
        if (shows)
        {
            if (!FocusReturned) return HeldLayout.Settled;
            Release();
            return HeldLayout.Released;
        }

        if (--_layoutsLeft > 0) return HeldLayout.Waiting;
        Release();
        return HeldLayout.GaveUp;
    }
}
