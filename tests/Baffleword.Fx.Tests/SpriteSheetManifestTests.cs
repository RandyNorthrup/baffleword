// <copyright file="SpriteSheetManifestTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// The wave sprite format. Every shipped sheet's manifest reads with the keys it uses; pivots read as an array
/// or an object; segments read in either base; frames last their own durations or 1/fps; still sheets are static or
/// atlases with no rate; a tile rectangle may be absent or reach outside its frame; extra keys are ignored; and a broken
/// manifest is refused with every problem named at once.
/// </summary>
public sealed class SpriteSheetManifestTests
{
    private const string Base = """ "image": "a.png", "frame_width": 64, "frame_height": 64, "columns": 4""";

    [Theory]
    [InlineData(FxSpriteNames.GoldShimmer, 12, 12f, true)]
    [InlineData(FxSpriteNames.GoldBurst, 16, 20f, false)]
    [InlineData(FxSpriteNames.WildcardSwirl, 24, 10f, true)]
    [InlineData(FxSpriteNames.WildcardReveal, 16, 16f, false)]
    [InlineData(FxSpriteNames.CoinSpin, 16, 16f, true)]
    [InlineData(FxSpriteNames.CoinCollect, 18, 20f, false)]
    public void EveryShippedSheet_Reads_WithItsFramesRateAndLoop(string name, int frames, float fps, bool loops)
    {
        SpriteSheetManifest manifest = ShippedSprites.Manifest(name);

        manifest.Name.Should().Be(name);
        (manifest.FrameCount, manifest.Fps, manifest.IsLooping).Should().Be((frames, fps, loops));
        manifest.Problems().Should().BeEmpty();
        manifest.TileSizePx.Should().Be(192f);
    }

    [Fact]
    public void TheGoldSkin_IsDrawnUnderTheLetter_InItsInk_AndHoldsItsIdleFrame()
    {
        SpriteSheetManifest shimmer = ShippedSprites.Manifest(FxSpriteNames.GoldShimmer);

        shimmer.IsUnderLetter.Should().BeTrue();
        shimmer.LetterInkColor.Should().Be(new SKColor(0x3A, 0x23, 0x06));
        (shimmer.IdleFrame, shimmer.IdleHoldMs).Should().Be((12, 1500f));
        shimmer.TileRect.Should().Equal(32f, 32f, 192f, 192f);
        ShippedSprites.Manifest(FxSpriteNames.GoldBurst).IsUnderLetter.Should().BeFalse("a burst plays above the tiles");
    }

    [Fact]
    public void TheCoinCollect_ReleasesItsCoinOnFrame7_FromATileRectOutsideItsFrame()
    {
        SpriteSheetManifest collect = ShippedSprites.Manifest(FxSpriteNames.CoinCollect);

        collect.ReleaseFrame.Should().Be(7);
        collect.ImpactFrame.Should().Be(0, "it has no impact frame");
        collect.PlacementPoint.Should().Be(new SKPoint(128f, 140f), "its anchor is the coin's center");
        collect.TileRect.Should().Equal(-37f, 113f, 192f, 192f);
        ShippedSprites.Manifest(FxSpriteNames.CoinSpin).TileRect[0].Should().BeNegative();
    }

    [Fact]
    public void TheCoinCollect_HandsItsCoinOver_WhereAndAsItIsAtTheReleaseFrame()
    {
        SpriteSheetManifest collect = ShippedSprites.Manifest(FxSpriteNames.CoinCollect);

        collect.ReleaseOffset.Should().Be(new SKPoint(0f, -50f), "the coin has popped 50 art pixels up off its rest spot");
        collect.ReleaseScale.Should().Be(1.25f);
        collect.ReleaseSpinFrame.Should().Be(14, "coin_spin_loop's frame 14 matches the coin at the release frame");
        ShippedSprites.Manifest(FxSpriteNames.GoldBurst).ReleaseOffset.Should().Be(SKPoint.Empty, "a sheet that releases nothing has no offset");
    }

    [Theory]
    [InlineData(""" "tile_rect": [0, "left", 192, 192] """)]
    [InlineData(""" "frame_durations_ms": [100, null, 100, 100] """)]
    [InlineData(""" "release_offset_px": [0, 1e39] """)]
    public void AListHoldingSomethingOtherThanANumber_IsRefusedAsAnInvalidManifest(string field)
    {
        Action parse = () => Parse(""" "frame_count": 4, "fps": 10, """ + field);

        parse.Should().Throw<InvalidDataException>().Which.Message.Should().Contain("Expected a list of numbers");
    }

    [Fact]
    public void APivot_ReadsAsAnArrayOrAnObject_AndTakesPrecedenceOverTheAnchor()
    {
        SpriteSheetManifest array = Parse(""" "frame_count": 4, "fps": 10, "anchor": { "x": 32, "y": 32, "kind": "tile_center" }, "pivot": [183.0, 76.0] """);
        SpriteSheetManifest obj = Parse(""" "frame_count": 4, "fps": 10, "pivot": { "x": 303.0, "y": 232.0, "kind": "footprint_center" } """);
        SpriteSheetManifest none = Parse(""" "frame_count": 4, "fps": 10, "anchor": { "x": 10, "y": 20, "kind": "tile_center" } """);

        array.Pivot.Should().Be(new SKPoint(183f, 76f));
        array.PlacementPoint.Should().Be(new SKPoint(183f, 76f));
        obj.Pivot.Should().Be(new SKPoint(303f, 232f));
        none.Pivot.Should().BeNull();
        none.PlacementPoint.Should().Be(new SKPoint(10f, 20f));
    }

    [Fact]
    public void Segments_AreReadInEitherBase()
    {
        // pinata_hit counts from 0; dragon_inhale from 1 (its release segment ends on the frame count).
        SpriteSheetManifest zero = Parse(""" "frame_count": 36, "fps": 20, "segments": { "hit1": [0, 11], "hit2": [12, 23], "hit3": [24, 35] } """);
        SpriteSheetManifest one = Parse(""" "frame_count": 10, "fps": 12, "segments": { "windup": [1, 5], "hold_loop": [6, 9], "release": [10, 10] } """);

        zero.SegmentsAreZeroBased.Should().BeTrue();
        zero.SegmentFrames("hit2").Should().Be((12, 23));
        one.SegmentsAreZeroBased.Should().BeFalse();
        one.SegmentFrames("windup").Should().Be((0, 4));
        one.SegmentFrames("release").Should().Be((9, 9));
        FluentActions.Invoking(() => one.SegmentFrames("roar")).Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void Frames_LastTheirOwnDurations_OrOneOverTheRate()
    {
        SpriteSheetManifest timed = Parse(""" "frame_count": 4, "fps": 12, "frame_durations_ms": [250, 160, 110, 120] """);
        SpriteSheetManifest paced = Parse(""" "frame_count": 4, "fps": 20 """);

        timed.FrameDuration(0).Should().Be(TimeSpan.FromMilliseconds(250));
        timed.FrameDuration(3).Should().Be(TimeSpan.FromMilliseconds(120));
        paced.FrameDuration(2).Should().Be(TimeSpan.FromMilliseconds(50));
    }

    [Fact]
    public void ANullTileSize_ReadsAsArtDrawnToNoTile()
    {
        // The Anchor's chain border is drawn round the whole board, so its source gives no tile size: null, not a number.
        SpriteSheetManifest border = Parse(""" "frame_count": 4, "fps": 8, "tile_size_px": null, "tile_rect": null """);
        SpriteSheetManifest tile = Parse(""" "frame_count": 4, "fps": 8, "tile_size_px": 192 """);

        (border.TileSizePx, border.TileRect.IsDefaultOrEmpty).Should().Be((0f, true));
        tile.TileSizePx.Should().Be(192f);
    }

    [Fact]
    public void AStillSheet_IsStatic_OrAnAtlasWithNoRate()
    {
        Parse(""" "frame_count": 1, "fps": 1, "static": true """).IsStill.Should().BeTrue();
        SpriteSheetManifest atlas = Parse(""" "frame_count": 22, "fps": 0, "icons": [{ "frame": 1, "name": "slow_mo", "file": "slow_mo.png" }] """);
        atlas.IsStill.Should().BeTrue("an icon atlas never plays");
        atlas.FrameDuration(0).Should().Be(TimeSpan.Zero);
        Parse(""" "frame_count": 4, "fps": 12 """).IsStill.Should().BeFalse();
    }

    [Fact]
    public void ATileRect_MayBeNull_OrReachOutsideTheFrame_AndExtraKeysAreIgnored()
    {
        Parse(""" "frame_count": 4, "fps": 10, "tile_rect": null, "footprint": { "tiles": [2, 2] } """).TileRect.IsDefaultOrEmpty.Should().BeTrue();
        Parse(""" "frame_count": 4, "fps": 10, "tile_rect": [-24, -7, 192, 192], "suggested_placement": { "x": 1 } """).TileRect.Should().Equal(-24f, -7f, 192f, 192f);
    }

    [Fact]
    public void ABrokenManifest_IsRefused_NamingEveryProblemAtOnce()
    {
        string json = "{" + Base + """
            , "frame_count": 4, "fps": 10, "frame_durations_ms": [100, 100], "segments": { "late": [3, 9] },
            "impact_frame": 7, "idle_hold_ms": -5, "layer": "over_letter", "letter_ink": "gold", "pivot": "middle",
            "tile_rect": [0, 0, 0, 192], "release_offset_px": [0, -50, 3], "release_scale": -1, "release_spin_frame": -2 }
            """;

        Action parse = () => SpriteSheetManifest.Parse(json);

        parse.Should().Throw<InvalidDataException>().Which.Message.Should().ContainAll(
            "frame_durations_ms must give all 4 frames a positive duration",
            "segment 'late' must be [first, last] inside the frames",
            "impact_frame must be a frame from 1 to 4",
            "idle_hold_ms must be from 0 to 60000",
            "layer must be 'under_letter' or absent",
            "letter_ink must be #RRGGBB",
            "pivot must be [x, y]",
            "tile_rect must be [x, y, width, height] with a positive size",
            "release_offset_px must be [x, y]",
            "release_scale must not be negative",
            "release_spin_frame must not be negative");
    }

    [Fact]
    public void AFrameOrHoldLongerThanAMinute_IsRefused()
    {
        Action longFrame = () => Parse(""" "frame_count": 2, "fps": 10, "frame_durations_ms": [100, 60001] """);
        Action longHold = () => Parse(""" "frame_count": 2, "fps": 10, "idle_hold_ms": 1e15 """);

        longFrame.Should().Throw<InvalidDataException>().Which.Message.Should().Contain("a positive duration of at most 60000 ms");
        longHold.Should().Throw<InvalidDataException>().Which.Message.Should().Contain("idle_hold_ms must be from 0 to 60000");
        Parse(""" "frame_count": 2, "fps": 10, "frame_durations_ms": [100, 60000], "idle_hold_ms": 60000 """).Problems().Should().BeEmpty();
    }

    private static SpriteSheetManifest Parse(string fields) => SpriteSheetManifest.Parse("{" + Base + "," + fields + "}");
}
