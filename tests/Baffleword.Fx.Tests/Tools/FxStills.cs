// <copyright file="FxStills.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests.Tools;

using System.Collections.Immutable;
using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// Writes offscreen PNG stills of every classic preset mid-animation over a mock board, in both themes, for visual
/// review. Explicit: run with <c>dotnet test --filter FxStills -- xUnit.Explicit=only</c>.
/// </summary>
public sealed class FxStills
{
    private const float Scale = 2f;
    private const int StillSize = (int)(FxTestScene.CanvasSize * Scale);
    private const int ThumbSize = 360;
    private const string Light = "light";
    private const string Dark = "dark";

    private static readonly int[] _word = [0, 1, 5, 6, 10];

    [Fact(Explicit = true)]
    public void RenderClassicPresetStills()
    {
        string folder = Directory.CreateDirectory(Path.Combine(ReportPaths.ReportDirectory(), "stills")).FullName;
        var thumbnails = new List<(string Label, SKImage Image)>();
        try
        {
            foreach (Still still in Stills())
            {
                foreach (bool dark in new[] { false, true })
                {
                    string theme = dark ? Dark : Light;
                    SKImage image = Render(still, dark, FxQualityMode.High, reducedMotion: false);
                    Save(image, Path.Combine(folder, $"{still.Name}_{theme}.png"));
                    thumbnails.Add(($"{still.Name} ({theme})", image));
                }
            }

            Still burst = Stills()[2];
            using (SKImage low = Render(burst, false, FxQualityMode.Low, reducedMotion: false))
            {
                Save(low, Path.Combine(folder, $"{burst.Name}_{Light}_low-tier.png"));
            }

            using (SKImage reduced = Render(burst, false, FxQualityMode.High, reducedMotion: true))
            {
                Save(reduced, Path.Combine(folder, $"{burst.Name}_{Light}_reduced-motion.png"));
            }

            SaveContactSheet(thumbnails, Path.Combine(folder, "contact_sheet.png"));
        }
        finally
        {
            foreach ((string _, SKImage image) in thumbnails)
            {
                image.Dispose();
            }
        }

        Directory.GetFiles(folder, "*.png").Should().HaveCountGreaterThanOrEqualTo(15);
    }

    private static Still[] Stills()
    {
        FxPoint center = new(FxTestScene.CanvasSize / 2f, FxTestScene.CanvasSize / 2f);
        FxPoint scoreAt = FxTestScene.Tile(10).Center;
        return
        [
            new("01_tile-select", [5], 7, [(0, new TileSelectedCommand(FxTestScene.Tile(5)))]),
            new("02_path-trail", [.. _word], 30, PathSteps()),
            new("03_word-burst", [], 14, [(0, new WordAcceptedCommand(Tiles(_word), 7, 120))]),
            new("04_invalid-shake", [], 5, [(0, new WordRejectedCommand(Tiles([12, 13, 14])))]),
            new("05_score-float", [], 9, [(0, new ScorePoppedCommand(new FxPoint(scoreAt.X, scoreAt.Y - 8f), "+120", FxTestScene.TileSize))]),
            new("06_achievement-sparkle", [], 13, [(0, new AchievementSparkleCommand(center, FxTestScene.TileSize))]),
        ];
    }

    private static (int Step, FxCommand Command)[] PathSteps()
    {
        var steps = new List<(int Step, FxCommand Command)>();
        for (int i = 1; i <= _word.Length; i++)
        {
            ImmutableArray<FxPoint> points = [.. _word.Take(i).Select(t => FxTestScene.Tile(t).Center)];
            steps.Add(((i - 1) * 5, new PathUpdatedCommand(points, FxTestScene.TileSize)));
        }

        return [.. steps];
    }

    private static ImmutableArray<FxRect> Tiles(int[] indices) => [.. indices.Select(FxTestScene.Tile)];

    private static SKImage Render(Still still, bool dark, FxQualityMode quality, bool reducedMotion)
    {
        using FxEngine engine = FxTestScene.CreateEngine(seed: 2025u, quality: quality, reducedMotion: reducedMotion);
        for (int step = 0; step <= still.CaptureStep; step++)
        {
            foreach ((int at, FxCommand command) in still.Script)
            {
                if (at == step)
                {
                    engine.Apply(command);
                }
            }

            engine.Step();
        }

        using SKSurface surface = FxTestScene.CreateSurface(StillSize);
        SKCanvas canvas = surface.Canvas;
        canvas.Scale(Scale);
        MockBoard.Draw(canvas, dark, still.Selected);
        engine.Render(canvas, new FxRenderContext(null, FxTestScene.CanvasSize, FxTestScene.CanvasSize, Scale));
        return surface.Snapshot();
    }

    private static void Save(SKImage image, string path)
    {
        using SKData png = image.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream file = File.Create(path);
        png.SaveTo(file);
    }

    private static void SaveContactSheet(List<(string Label, SKImage Image)> thumbnails, string path)
    {
        const int Columns = 4;
        const int LabelHeight = 28;
        int rows = (thumbnails.Count + Columns - 1) / Columns;
        using SKSurface sheet = SKSurface.Create(new SKImageInfo(Columns * ThumbSize, rows * (ThumbSize + LabelHeight)));
        SKCanvas canvas = sheet.Canvas;
        canvas.Clear(FxColors.Hex(0x0F1216));
        using var font = new SKFont(FxFonts.Display, 15f);
        using var label = new SKPaint { IsAntialias = true, Color = FxColors.Hex(0xE6EBF2) };
        var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
        for (int i = 0; i < thumbnails.Count; i++)
        {
            float x = (i % Columns) * ThumbSize;
            float y = (i / Columns) * (ThumbSize + LabelHeight);
            canvas.DrawImage(thumbnails[i].Image, new SKRect(x, y + LabelHeight, x + ThumbSize, y + LabelHeight + ThumbSize), sampling);
            canvas.DrawText(thumbnails[i].Label, x + 10f, y + 20f, font, label);
        }

        using SKImage image = sheet.Snapshot();
        Save(image, path);
    }

    private sealed record Still(string Name, IReadOnlySet<int> Selected, int CaptureStep, (int Step, FxCommand Command)[] Script)
    {
        public Still(string name, int[] selected, int captureStep, (int Step, FxCommand Command)[] script)
            : this(name, (IReadOnlySet<int>)new HashSet<int>(selected), captureStep, script)
        {
        }
    }
}
