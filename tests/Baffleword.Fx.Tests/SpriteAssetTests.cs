// <copyright file="SpriteAssetTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using System.Collections.Immutable;
using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// The shipped arcade art. Every sheet M6 uses loads into the sprite library without a problem (its image is
/// exactly its manifest's grid), and every icon the HUD draws decodes as a 256 px square with transparency. A damaged
/// sheet (an image that won't decode, a manifest the reader can't take) is left out with the reason, never failing the
/// rest. The larger sheets ship as trimmed WebP pages naming their sources, and the ice's three
/// stages tell their layers apart by their cracks, in grayscale. The tile sheets are
/// always loaded, the weather's bands and ripples come in the Storm pack, the sheets that flash name their calm segment,
/// and the weather's six icons ship beside the consumables'. the chains, the Anchor's
/// border and the sweeps ship in their own packs, the chains' break names its calm segment, and the five new consumables'
/// icons and the board turn's ship with the rest.
/// </summary>
public sealed class SpriteAssetTests
{
    private static readonly string[] _icons =
    [
        "slow_mo", "clock_freeze", "shake", "hint", "plus_15s_no_text", "slot_empty", "slot_selected", "count_badge", "coin", "torch", "shears", "defuse", "pump",
        "weather_golden_hour", "weather_blizzard", "weather_eruption", "weather_thunderstorm", "weather_wind_gust", "weather_flood",
        "anchor", "wild", "swap", "hammer", "lightning_rod", "weather_board_turn", "extra_life",
    ];

    // The sheets, built by tools/art-pipeline/build_sprites.py.
    private static readonly string[] _m7Sheets =
        ["ice_crack_1", "ice_crack_2", "ice_crack_3", "ice_shatter", "ice_melt", "vine_overgrow", "vine_cut_retract", "clock_tick_loop", "clock_bonus", "gem_shatter"];

    // The sheets, the tiles' and the
    // weather's one-shots, always loaded, then the Storm pack's.
    private static readonly string[] _weatherSheets =
    [
        "bomb_fuse_loop", "bomb_defuse", "bomb_explosion", "lava_flow_loop", "dragon_burning_tile_loop", "burn_to_ash", "ash_tile",
        "opal_prism_loop", "opal_use", "pearl_skin_loop", "pearl_use", "lightning_charged_loop", "lightning_strike", "frost_bloom",
        "lava_bomb_loop",
    ];

    private static readonly string[] _stormPack = ["storm_cloud_loop", "wind_streaks_loop", "water_ripple"];

    // The sheets, each in the pack loaded
    // with what draws it: the Locked tile's chains, and each consumable's own sheets.
    private static readonly (string Sheet, string Pack)[] _trickSheets =
    [
        ("chain_lock_loop", "tricks"), ("chain_break", "tricks"), ("anchor_chain_hold_loop", "anchor"),
        ("torch_flame_wall", "torch"), ("shears_snip", "shears"), ("hammer_smash", "hammer"),
    ];

    // The sheets whose frames flash, each with the calm segment the flash scheduler plays when it refuses the flash.
    private static readonly string[] _flashing = ["bomb_explosion", "lightning_strike", "opal_use", "chain_break"];

    // Each boss's sheets (bosses/art/sprites-manifest.json) ship in its own pack, loaded with its boss level
    // alone: placed by its pivot (a stander by its ground point, the Thunderbird, a flyer, by its body point), with its
    // enraged aura behind every sheet but the enraged one, the aura's masks counted in the memory the pack takes.
    [Theory]
    [InlineData("boss-mole-king", "mole_king", "ground_center")]
    [InlineData("boss-ice-dragon", "ice_dragon", "ground_center")]
    [InlineData("boss-fire-dragon", "dragon", "footprint_center")]
    [InlineData("boss-thunderbird", "thunderbird", "body_center")]
    public void EachBossesSheets_ShipInItsOwnPack_PlacedByItsPivot_WithItsAuraBehindEverySheetButTheEnragedOne(string pack, string prefix, string pivot)
    {
        using SpriteLibrary library = SpriteLibrary.LoadFolder(ShippedSprites.SheetsFolder, out IReadOnlyList<string> problems);
        string[] others = [.. library.Packs.Where(name => name.StartsWith("boss-", StringComparison.Ordinal) && name != pack)];

        using SpritePackLease lease = library.Acquire([pack], out IReadOnlyList<string> loadProblems);

        (problems.Count, loadProblems.Count).Should().Be((0, 0));
        library.TryGet(prefix + "_idle_loop", out SpriteSheet? idle).Should().BeTrue();
        idle!.Manifest.PivotValue!.Value.GetProperty("kind").GetString().Should().Be(pivot);
        idle.Manifest.PlacementPoint.Should().Be(idle.Manifest.Pivot!.Value, "placed by its pivot");
        SpriteSheet aura = idle.Aura!;
        aura.Manifest.TileSizePx.Should().Be(idle.Manifest.TileSizePx / 2, "the masks are at half size");
        int pad = idle.Manifest.Aura!.PadPx;
        aura.Manifest.PlacementPoint.Should().Be(new SKPoint((idle.Manifest.PlacementPoint.X + pad) / 2, (idle.Manifest.PlacementPoint.Y + pad) / 2));
        idle.DecodedBytes.Should().BeGreaterThan(aura.DecodedBytes).And.BeGreaterThan(0);
        aura.DecodedBytes.Should().BeGreaterThan(0, "the aura's masks count in the pack's memory");
        string enragedName = prefix == "dragon" ? "fire_dragon_enraged" : prefix + "_enraged";
        library.TryGet(enragedName, out SpriteSheet? enraged).Should().BeTrue();
        enraged!.Aura.Should().BeNull("the enraged sheet has its glow baked in");
        library.PacksFor(library.LoadedNames().Where(name => name.StartsWith(prefix, StringComparison.Ordinal))).Should().Equal(pack);
        library.DecodedBytes.Should().BeLessThanOrEqualTo(library.BudgetBytes, "only this boss's pack is loaded beside the shared sheets");
        string[] loaded = [.. library.LoadedNames().Where(name => library.TryGet(name, out SpriteSheet? _))];
        others.Should().HaveCount(11);
        library.PacksFor(loaded).Should().NotIntersectWith(others, "only the current boss's pack is loaded");
    }

    [Fact]
    public void EveryShippedSheet_LoadsIntoTheLibrary_WithoutAProblem()
    {
        using SpriteLibrary library = SpriteLibrary.LoadFolder(ShippedSprites.SheetsFolder, out IReadOnlyList<string> problems);

        problems.Should().BeEmpty();
        library.LoadedNames().Should().BeEquivalentTo(
        [
            FxSpriteNames.GoldShimmer,
            FxSpriteNames.GoldBurst,
            FxSpriteNames.WildcardSwirl,
            FxSpriteNames.WildcardReveal,
            FxSpriteNames.CoinSpin,
            FxSpriteNames.CoinCollect,
            .. _m7Sheets,
            .. _weatherSheets,
        ]);
        string[] expectedPacks =
        [
            "anchor", "boss-alien-ufo", "boss-black-panther", "boss-fire-dragon", "boss-giant-octopus",
            "boss-glitch-virus", "boss-ice-dragon", "boss-jester-in-the-box", "boss-mole-king", "boss-sphinx",
            "boss-steampunk-robot", "boss-thunderbird", "boss-wizard", "hammer", "retro-tv",
            "revive", "shears", "storm", "torch", "tricks",
            "visitor-ants", "visitor-bats", "visitor-bone-wyrm", "visitor-dragon", "visitor-fairy",
            "visitor-frost-dragon", "visitor-golem", "visitor-mole", "visitor-monkey", "visitor-owl",
            "visitor-phoenix", "visitor-raccoon", "visitor-sandworm", "visitor-sloth", "visitor-snake",
            "visitor-spider", "visitor-storm-drake", "visitor-toucan", "visitor-void-dragon", "visitor-yeti"
        ];
        library.Packs.Should().Equal(expectedPacks);
        library.PacksFor([.. _weatherSheets, .. _stormPack]).Should().Equal("storm");
        _trickSheets.Should().AllSatisfy(sheet => library.PacksFor([sheet.Sheet]).Should().Equal([sheet.Pack], sheet.Sheet));
        foreach (string name in library.LoadedNames())
        {
            library.TryGet(name, out SpriteSheet? sheet).Should().BeTrue();
            if (sheet!.Manifest.Atlas is { } atlas)
            {
                sheet.PageCount.Should().Be(atlas.Pages.Length, name);
                atlas.Pages.Should().AllSatisfy(page => Math.Max(page.Width, page.Height).Should().BeLessThanOrEqualTo(SpriteAtlas.MaximumPageEdge, name));
                continue;
            }

            sheet.Image.Width.Should().Be(sheet.Manifest.Columns * sheet.Manifest.FrameWidth, name);
            sheet.Image.Height.Should().Be(sheet.Manifest.SheetRows * sheet.Manifest.FrameHeight, name);
        }
    }

    [Fact]
    public void LargerSheets_ShipAsTrimmedWebPPages_EachNamingItsSource_AndUnder50MB()
    {
        foreach (string name in (string[])[.. _m7Sheets, .. _weatherSheets, .. _stormPack])
        {
            string folder = Path.Combine(ShippedSprites.SheetsFolder, name);
            SpriteSheetManifest manifest = ShippedSprites.Manifest(name);
            manifest.Atlas.Should().NotBeNull(name);
            manifest.Image.Should().BeNull("a trimmed sheet names its pages, not a grid image");
            manifest.Pack.Should().Be(_stormPack.Contains(name) ? "storm" : null, $"{name}: the tiles are always loaded, the storm's bands with its level");
            foreach (SpriteAtlasPage page in manifest.Atlas.Pages)
            {
                byte[] bytes = File.ReadAllBytes(Path.Combine(folder, page.File));
                bytes.AsSpan(0, 4).ToArray().Should().Equal("RIFF"u8.ToArray(), page.File);
                bytes.AsSpan(8, 4).ToArray().Should().Equal("WEBP"u8.ToArray(), page.File);
                bytes.Length.Should().BeLessThan(50_000_000, page.File);
                System.Text.Encoding.UTF8.GetString(bytes).Should().Contain("from source sha256:", "each page names its source in its XMP");
            }

            Directory.GetFiles(folder).Select(Path.GetFileName).Should().BeEquivalentTo(
                [name + ".json", .. manifest.Atlas.Pages.Select(page => page.File)], "a sheet folder holds its manifest and its pages, nothing else");
        }
    }

    [Fact]
    public void TheSheetsThatFlash_NameTheirCalmSegment_AfterTheirFlash_AndNoOtherSheetDoes()
    {
        foreach (string name in (string[])[.. _m7Sheets, .. _weatherSheets, .. _stormPack])
        {
            SpriteSheetManifest manifest = ShippedSprites.Manifest(name);
            bool calm = manifest.Segments?.ContainsKey(FlashLimiter.CalmSegment) == true;
            calm.Should().Be(_flashing.Contains(name), name);
            if (calm)
            {
                (int first, int last) = manifest.SegmentFrames(FlashLimiter.CalmSegment);
                (first, last).Should().Be((6, manifest.FrameCount - 1), $"{name}'s calm segment plays its frames after the flash, to the end");
            }
        }
    }

    [Theory]
    [InlineData("ice_crack_1", "ice_crack_2")]
    [InlineData("ice_crack_2", "ice_crack_3")]
    [InlineData("ice_crack_1", "ice_crack_3")]
    public void TheIceStages_DifferByPattern_NotByColourAlone(string fewer, string more)
    {
        byte[] a = Greyscale(fewer);
        byte[] b = Greyscale(more);

        a.Should().HaveSameCount(b, "the stages share one frame size");
        double differing = a.Zip(b).Count(pair => Math.Abs(pair.First - pair.Second) > 24) / (double)a.Length;
        differing.Should().BeGreaterThan(0.02, $"{fewer} and {more} tell their layers apart in grayscale, by their cracks");
    }

    [Fact]
    public void EveryShippedIcon_IsA256PixelSquare_WithTransparency()
    {
        foreach (string icon in _icons)
        {
            using SKBitmap bitmap = SKBitmap.Decode(Path.Combine(ShippedSprites.IconsFolder, icon + ".png"));

            bitmap.Should().NotBeNull(icon);
            (bitmap.Width, bitmap.Height).Should().Be((256, 256), icon);
            bitmap.GetPixel(0, 0).Alpha.Should().Be(0, $"{icon} has a transparent corner");
        }
    }

    [Fact]
    public void ADamagedSheet_IsLeftOut_WithTheReason_AndTheRestLoad()
    {
        string folder = Path.Combine(Path.GetTempPath(), "baffleword-fx-tests", Guid.NewGuid().ToString("N"));
        string good = Path.Combine(folder, FxSpriteNames.CoinSpin);
        string bad = Path.Combine(folder, "broken");
        string garbled = Path.Combine(folder, "garbled");
        Directory.CreateDirectory(good);
        Directory.CreateDirectory(bad);
        Directory.CreateDirectory(garbled);
        try
        {
            foreach (string file in Directory.GetFiles(Path.Combine(ShippedSprites.SheetsFolder, FxSpriteNames.CoinSpin)))
            {
                File.Copy(file, Path.Combine(good, Path.GetFileName(file)));
            }

            File.WriteAllText(Path.Combine(bad, "broken.json"), """{ "image": "broken.png", "frame_width": 8, "frame_height": 8, "frame_count": 1, "columns": 1, "fps": 1 }""");
            File.WriteAllText(Path.Combine(bad, "broken.png"), "not a png");
            File.WriteAllText(Path.Combine(garbled, "garbled.json"), """{ "image": "garbled.png", "frame_width": 8, "frame_height": 8, "frame_count": 1, "columns": 1, "fps": 1, "tile_rect": [0, "top", 8, 8] }""");

            using SpriteLibrary library = SpriteLibrary.LoadFolder(folder, out IReadOnlyList<string> problems);

            library.LoadedNames().Should().Equal(FxSpriteNames.CoinSpin);
            problems.Should().HaveCount(2);
            problems[0].Should().StartWith("Sprite sheet 'broken' was left out");
            problems[1].Should().StartWith("Sprite sheet 'garbled' was left out", "a manifest the reader can't take is a problem like any other");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // A sheet's first frame placed in its cell, over mid gray, as luma: what a player who can't tell the colors apart sees.
    private static byte[] Greyscale(string name)
    {
        SpriteSheetManifest manifest = ShippedSprites.Manifest(name);
        ImmutableArray<int> frame = manifest.Atlas!.Frames[0];
        using SKBitmap page = SKBitmap.Decode(Path.Combine(ShippedSprites.SheetsFolder, name, manifest.Atlas.Pages[frame[0]].File));
        using var cell = new SKBitmap(new SKImageInfo(manifest.FrameWidth, manifest.FrameHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(cell))
        {
            canvas.Clear(new SKColor(128, 128, 128));
            canvas.DrawBitmap(page, SKRect.Create(frame[1], frame[2], frame[3], frame[4]), SKRect.Create(frame[5], frame[6], frame[3], frame[4]));
        }

        byte[] luma = new byte[cell.Width * cell.Height];
        for (int y = 0; y < cell.Height; y++)
        {
            for (int x = 0; x < cell.Width; x++)
            {
                SKColor c = cell.GetPixel(x, y);
                luma[(y * cell.Width) + x] = (byte)Math.Round((0.2126 * c.Red) + (0.7152 * c.Green) + (0.0722 * c.Blue));
            }
        }

        return luma;
    }
}
