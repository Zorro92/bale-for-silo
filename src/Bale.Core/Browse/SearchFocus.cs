namespace Bale.Core.Browse;

/// <summary>
/// Search's focus memory (RT-1…RT-4): identities written as focus moves, resolved against whatever the page shows on
/// return. A result is kept by content id, a person by person id; the index is only a hint for an item that is gone.
/// </summary>
public sealed class SearchFocus
{
    public string? FocusedZone { get; private set; }
    public string? ResultId { get; private set; }
    public int ResultIndex { get; private set; }
    public string? PersonId { get; private set; }
    public int PersonIndex { get; private set; }

    /// <summary>The zone whose item the viewer opened last (results → Detail, people → person page).</summary>
    public string? Opened { get; private set; }

    /// <summary>
    /// RT-5: from a person page → that person. Decided by what was opened, not by the last focus: while the page
    /// leaves, focus can fall onto a portrait (seen on the console) and must not change the return target.
    /// </summary>
    public bool ReturnsToPerson => Opened == FocusMap.SearchPeople;

    /// <summary>RT-3: from Detail → the result that opened it.</summary>
    public bool ReturnsToResult => Opened == FocusMap.SearchResults;

    /// <summary>The viewer opened the focused item of <paramref name="zone"/>.</summary>
    public void NoteOpened(string zone) => Opened = zone;

    public void RememberResult(string contentId, int index)
    {
        FocusedZone = FocusMap.SearchResults;
        ResultId = contentId;
        ResultIndex = Math.Max(0, index);
    }

    public void RememberPerson(string personId, int index)
    {
        FocusedZone = FocusMap.SearchPeople;
        PersonId = personId;
        PersonIndex = Math.Max(0, index);
    }

    /// <summary>A header control took focus; the zone is noted, the remembered items stay.</summary>
    public void NoteZone(string zone) => FocusedZone = zone;

    /// <summary>A new query or filter: the old identities mean nothing in the new results.</summary>
    public void Reset()
    {
        FocusedZone = null;
        Opened = null;
        ResultId = null;
        ResultIndex = 0;
        PersonId = null;
        PersonIndex = 0;
    }

    public int? ResolveResult(IReadOnlyList<string> contentIds) => Resolve(contentIds, ResultId, ResultIndex);

    /// <summary>The remembered person, or null: a person is never replaced by a neighbour (Up then takes the filter).</summary>
    public int? ResolvePerson(IReadOnlyList<string> personIds) =>
        PersonId is null ? null : IndexOf(personIds, PersonId) is var index && index >= 0 ? index : null;

    /// <summary>RT-3/RT-4: the id where it is now, else its neighbour at the old index; null for an empty list.</summary>
    public static int? Resolve(IReadOnlyList<string> ids, string? id, int indexHint)
    {
        if (ids.Count == 0 || id is null) return null;
        var index = IndexOf(ids, id);
        return index >= 0 ? index : Math.Clamp(indexHint, 0, ids.Count - 1);
    }

    /// <summary>
    /// PM-Search-1/ST-2 after a response: a failed search focuses Retry, except while the viewer is in the field
    /// (typing must never lose focus). Empty or successful results never move focus.
    /// </summary>
    public static bool FocusRetryAfterFailure(string? focusedZone) => focusedZone != FocusMap.SearchField;

    private static int IndexOf(IReadOnlyList<string> ids, string id)
    {
        for (var index = 0; index < ids.Count; index++)
            if (string.Equals(ids[index], id, StringComparison.Ordinal)) return index;
        return -1;
    }
}
