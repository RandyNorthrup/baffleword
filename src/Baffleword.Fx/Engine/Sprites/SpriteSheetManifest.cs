// <copyright file="SpriteSheetManifest.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using SkiaSharp;

/// <summary>
/// The JSON manifest that ships next to every sprite-sheet PNG, in the art pipeline's snake_case format: the pilot's
/// keys (<c>frame_width</c>, <c>frame_count</c>, <c>columns</c>, <c>fps</c>, <c>loop</c>, <c>anchor</c>,
/// <c>tile_size_px</c>, <c>tile_rect</c>, ...) and the wave sheets' (<c>pivot</c>, <c>frame_durations_ms</c>,
/// <c>segments</c>, <c>impact_frame</c>, <c>release_frame</c>, <c>idle_frame</c>, <c>idle_hold_ms</c>,
/// <c>static</c>, <c>layer</c>, <c>letter_ink</c>, and the hand-off of a released subject: <c>release_offset_px</c>,
/// <c>release_scale</c>, <c>release_spin_frame</c>). Frames are laid out row-major. Keys a sheet adds for its own
/// tools are allowed and ignored. Source-generated deserialization assigns every init-only property, so optional fields
/// carry no initializers; absent ones read as <see langword="null"/>, empty or zero.
/// </summary>
/// <remarks>
/// The manifests number frames from 1 (<c>impact_frame</c>, <c>release_frame</c>, <c>idle_frame</c>,
/// <c>release_spin_frame</c>). Their <c>segments</c> come in either base: a manifest whose segments start a range at 0
/// counts from 0, and one that ends a range on the frame count, or any other, counts from 1. Every frame this type
/// returns is zero-based.
/// </remarks>
public sealed record SpriteSheetManifest
{
    /// <summary>The only supported frame order.</summary>
    public const string RowMajorOrder = "row-major";

    /// <summary>The layer of a tile skin, drawn under the tile's letter.</summary>
    public const string UnderLetterLayer = "under_letter";

    /// <summary>The longest a frame may last, or an idle frame be held, in milliseconds.</summary>
    public const float MaximumFrameMs = 60_000f;

    /// <summary>The bytes one decoded pixel takes (RGBA).</summary>
    public const int BytesPerPixel = 4;

    /// <summary>Gets the effect name, if given.</summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets the sheet image file name, relative to the manifest: the whole grid. A trimmed sheet names its pages in
    /// <see cref="Atlas"/> instead.
    /// </summary>
    public string? Image { get; init; }

    /// <summary>
    /// Gets where a trimmed sheet's frames are (the art pipeline's <c>build_sprites.py</c>), or <see langword="null"/>
    /// for a grid sheet whose <see cref="Image"/> holds every frame.
    /// </summary>
    public SpriteAtlas? Atlas { get; init; }

    /// <summary>
    /// Gets the sheet's enraged aura (a boss's phase-2 glow, derived by the art pipeline), or <see langword="null"/>.
    /// </summary>
    public SpriteAura? Aura { get; init; }

    /// <summary>
    /// Gets the pack the sheet loads with (<see cref="SpriteLibrary.Acquire"/>), or <see langword="null"/> for a sheet
    /// that is always loaded.
    /// </summary>
    public string? Pack { get; init; }

    /// <summary>Gets the frame width in pixels.</summary>
    public required int FrameWidth { get; init; }

    /// <summary>Gets the frame height in pixels.</summary>
    public required int FrameHeight { get; init; }

    /// <summary>Gets the number of frames.</summary>
    public required int FrameCount { get; init; }

    /// <summary>Gets the number of frame columns in the sheet.</summary>
    public required int Columns { get; init; }

    /// <summary>Gets the number of frame rows in the sheet; derived from the frame count when absent.</summary>
    public int Rows { get; init; }

    /// <summary>Gets the frame order; only <see cref="RowMajorOrder"/> (the default when absent) is supported.</summary>
    public string? Order { get; init; }

    /// <summary>Gets the playback rate in frames per second; 0 for a still atlas (icons) that never plays.</summary>
    public required float Fps { get; init; }

    /// <summary>Gets a value indicating whether playback loops.</summary>
    [JsonPropertyName("loop")]
    public bool IsLooping { get; init; }

    /// <summary>Gets the frame pixel placed on the target point; the frame center when absent.</summary>
    public SpriteAnchor? Anchor { get; init; }

    /// <summary>
    /// Gets the raw <c>pivot</c>: <c>[x, y]</c> or <c>{ "x": .., "y": .. }</c>, the frame pixel a sheet that moves (a
    /// creature, a swing) is placed and turned on; it takes precedence over the anchor. Read it as <see cref="Pivot"/>.
    /// </summary>
    [JsonPropertyName("pivot")]
    public JsonElement? PivotValue { get; init; }

    /// <summary>
    /// Gets the tile edge the art was drawn for, as the JSON gives it: absent or <c>null</c> for art drawn to no tile (the
    /// Anchor's border round the whole board). Read it as <see cref="TileSizePx"/>.
    /// </summary>
    [JsonPropertyName("tile_size_px")]
    public float? TileSizePxValue { get; init; }

    /// <summary>Gets the tile edge the art was drawn for; frames scale by on-screen tile / this; 0 for none.</summary>
    [JsonIgnore]
    public float TileSizePx => TileSizePxValue ?? 0f;

    /// <summary>
    /// Gets where the tile sits inside a frame, as [x, y, width, height]; empty when absent or null. It may reach outside
    /// the frame (a corner badge's frame is smaller than its tile).
    /// </summary>
    [JsonConverter(typeof(NumberListConverter))]
    public ImmutableArray<float> TileRect { get; init; }

    /// <summary>Gets the suggested playback duration in milliseconds.</summary>
    public float SuggestedDurationMs { get; init; }

    /// <summary>Gets each frame's own duration in milliseconds, in frame order; empty when every frame lasts 1/fps.</summary>
    [JsonConverter(typeof(NumberListConverter))]
    public ImmutableArray<float> FrameDurationsMs { get; init; }

    /// <summary>Gets the named frame ranges (<c>[first, last]</c>, inclusive, in the manifest's own base).</summary>
    public ImmutableDictionary<string, ImmutableArray<int>>? Segments { get; init; }

    /// <summary>Gets the frame of a hit or landing, counted from 1; 0 when absent.</summary>
    public int ImpactFrame { get; init; }

    /// <summary>
    /// Gets the last frame that draws the subject the sheet hands to the engine (a coin flies off as it ends), from 1; 0
    /// when absent.
    /// </summary>
    public int ReleaseFrame { get; init; }

    /// <summary>Gets the frame held between plays of an idle cycle, counted from 1; 0 when absent.</summary>
    public int IdleFrame { get; init; }

    /// <summary>Gets how long the idle frame is held between plays, in milliseconds; 0 when the cycle doesn't hold.</summary>
    public float IdleHoldMs { get; init; }

    /// <summary>
    /// Gets where the released subject (a coin) is at the release frame, as [x, y] art pixels from the anchor; empty when
    /// absent. Read it as <see cref="ReleaseOffset"/>.
    /// </summary>
    [JsonConverter(typeof(NumberListConverter))]
    public ImmutableArray<float> ReleaseOffsetPx { get; init; }

    /// <summary>Gets the scale the released subject is drawn at as it leaves, against its own sheet's size; 0 when absent.</summary>
    public float ReleaseScale { get; init; }

    /// <summary>
    /// Gets the frame of the released subject's own sheet (counted from 1) that matches it at the release frame, so its
    /// motion carries on without a jump; 0 when absent.
    /// </summary>
    public int ReleaseSpinFrame { get; init; }

    /// <summary>Gets a value indicating whether the sheet is a still image (one state, never played).</summary>
    [JsonPropertyName("static")]
    public bool IsStatic { get; init; }

    /// <summary>Gets the layer the sheet is drawn in: <see cref="UnderLetterLayer"/> for a tile skin, else above.</summary>
    public string? Layer { get; init; }

    /// <summary>Gets the color, as <c>#RRGGBB</c>, a letter drawn over a tile skin should use.</summary>
    public string? LetterInk { get; init; }

    /// <summary>Gets a value indicating whether the clip may also play backwards (for example "cut").</summary>
    [JsonPropertyName("reversible")]
    public bool IsReversible { get; init; }

    /// <summary>Gets the artist's notes.</summary>
    public string? Notes { get; init; }

    /// <summary>Gets the source the sheet was produced from.</summary>
    public string? Source { get; init; }

    /// <summary>Gets the anchor pixel, defaulting to the frame center.</summary>
    [JsonIgnore]
    public SKPoint AnchorPoint => Anchor is null ? new SKPoint(FrameWidth / 2f, FrameHeight / 2f) : new SKPoint(Anchor.X, Anchor.Y);

    /// <summary>Gets the pivot pixel, or <see langword="null"/> when the manifest has none (or it can't be read).</summary>
    [JsonIgnore]
    public SKPoint? Pivot => ReadPoint(PivotValue);

    /// <summary>Gets the released subject's offset from the anchor at the release frame, in art pixels; zero when absent.</summary>
    [JsonIgnore]
    public SKPoint ReleaseOffset => !ReleaseOffsetPx.IsDefaultOrEmpty && ReleaseOffsetPx.Length == 2 ? new SKPoint(ReleaseOffsetPx[0], ReleaseOffsetPx[1]) : SKPoint.Empty;

    /// <summary>Gets the pixel placed on the target point: the pivot when there is one, else the anchor.</summary>
    [JsonIgnore]
    public SKPoint PlacementPoint => Pivot ?? AnchorPoint;

    /// <summary>
    /// Gets the memory the sheet's pixels take decoded, as RGBA: its pages', or its grid image's.
    /// </summary>
    [JsonIgnore]
    public long DecodedBytes => (Atlas is { Pages.IsDefaultOrEmpty: false } atlas
        ? atlas.Pages.Sum(page => (long)page.Width * page.Height * BytesPerPixel)
        : (long)Columns * FrameWidth * SheetRows * FrameHeight * BytesPerPixel)
        + (Aura?.Atlas is { Pages.IsDefaultOrEmpty: false } glow ? glow.Pages.Sum(page => (long)page.Width * page.Height * BytesPerPixel) : 0);

    /// <summary>Gets the number of rows the frames need.</summary>
    [JsonIgnore]
    public int RowsNeeded => Columns > 0 ? (FrameCount + Columns - 1) / Columns : 0;

    /// <summary>Gets the number of rows the sheet has: <see cref="Rows"/>, or the rows the frames need when absent.</summary>
    [JsonIgnore]
    public int SheetRows => Rows > 0 ? Rows : RowsNeeded;

    /// <summary>Gets a value indicating whether the sheet never plays: static, or a still atlas with no rate.</summary>
    [JsonIgnore]
    public bool IsStill => IsStatic || (Fps <= 0f && FrameDurationsMs.IsDefaultOrEmpty);

    /// <summary>Gets a value indicating whether the sheet is a tile skin drawn under the letter.</summary>
    [JsonIgnore]
    public bool IsUnderLetter => string.Equals(Layer, UnderLetterLayer, StringComparison.Ordinal);

    /// <summary>Gets the letter color over a tile skin, or <see langword="null"/>.</summary>
    [JsonIgnore]
    public SKColor? LetterInkColor => LetterInk is not null && SKColor.TryParse(LetterInk, out SKColor color) ? color : null;

    /// <summary>Gets a value indicating whether the manifest's segments count frames from 0.</summary>
    [JsonIgnore]
    public bool SegmentsAreZeroBased => Segments is not null && Segments.Values.Any(range => range.Length == 2 && range[0] == 0);

    /// <summary>
    /// Parses and validates a manifest.
    /// </summary>
    /// <param name="json">The manifest JSON.</param>
    /// <returns>The manifest.</returns>
    /// <exception cref="InvalidDataException">The JSON is malformed or describes an invalid sheet; the message lists every problem.</exception>
    public static SpriteSheetManifest Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        SpriteSheetManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize(json, SpriteSheetJsonContext.Default.SpriteSheetManifest);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid sprite-sheet manifest: {ex.Message}", ex);
        }

        if (manifest is null)
        {
            throw new InvalidDataException("Invalid sprite-sheet manifest: empty document.");
        }

        manifest.Validate();
        return manifest;
    }

    /// <summary>
    /// Gets the manifest the aura's masks are drawn with: their atlas and frame box, at half the sheet's tile size, the
    /// sheet's placement point moved into the padded, halved box, so a mask drawn at the same target and tile size as
    /// its frame lies exactly behind it.
    /// </summary>
    /// <returns>The aura's manifest, or <see langword="null"/> for a sheet without one.</returns>
    public SpriteSheetManifest? AuraManifest()
    {
        if (Aura is not { Atlas: { } atlas, Scale: > 0 } aura)
        {
            return null;
        }

        SKPoint point = PlacementPoint;
        return new SpriteSheetManifest
        {
            Name = Name + "_aura",
            Atlas = atlas,
            Pack = Pack,
            FrameWidth = aura.FrameWidth,
            FrameHeight = aura.FrameHeight,
            FrameCount = FrameCount,
            Columns = Columns,
            Rows = Rows,
            Fps = Fps,
            IsLooping = IsLooping,
            FrameDurationsMs = FrameDurationsMs,
            Segments = Segments,
            Anchor = new SpriteAnchor((point.X + aura.PadPx) / aura.Scale, (point.Y + aura.PadPx) / aura.Scale, "aura"),
            TileSizePxValue = TileSizePxValue is { } tile ? tile / aura.Scale : null,
        };
    }

    /// <summary>
    /// Checks that the manifest describes a usable sheet.
    /// </summary>
    /// <exception cref="InvalidDataException">A field is out of range or inconsistent; the message lists every problem.</exception>
    public void Validate()
    {
        IReadOnlyList<string> problems = Problems();
        if (problems.Count > 0)
        {
            throw new InvalidDataException($"Invalid sprite-sheet manifest '{Name}': {string.Join("; ", problems)}.");
        }
    }

    /// <summary>
    /// Lists every problem with the manifest.
    /// </summary>
    /// <returns>The problems; empty when the manifest is usable.</returns>
    public IReadOnlyList<string> Problems()
    {
        List<string> problems = [];
        void Require(bool condition, string message)
        {
            if (!condition)
            {
                problems.Add(message);
            }
        }

        Require(Atlas is not null || !string.IsNullOrWhiteSpace(Image), "image (or atlas) is required");
        Require(FrameWidth > 0 && FrameHeight > 0, "frame_width and frame_height must be positive");
        Require(FrameCount > 0, "frame_count must be positive");
        Require(Columns > 0, "columns must be positive");
        Require(Rows == 0 || Rows >= RowsNeeded, "rows is too small for frame_count");
        Require(Fps >= 0f && float.IsFinite(Fps), "fps must not be negative");
        Require(string.IsNullOrEmpty(Order) || string.Equals(Order, RowMajorOrder, StringComparison.Ordinal), "only row-major order is supported");
        Require(TileSizePx >= 0f, "tile_size_px must not be negative");
        Require(TileRect.IsDefaultOrEmpty || (TileRect.Length == 4 && TileRect[2] > 0f && TileRect[3] > 0f), "tile_rect must be [x, y, width, height] with a positive size");
        Require(PivotValue is null || Pivot is not null, "pivot must be [x, y] or { \"x\": .., \"y\": .. }");
        Require(
            FrameDurationsMs.IsDefaultOrEmpty || (FrameDurationsMs.Length == FrameCount && FrameDurationsMs.All(ms => ms > 0f && ms <= MaximumFrameMs)),
            string.Create(CultureInfo.InvariantCulture, $"frame_durations_ms must give all {FrameCount} frames a positive duration of at most {MaximumFrameMs} ms"));
        foreach ((string name, ImmutableArray<int> range) in Segments ?? ImmutableDictionary<string, ImmutableArray<int>>.Empty)
        {
            int offset = SegmentsAreZeroBased ? 0 : 1;
            Require(
                range.Length == 2 && range[0] <= range[1] && range[0] - offset >= 0 && range[1] - offset < FrameCount,
                $"segment '{name}' must be [first, last] inside the frames");
        }

        CheckMarker(ImpactFrame, "impact_frame", problems);
        CheckMarker(ReleaseFrame, "release_frame", problems);
        CheckMarker(IdleFrame, "idle_frame", problems);
        Require(IdleHoldMs >= 0f && IdleHoldMs <= MaximumFrameMs, string.Create(CultureInfo.InvariantCulture, $"idle_hold_ms must be from 0 to {MaximumFrameMs}"));
        Require(ReleaseOffsetPx.IsDefaultOrEmpty || (ReleaseOffsetPx.Length == 2 && ReleaseOffsetPx.All(float.IsFinite)), "release_offset_px must be [x, y]");
        Require(ReleaseScale >= 0f && float.IsFinite(ReleaseScale), "release_scale must not be negative");
        Require(ReleaseSpinFrame >= 0, "release_spin_frame must not be negative");
        Require(Layer is null || IsUnderLetter, $"layer must be '{UnderLetterLayer}' or absent");
        Require(LetterInk is null || (LetterInk.Length == 7 && LetterInk[0] == '#' && LetterInkColor is not null), "letter_ink must be #RRGGBB");
        Require(Pack is null || (Pack.Length > 0 && Pack.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')), "pack must be lower-case letters, digits and hyphens");
        if (Atlas is not null && FrameWidth > 0 && FrameHeight > 0 && FrameCount > 0)
        {
            problems.AddRange(Atlas.Problems(FrameWidth, FrameHeight, FrameCount));
        }

        return problems;
    }

    /// <summary>
    /// Gets a named segment's frames.
    /// </summary>
    /// <param name="name">The segment's name.</param>
    /// <returns>Its first and last frame, zero-based and inclusive.</returns>
    /// <exception cref="KeyNotFoundException">The manifest has no segment of that name.</exception>
    public (int First, int Last) SegmentFrames(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (Segments is null || !Segments.TryGetValue(name, out ImmutableArray<int> range) || range.Length != 2)
        {
            throw new KeyNotFoundException($"Sprite sheet '{Name}' has no segment '{name}'.");
        }

        int offset = SegmentsAreZeroBased ? 0 : 1;
        return (range[0] - offset, range[1] - offset);
    }

    /// <summary>
    /// Gets the duration of one frame.
    /// </summary>
    /// <param name="frame">The zero-based frame.</param>
    /// <returns>Its <c>frame_durations_ms</c> entry, else 1/fps; zero for a still sheet.</returns>
    public TimeSpan FrameDuration(int frame)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, FrameCount);
        if (!FrameDurationsMs.IsDefaultOrEmpty)
        {
            return TimeSpan.FromMilliseconds(FrameDurationsMs[frame]);
        }

        return Fps > 0f ? TimeSpan.FromTicks((long)Math.Round(TimeSpan.TicksPerSecond / (double)Fps)) : TimeSpan.Zero;
    }

    private static SKPoint? ReadPoint(JsonElement? value)
    {
        if (value is not { } element)
        {
            return null;
        }

        if (element.ValueKind == JsonValueKind.Array && element.GetArrayLength() == 2
            && element[0].TryGetSingle(out float x) && element[1].TryGetSingle(out float y))
        {
            return new SKPoint(x, y);
        }

        if (element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty("x", out JsonElement px) && px.TryGetSingle(out float ox)
            && element.TryGetProperty("y", out JsonElement py) && py.TryGetSingle(out float oy))
        {
            return new SKPoint(ox, oy);
        }

        return null;
    }

    private void CheckMarker(int frame, string key, List<string> problems)
    {
        if (frame < 0 || frame > FrameCount)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{key} must be a frame from 1 to {FrameCount}"));
        }
    }
}
