// <copyright file="FxTestScene.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using System.Collections.Immutable;
using System.Security.Cryptography;
using Baffleword.Fx.Engine;
using SkiaSharp;

/// <summary>
/// A 4x4 board on a 360x360 layer and a scripted classic round (select, trail, accept, score, reject, achievement)
/// used by the determinism, pooling and reduced-motion tests.
/// </summary>
internal static class FxTestScene
{
    public const int CanvasSize = 360;
    public const float TileSize = 56f;
    public const int ScriptSteps = 90;
    public const string ScoreText = "+120";

    public static FxBoardLayout Board { get; } = FxBoardLayout.Grid(40f, 40f, 4, 4, TileSize, 6f);

    /// <summary>Gets the classic round: commands keyed by the step before which they are applied.</summary>
    public static IReadOnlyList<(int Step, FxCommand Command)> ClassicScript { get; } = BuildScript();

    public static FxRect Tile(int index) => Board.Tiles[index];

    public static FxEngine CreateEngine(
        uint seed = FxEngineOptions.DefaultSeed,
        FxQualityMode quality = FxQualityMode.Low,
        bool reducedMotion = false,
        int capacity = 2048) => new(new FxEngineOptions
        {
            Seed = seed,
            Quality = quality,
            ReducedMotion = reducedMotion,
            ParticleCapacity = capacity,
            WarmupOnFirstFrame = false,
            AllowShadersOnRaster = true,
        });

    public static FxRenderContext RasterContext() => new(null, CanvasSize, CanvasSize, 1f);

    public static SKSurface CreateSurface(int size = CanvasSize) =>
        SKSurface.Create(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));

    // Applies the commands due before a step of the script (the script repeats every ScriptSteps).
    public static void ApplyScriptStep(FxEngine engine, int frame)
    {
        int step = frame % ScriptSteps;
        IReadOnlyList<(int Step, FxCommand Command)> script = ClassicScript;
        for (int i = 0; i < script.Count; i++)
        {
            if (script[i].Step == step)
            {
                engine.Apply(script[i].Command);
            }
        }
    }

    // Runs the script and hashes the pixels of the frames rendered at the given steps.
    public static string RunAndHash(FxEngine engine, int steps, IReadOnlySet<int> renderSteps)
    {
        using SKSurface surface = CreateSurface();
        FxRenderContext context = RasterContext();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (int frame = 0; frame < steps; frame++)
        {
            ApplyScriptStep(engine, frame);
            engine.Step();
            if (renderSteps.Contains(frame))
            {
                surface.Canvas.Clear(SKColors.Transparent);
                engine.Render(surface.Canvas, context);
                using SKPixmap pixmap = surface.PeekPixels();
                hash.AppendData(pixmap.GetPixelSpan());
            }
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    // Counts the pixels with any coverage.
    public static int VisiblePixels(SKSurface surface)
    {
        using SKPixmap pixmap = surface.PeekPixels();
        ReadOnlySpan<byte> pixels = pixmap.GetPixelSpan();
        int visible = 0;
        for (int i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] != 0)
            {
                visible++;
            }
        }

        return visible;
    }

    private static FxPoint Center(int index) => Board.Tiles[index].Center;

    private static PathUpdatedCommand Path(params int[] tiles) =>
        new([.. tiles.Select(Center)], TileSize);

    private static ImmutableArray<FxRect> Tiles(params int[] tiles) => [.. tiles.Select(Tile)];

    private static List<(int Step, FxCommand Command)> BuildScript()
    {
        FxPoint scoreAt = Center(10);
        return
        [
            (0, new TileSelectedCommand(Tile(0))),
            (0, Path(0)),
            (4, new TileSelectedCommand(Tile(1))),
            (4, Path(0, 1)),
            (8, new TileSelectedCommand(Tile(5))),
            (8, Path(0, 1, 5)),
            (12, new TileSelectedCommand(Tile(6))),
            (12, Path(0, 1, 5, 6)),
            (16, new TileSelectedCommand(Tile(10))),
            (16, Path(0, 1, 5, 6, 10)),
            (20, new WordAcceptedCommand(Tiles(0, 1, 5, 6, 10), 7, 120)),
            (20, new ScorePoppedCommand(new FxPoint(scoreAt.X, scoreAt.Y - 8f), ScoreText, TileSize)),
            (20, Path()),
            (40, new TileSelectedCommand(Tile(12))),
            (40, Path(12)),
            (44, new TileSelectedCommand(Tile(13))),
            (44, Path(12, 13)),
            (50, new WordRejectedCommand(Tiles(12, 13))),
            (50, Path()),
            (60, new AchievementSparkleCommand(new FxPoint(CanvasSize / 2f, CanvasSize / 2f), TileSize)),
        ];
    }
}
