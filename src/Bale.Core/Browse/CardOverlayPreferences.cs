using System.Text.Json;

namespace Bale.Core.Browse;

public enum CardOverlayPosition { TopLeft, BottomLeft, BottomRight, LeftEdge, RightEdge }
public enum CardOverlayPreset { Minimal, Classic, Vibrant, Pill, Square, Plate, Band }

public sealed record CardOverlayValue(string Label, string? Key = null, string? SourceMark = null, string? Score = null,
    string? Accent = null);
public sealed record CardOverlayBadge(string Id, CardOverlayPosition Position, string Label, string? Accent,
    bool? ShowIcon, string? IconImage, string? ReplacementImage, string? SourceMark);
public sealed record CardOverlayImage(string Ref, int Width, int Height);
public sealed record CardOverlayStyle(double? Size, string? Shape, string? Background, string? TextColor,
    string? BorderColor, double? BorderWidth, int? Weight, bool? Uppercase, bool? Shadow);

/// <summary>Read-only interpretation of the Silo card-overlays setting (including its legacy flat form).</summary>
public sealed class CardOverlayPreferences
{
    private sealed record Item(bool Enabled, CardOverlayPosition Position, string? Accent, bool? ShowIcon, string? Image,
        IReadOnlyDictionary<string, string> ValueImages);
    private readonly IReadOnlyDictionary<string, Item> _items;
    private readonly IReadOnlyList<string> _order;
    private static readonly IReadOnlyDictionary<string, string> EmptyImages = new Dictionary<string, string>();

    private static readonly (string Id, CardOverlayPosition Position, bool Enabled)[] Registry =
    [
        ("resolution", CardOverlayPosition.TopLeft, true),
        ("hdr", CardOverlayPosition.TopLeft, true),
        ("resolution_hdr", CardOverlayPosition.TopLeft, false),
        ("resolution_hdr_audio", CardOverlayPosition.TopLeft, false),
        ("audio", CardOverlayPosition.TopLeft, true),
        ("audio_channels", CardOverlayPosition.TopLeft, false),
        ("video_codec", CardOverlayPosition.TopLeft, false),
        ("container", CardOverlayPosition.BottomLeft, false),
        ("aspect_ratio", CardOverlayPosition.BottomRight, false),
        ("release_type", CardOverlayPosition.BottomLeft, true),
        ("edition", CardOverlayPosition.BottomLeft, false),
        ("multi_audio", CardOverlayPosition.BottomRight, false),
        ("multi_sub", CardOverlayPosition.BottomRight, false),
        ("rating_imdb", CardOverlayPosition.LeftEdge, false),
        ("rating_tmdb", CardOverlayPosition.LeftEdge, false),
        ("rating_rt", CardOverlayPosition.LeftEdge, false),
        ("rating_rt_audience", CardOverlayPosition.LeftEdge, false),
        ("content_rating", CardOverlayPosition.BottomRight, false),
        ("advisory_age", CardOverlayPosition.BottomRight, false),
        ("year", CardOverlayPosition.BottomLeft, false),
        ("runtime", CardOverlayPosition.BottomLeft, false),
        ("original_language", CardOverlayPosition.BottomLeft, false),
        ("studio", CardOverlayPosition.BottomRight, false),
        ("network", CardOverlayPosition.BottomRight, false),
        ("show_status", CardOverlayPosition.RightEdge, false),
        ("request_status", CardOverlayPosition.TopLeft, true),
        ("availability", CardOverlayPosition.TopLeft, false),
    ];

    public static CardOverlayPreferences Default { get; } = FromResponses(default, default);

    private CardOverlayPreferences(bool enabled, string source, string? sourceDocument, CardOverlayPreset preset,
        CardOverlayStyle? style, IReadOnlyDictionary<string, Item> items, IReadOnlyList<string> order,
        IReadOnlyDictionary<string, CardOverlayImage> images)
    {
        Enabled = enabled;
        Source = source;
        SourceDocument = sourceDocument;
        Preset = preset;
        Style = style;
        _items = items;
        _order = order;
        Images = images;
    }

    public bool Enabled { get; }
    public string Source { get; }
    public string? SourceDocument { get; }
    public CardOverlayPreset Preset { get; }
    public CardOverlayStyle? Style { get; }
    public IReadOnlyDictionary<string, CardOverlayImage> Images { get; }

    public static CardOverlayPreferences FromResponses(JsonElement effective, JsonElement config)
    {
        var profileDocument = Setting(effective, "ui.card_overlays");
        var serverDocument = Field(config, "defaults");
        var hasProfile = IsSet(profileDocument);
        var hasServer = IsSet(serverDocument);
        var enabled = Boolean(Setting(effective, "ui.card_overlays_enabled")) ?? Boolean(Field(config, "enabled")) ?? true;
        var images = new Dictionary<string, CardOverlayImage>(StringComparer.Ordinal);
        foreach (var image in Entries(Field(config, "images")))
        {
            if (!IsImageRef(Text(Field(image, "ref"))) || Text(Field(image, "ref")) is not { } imageRef) continue;
            var width = Integer(Field(image, "width")) ?? 0;
            var height = Integer(Field(image, "height")) ?? 0;
            images[imageRef] = new(imageRef, width, height);
        }

        return Parse(hasProfile ? profileDocument : serverDocument,
            hasProfile ? "profile" : hasServer ? "server-default" : "built-in", enabled, images);
    }

    private static CardOverlayPreferences Parse(JsonElement raw, string source, bool enabled, IReadOnlyDictionary<string, CardOverlayImage> images)
    {
        using var decoded = DecodeLegacy(raw);
        var doc = decoded?.RootElement ?? raw;
        var document = IsSet(raw) ? Text(raw) ?? raw.GetRawText() : null;
        var isV2 = Integer(Field(doc, "version")) == 2
            || Text(Field(doc, "preset")) is not null && Field(doc, "items").ValueKind == JsonValueKind.Object;
        var preset = isV2 ? Text(Field(doc, "preset")) switch
        {
            "minimal" => CardOverlayPreset.Minimal, "vibrant" => CardOverlayPreset.Vibrant,
            "pill" => CardOverlayPreset.Pill, "square" => CardOverlayPreset.Square,
            "plate" => CardOverlayPreset.Plate, "band" => CardOverlayPreset.Band, _ => CardOverlayPreset.Classic,
        } : CardOverlayPreset.Classic;

        var storedItems = isV2 ? Field(doc, "items") : doc;
        var items = new Dictionary<string, Item>(StringComparer.Ordinal);
        foreach (var (id, position, defaultEnabled) in Registry)
        {
            var item = Field(storedItems, id);
            var image = Text(Field(item, "image"));
            var values = Field(item, "valueImages");
            var matches = values.ValueKind == JsonValueKind.Object
                ? values.EnumerateObject().Where(entry => entry.Name.Length > 0
                    && Text(entry.Value) is { } value && images.ContainsKey(value)).Take(32)
                    .ToDictionary(entry => entry.Name, entry => entry.Value.GetString()!, StringComparer.Ordinal)
                : EmptyImages;
            items[id] = new(Boolean(Field(item, "enabled")) ?? defaultEnabled,
                ParsePosition(Text(Field(item, "position"))) ?? position, Color(Field(item, "accentColor"), 6),
                Boolean(Field(item, "showIcon")), image is not null && images.ContainsKey(image) ? image : null, matches);
        }

        var customOrder = isV2 ? Entries(Field(doc, "order")).Select(Text).OfType<string>().Where(items.ContainsKey) : [];
        var order = customOrder.Concat(Registry.Select(item => item.Id)).Distinct(StringComparer.Ordinal).ToArray();
        return new(enabled, source, document, preset, isV2 ? ParseStyle(Field(doc, "style")) : null, items, order, images);
    }

    public IReadOnlyList<CardOverlayBadge> Resolve(IReadOnlyDictionary<string, CardOverlayValue> values)
    {
        if (!Enabled || values.Count == 0) return [];
        var combined = _items["resolution_hdr"].Enabled;
        var full = _items["resolution_hdr_audio"].Enabled;
        var badges = new List<CardOverlayBadge>();
        Span<int> counts = stackalloc int[5];
        foreach (var id in _order)
        {
            var item = _items[id];
            if (!item.Enabled || (id is "resolution" or "hdr") && (combined || full)
                || full && id is ("audio" or "resolution_hdr") || !values.TryGetValue(id, out var value)) continue;
            var position = item.Position;
            var limit = position is CardOverlayPosition.LeftEdge or CardOverlayPosition.RightEdge ? 4 : 3;
            if (counts[(int)position] >= limit) continue;
            counts[(int)position]++;
            var replacement = value.Key is { } key ? item.ValueImages.GetValueOrDefault(key) : null;
            var label = value.Score is { } score && (item.Image is not null || Preset == CardOverlayPreset.Plate) ? score : value.Label;
            badges.Add(new(id, position, label, item.Accent ?? value.Accent, item.ShowIcon, item.Image, replacement, value.SourceMark));
        }
        return badges;
    }

    private static CardOverlayStyle? ParseStyle(JsonElement style)
    {
        if (style.ValueKind != JsonValueKind.Object) return null;
        var shape = Text(Field(style, "shape"));
        var weight = Text(Field(style, "fontWeight")) switch
        {
            "regular" => (int?)400, "semibold" => 600, "extrabold" => 800, _ => null,
        };
        return new(Number(Field(style, "size")) is >= 0.75 and <= 2 and var size ? size : null,
            shape is "pill" or "rounded" or "square" ? shape : null,
            Color(Field(style, "background"), 8), Color(Field(style, "textColor"), 6), Color(Field(style, "borderColor"), 8),
            Number(Field(style, "borderWidth")) is >= 0 and <= 3 and var border && border == Math.Truncate(border) ? border : null,
            weight, Boolean(Field(style, "uppercase")), Boolean(Field(style, "shadow")));
    }

    private static CardOverlayPosition? ParsePosition(string? value) => value switch
    {
        "top-left" => CardOverlayPosition.TopLeft, "bottom-left" => CardOverlayPosition.BottomLeft,
        "bottom-right" => CardOverlayPosition.BottomRight, "left-edge" => CardOverlayPosition.LeftEdge,
        "right-edge" or "top-right" => CardOverlayPosition.RightEdge, _ => null,
    };

    private static JsonDocument? DecodeLegacy(JsonElement raw)
    {
        if (Text(raw) is not { Length: > 0 } text) return null;
        try { return JsonDocument.Parse(text); }
        catch (JsonException) { return null; }
    }

    private static JsonElement Setting(JsonElement response, string key) =>
        Entries(Field(response, "items")).Where(item => Text(Field(item, "key")) == key)
            .Select(item => Field(item, "value")).FirstOrDefault();

    private static bool IsSet(JsonElement value) => value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined);
    private static JsonElement Field(JsonElement value, string name) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var field) ? field : default;
    private static IEnumerable<JsonElement> Entries(JsonElement value) =>
        value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];
    private static string? Text(JsonElement value) => value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    private static bool? Boolean(JsonElement value) => value.ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => null };
    private static double? Number(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) ? number : null;
    private static int? Integer(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;
    private static string? Color(JsonElement value, int digits) => Text(value) is { } color && color.Length == digits + 1
        && color[0] == '#' && color.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0 ? color : null;
    private static bool IsImageRef(string? value) => value is { Length: 69 } && value.EndsWith(".webp", StringComparison.Ordinal)
        && value.AsSpan(0, 64).IndexOfAnyExcept("0123456789abcdef") < 0;
}
