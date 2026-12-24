// <copyright file="SpriteLibraryTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using System.Globalization;
using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// The engine: a trimmed sheet's frames, boxes on pages at their offsets, draw exactly where
/// their grid frames drew; an atlas that doesn't fit its frames or pages is refused, naming the problem; sheets in no
/// pack load at once and sheets in a pack only while a lease holds it, the last release freeing their images; a pack
/// that would take the decoded images past the budget, or that the library doesn't know, is refused with the reason, and
/// a page that can't be read costs only its sheet. The fixtures are drawn here: four frames of 16 × 16, each a colored
/// square somewhere in its frame.
/// </summary>
public sealed class SpriteLibraryTests : IDisposable
{
    private const int Frame = 16;

    private static readonly (int X, int Y, int Size, SKColor Color)[] _squares =
    [
        (2, 3, 6, SKColors.Red),
        (8, 1, 7, SKColors.Lime),
        (0, 9, 5, SKColors.Blue),
        (5, 5, 4, SKColors.Gold),
    ];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "baffleword-fx-tests", Guid.NewGuid().ToString("N"));

    public SpriteLibraryTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ATrimmedFrame_DrawsExactlyWhereItsGridFrameDrew(int frame)
    {
        WriteGrid("grid", pack: null);
        WriteAtlas("trimmed", pack: null);
        using SpriteLibrary library = SpriteLibrary.LoadFolder(_folder, out IReadOnlyList<string> problems);
        problems.Should().BeEmpty();
        library.TryGet("grid", out SpriteSheet? grid).Should().BeTrue();
        library.TryGet("trimmed", out SpriteSheet? trimmed).Should().BeTrue();

        SKRect destination = SKRect.Create(5f, 7f, Frame, Frame);
        Render(grid!, frame, destination).Should().Equal(Render(trimmed!, frame, destination));
        trimmed!.DecodedBytes.Should().BeLessThan(grid!.DecodedBytes, "the trimmed page holds only the frames' boxes");
    }

    [Fact]
    public void SheetsInNoPack_LoadAtOnce_AndSheetsInAPack_WaitForIt()
    {
        WriteGrid("always", pack: null);
        WriteAtlas("storm_cloud", pack: "storm");

        using SpriteLibrary library = SpriteLibrary.LoadFolder(_folder, out _);

        library.LoadedNames().Should().Equal("always");
        library.Packs.Should().Equal("storm");
        library.PacksFor(["always", "storm_cloud", "nothing"]).Should().Equal("storm");
        library.TryGet("storm_cloud", out _).Should().BeFalse("its pack isn't held");
    }

    [Fact]
    public void ALease_LoadsItsPack_AndTheLastReleaseFreesItsImages()
    {
        WriteAtlas("storm_cloud", pack: "storm");
        using SpriteLibrary library = SpriteLibrary.LoadFolder(_folder, out _);

        SpritePackLease first = library.Acquire(["storm"], out IReadOnlyList<string> problems);
        SpritePackLease second = library.Acquire(["storm"], out _);
        library.TryGet("storm_cloud", out SpriteSheet? sheet).Should().BeTrue();
        long held = library.DecodedBytes;
        first.Dispose();
        bool afterFirst = library.TryGet("storm_cloud", out _);
        second.Dispose();

        problems.Should().BeEmpty();
        first.Packs.Should().Equal("storm");
        held.Should().Be(sheet!.DecodedBytes);
        afterFirst.Should().BeTrue("the second lease still holds the pack");
        library.TryGet("storm_cloud", out _).Should().BeFalse();
        sheet.IsDisposed.Should().BeTrue("the pack's images are freed with its last lease");
        library.DecodedBytes.Should().Be(0);
    }

    [Fact]
    public void APackPastTheBudget_IsRefused_WithTheReason_AndTheRestLoad()
    {
        WriteAtlas("storm_cloud", pack: "storm");
        WriteAtlas("ice_dragon", pack: "boss-ice-dragon");
        long oneSheet = SpriteSheetManifest.Parse(File.ReadAllText(Path.Combine(_folder, "storm_cloud", "storm_cloud.json"))).DecodedBytes;
        using SpriteLibrary library = SpriteLibrary.LoadFolder(_folder, out _, budgetBytes: oneSheet);

        using SpritePackLease lease = library.Acquire(["storm", "boss-ice-dragon", "atlantis"], out IReadOnlyList<string> problems);

        lease.Packs.Should().Equal("storm");
        problems.Should().HaveCount(2);
        problems[0].Should().StartWith("Sprite pack 'boss-ice-dragon' was left out: it needs").And.Contain("budget");
        problems[1].Should().Be("Sprite pack 'atlantis' was left out: no sheet is in it.");
        library.DecodedBytes.Should().BeLessThanOrEqualTo(library.BudgetBytes);
    }

    [Fact]
    public async Task ALeaseTakenOffTheUiThread_HoldsItsPackTheSameWay()
    {
        WriteAtlas("storm_cloud", pack: "storm");
        using SpriteLibrary library = SpriteLibrary.LoadFolder(_folder, out _);

        (SpritePackLease first, IReadOnlyList<string> problems) = await library.AcquireAsync(["storm"], TestContext.Current.CancellationToken);
        library.TryGet("storm_cloud", out SpriteSheet? sheet).Should().BeTrue();
        Task<(SpritePackLease Lease, IReadOnlyList<string> Problems)> again = library.AcquireAsync(["storm"], TestContext.Current.CancellationToken);
        bool atOnce = again.IsCompletedSuccessfully;
        SpritePackLease second = (await again).Lease;
        first.Dispose();
        bool afterFirst = library.TryGet("storm_cloud", out _);
        second.Dispose();

        problems.Should().BeEmpty();
        atOnce.Should().BeTrue("the pack was already decoded");
        afterFirst.Should().BeTrue("the second lease still holds the pack");
        sheet!.IsDisposed.Should().BeTrue();
        library.DecodedBytes.Should().Be(0);
    }

    [Fact]
    public async Task ManyLeasesAtOnce_ShareOneCopyOfThePack()
    {
        WriteAtlas("storm_cloud", pack: "storm");
        using SpriteLibrary library = SpriteLibrary.LoadFolder(_folder, out _);

        Task<SpritePackLease>[] takers =
        [
            .. Enumerable.Range(0, 8).Select(_ => Task.Run(() => library.Acquire(["storm"], out IReadOnlyList<string> _))),
            .. Enumerable.Range(0, 8).Select(_ => Task.Run(async () => (await library.AcquireAsync(["storm"], TestContext.Current.CancellationToken)).Lease)),
        ];
        SpritePackLease[] leases = await Task.WhenAll(takers);
        library.TryGet("storm_cloud", out SpriteSheet? sheet).Should().BeTrue();
        long held = library.DecodedBytes;
        foreach (SpritePackLease lease in leases)
        {
            lease.Dispose();
        }

        held.Should().Be(sheet!.DecodedBytes, "a pack two callers decoded at once is kept once");
        library.DecodedBytes.Should().Be(0, "every hold was given back");
    }

    /// <summary>
    /// A caller that goes away while its pack decodes may never see the lease, so canceling alone gives everything back.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ALeaseNoLongerWanted_GoesBack_BeforeAndAfterItsPackDecoded()
    {
        WriteAtlas("storm_cloud", pack: "storm");
        using SpriteLibrary library = SpriteLibrary.LoadFolder(_folder, out _);
        using var late = new CancellationTokenSource();
        using var early = new CancellationTokenSource();
        await early.CancelAsync();

        (SpritePackLease held, _) = await library.AcquireAsync(["storm"], late.Token);
        long whileWanted = library.DecodedBytes;
        await late.CancelAsync();
        long afterwards = library.DecodedBytes;
        held.Dispose();
        (SpritePackLease never, IReadOnlyList<string> problems) = await library.AcquireAsync(["storm"], early.Token);

        whileWanted.Should().BePositive();
        afterwards.Should().Be(0);
        never.Packs.Should().BeEmpty();
        problems.Should().BeEmpty("changing one's mind is no fault of the pack");
        library.DecodedBytes.Should().Be(0);
    }

    [Fact]
    public async Task APackThatArrivesAfterTheLibraryClosed_IsFreed()
    {
        WriteAtlas("storm_cloud", pack: "storm");
        SpriteLibrary library = SpriteLibrary.LoadFolder(_folder, out _);
        library.Dispose();

        (SpritePackLease lease, _) = await library.AcquireAsync(["storm"], TestContext.Current.CancellationToken);

        lease.Packs.Should().BeEmpty();
        library.TryGet("storm_cloud", out _).Should().BeFalse();
        library.DecodedBytes.Should().Be(0);
    }

    [Fact]
    public void APageThatCantBeRead_CostsOnlyItsSheet()
    {
        WriteAtlas("storm_cloud", pack: "storm");
        WriteAtlas("storm_rain", pack: "storm");
        File.WriteAllText(Path.Combine(_folder, "storm_rain", "storm_rain_p0.png"), "not an image");
        using SpriteLibrary library = SpriteLibrary.LoadFolder(_folder, out _);

        using SpritePackLease lease = library.Acquire(["storm"], out IReadOnlyList<string> problems);

        library.TryGet("storm_cloud", out _).Should().BeTrue();
        library.TryGet("storm_rain", out _).Should().BeFalse();
        problems.Should().ContainSingle().Which.Should().StartWith("Sprite sheet 'storm_rain' was left out");
    }

    [Theory]
    [InlineData("[0, 0, 0, 7, 7, 12, 0]", "atlas frame 1 must be")]
    [InlineData("[3, 0, 0, 7, 7, 0, 0]", "atlas frame 1 must be")]
    [InlineData("[0, 60, 0, 7, 7, 0, 0]", "atlas frame 1 must be")]
    [InlineData("[0, 0, 0, 7, 0, 0, 0]", "atlas frame 1 must be")]
    public void AnAtlasThatDoesntFit_IsRefused_NamingTheFrame(string firstFrame, string expected)
    {
        string json = AtlasJson("broken", firstFrame, pageWidth: 64, pageHeight: 64);

        Action parse = () => SpriteSheetManifest.Parse(json);

        parse.Should().Throw<InvalidDataException>().WithMessage($"*{expected}*");
    }

    [Fact]
    public void APageOverTheTextureLimit_IsRefused()
    {
        Action parse = () => SpriteSheetManifest.Parse(AtlasJson("huge", "[0, 0, 0, 7, 7, 0, 0]", pageWidth: 4097, pageHeight: 64));

        parse.Should().Throw<InvalidDataException>().WithMessage("*atlas page 0 must name its file and be 1 to 4096 px a side*");
    }

    [Fact]
    public void PagesThatArentTheAtlassSize_AreRefused()
    {
        SpriteSheetManifest manifest = SpriteSheetManifest.Parse(AtlasJson("sized", "[0, 0, 0, 7, 7, 0, 0]", pageWidth: 64, pageHeight: 64));
        using var bitmap = new SKBitmap(32, 64);

        Action make = () => _ = new SpriteSheet([SKImage.FromBitmap(bitmap)], manifest);

        make.Should().Throw<InvalidDataException>().WithMessage("*page 0 is 32x64; its atlas gives 64x64*");
    }

    private static byte[] Render(SpriteSheet sheet, int frame, SKRect destination)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(32, 32, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            sheet.Draw(canvas, SpriteFrame.Of(frame), destination);
        }

        return bitmap.Bytes;
    }

    private static string AtlasJson(string name, string firstFrame, int pageWidth, int pageHeight)
    {
        string page = string.Create(CultureInfo.InvariantCulture, $$"""{ "file": "{{name}}_p0.webp", "width": {{pageWidth}}, "height": {{pageHeight}} }""");
        return $$"""{ "name": "{{name}}", "frame_width": 16, "frame_height": 16, "frame_count": 2, "columns": 2, "rows": 1, "fps": 10, "atlas": { "pages": [{{page}}], "frames": [{{firstFrame}}, [0, 20, 0, 5, 5, 1, 1]] } }""";
    }

    private static string Manifest(string name, string? pack, string images) =>
        $$"""{ "name": "{{name}}", {{images}}, "frame_width": 16, "frame_height": 16, "frame_count": 4, "columns": 2, "rows": 2, "fps": 10, "pack": {{(pack is null ? "null" : $"\"{pack}\"")}} }""";

    private static void Save(SKBitmap bitmap, string path, SKEncodedImageFormat format)
    {
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(format, 100);
        File.WriteAllBytes(path, data.ToArray());
    }

    private void WriteGrid(string name, string? pack)
    {
        string folder = Directory.CreateDirectory(Path.Combine(_folder, name)).FullName;
        using var bitmap = new SKBitmap(new SKImageInfo(Frame * 2, Frame * 2, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            for (int i = 0; i < _squares.Length; i++)
            {
                (int x, int y, int size, SKColor color) = _squares[i];
                using var paint = new SKPaint { Color = color };
                canvas.DrawRect(SKRect.Create(((i % 2) * Frame) + x, ((i / 2) * Frame) + y, size, size), paint);
            }
        }

        Save(bitmap, Path.Combine(folder, name + "_sheet.png"), SKEncodedImageFormat.Png);
        File.WriteAllText(Path.Combine(folder, name + ".json"), Manifest(name, pack, $"\"image\": \"{name}_sheet.png\""));
    }

    // The same frames trimmed to their squares and packed in a row on one page (PNG: WebPDecodeTests covers the format).
    private void WriteAtlas(string name, string? pack)
    {
        string folder = Directory.CreateDirectory(Path.Combine(_folder, name)).FullName;
        const int Gutter = 4;
        int width = _squares.Sum(square => square.Size + Gutter) + Gutter;
        int height = _squares.Max(square => square.Size) + (2 * Gutter);
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var frames = new List<string>();
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            int left = Gutter;
            foreach ((int x, int y, int size, SKColor color) in _squares)
            {
                using var paint = new SKPaint { Color = color };
                canvas.DrawRect(SKRect.Create(left, Gutter, size, size), paint);
                frames.Add(string.Create(CultureInfo.InvariantCulture, $"[0, {left}, {Gutter}, {size}, {size}, {x}, {y}]"));
                left += size + Gutter;
            }
        }

        Save(bitmap, Path.Combine(folder, name + "_p0.png"), SKEncodedImageFormat.Png);
        string page = string.Create(CultureInfo.InvariantCulture, $$"""{ "file": "{{name}}_p0.png", "width": {{width}}, "height": {{height}} }""");
        string atlas = "\"atlas\": { \"pages\": [" + page + "], \"frames\": [" + string.Join(", ", frames) + "] }";
        File.WriteAllText(Path.Combine(folder, name + ".json"), Manifest(name, pack, atlas));
    }
}
