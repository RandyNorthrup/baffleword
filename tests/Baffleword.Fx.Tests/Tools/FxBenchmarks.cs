// <copyright file="FxBenchmarks.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests.Tools;

using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// Measures the per-frame CPU cost of each classic preset on a raster canvas (the CPU fallback path) and writes
/// <c>bench-cpu.txt</c>. Explicit, never run in CI: <c>dotnet test --filter FxBenchmarks -- xUnit.Explicit=only</c>.
/// </summary>
public sealed class FxBenchmarks
{
    private const int WarmFrames = 180;
    private const int MeasuredFrames = 900;
    private const int TriggerEvery = 30;
    private const float PixelScale = 2f;

    private static readonly int[] _word = [0, 1, 5, 6, 10];

    [Fact(Explicit = true)]
    public void MeasureClassicPresetFrameCostOnCpu()
    {
        var rows = new List<string>();
        foreach (FxQualityMode quality in new[] { FxQualityMode.Low, FxQualityMode.High })
        {
            foreach ((string name, Action<FxEngine, int> script) in Scenarios())
            {
                rows.Add(Measure(name, quality, script).ToString());
            }
        }

        string report = BuildReport(rows);
        File.WriteAllText(Path.Combine(ReportPaths.ReportDirectory(), "bench-cpu.txt"), report.ReplaceLineEndings("\n"));
        TestContext.Current.TestOutputHelper?.WriteLine(report);
        rows.Should().HaveCount(14);
    }

    private static (string Name, Action<FxEngine, int> Script)[] Scenarios()
    {
        ImmutableArray<FxRect> word = [.. _word.Select(FxTestScene.Tile)];
        ImmutableArray<FxRect> rejected = [FxTestScene.Tile(12), FxTestScene.Tile(13), FxTestScene.Tile(14)];
        PathUpdatedCommand[] paths = [
            .. Enumerable.Range(1, _word.Length).Select(n =>
                new PathUpdatedCommand([.. _word.Take(n).Select(t => FxTestScene.Tile(t).Center)], FxTestScene.TileSize))
        ];
        var accept = new WordAcceptedCommand(word, 7, 120);
        var reject = new WordRejectedCommand(rejected);
        var score = new ScorePoppedCommand(FxTestScene.Tile(10).Center, FxTestScene.ScoreText, FxTestScene.TileSize);
        var sparkle = new AchievementSparkleCommand(new FxPoint(180f, 180f), FxTestScene.TileSize);
        TileSelectedCommand[] selects = [.. Enumerable.Range(0, 16).Select(i => new TileSelectedCommand(FxTestScene.Tile(i)))];
        return
        [
            ("tile-select", (e, f) => Every(e, f, 6, selects[(f / 6) % selects.Length])),
            ("path-trail", (e, f) => Every(e, f, 6, paths[(f / 6) % paths.Length])),
            ("word-burst (7 letters)", (e, f) => Every(e, f, TriggerEvery, accept)),
            ("invalid-shake", (e, f) => Every(e, f, TriggerEvery, reject)),
            ("score-float", (e, f) => Every(e, f, TriggerEvery, score)),
            ("achievement-sparkle", (e, f) => Every(e, f, TriggerEvery, sparkle)),
            ("classic round (all)", FxTestScene.ApplyScriptStep),
        ];
    }

    private static void Every(FxEngine engine, int frame, int period, FxCommand command)
    {
        if (frame % period == 0)
        {
            engine.Apply(command);
        }
    }

    private static Row Measure(string name, FxQualityMode quality, Action<FxEngine, int> script)
    {
        using FxEngine engine = FxTestScene.CreateEngine(quality: quality, capacity: 4096);
        int size = (int)(FxTestScene.CanvasSize * PixelScale);
        using SKSurface surface = FxTestScene.CreateSurface(size);
        var context = new FxRenderContext(null, FxTestScene.CanvasSize, FxTestScene.CanvasSize, PixelScale);
        double[] update = new double[MeasuredFrames];
        double[] render = new double[MeasuredFrames];
        int peak = 0;
        long allocated = 0;
        for (int frame = 0; frame < WarmFrames + MeasuredFrames; frame++)
        {
            bool measured = frame >= WarmFrames;
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long t0 = Stopwatch.GetTimestamp();
            script(engine, frame);
            engine.Step();
            long t1 = Stopwatch.GetTimestamp();
            SKCanvas canvas = surface.Canvas;
            canvas.Clear(SKColors.Transparent);
            int save = canvas.Save();
            canvas.Scale(PixelScale);
            engine.Render(canvas, context);
            canvas.RestoreToCount(save);
            canvas.Flush();
            long t2 = Stopwatch.GetTimestamp();
            if (measured)
            {
                update[frame - WarmFrames] = Stopwatch.GetElapsedTime(t0, t1).TotalMilliseconds;
                render[frame - WarmFrames] = Stopwatch.GetElapsedTime(t1, t2).TotalMilliseconds;
                allocated += GC.GetAllocatedBytesForCurrentThread() - bytes;
                peak = Math.Max(peak, engine.ParticleCount);
            }
        }

        double[] total = [.. update.Zip(render, (u, r) => u + r)];
        return new Row(name, quality, Stats.Of(update), Stats.Of(render), Stats.Of(total), peak, allocated / (double)MeasuredFrames);
    }

    private static string BuildReport(List<string> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Baffleword.Fx per-frame CPU cost (raster canvas, the CPU fallback path)");
        sb.AppendLine(CultureInfo.InvariantCulture, $"date: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"machine: {Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? RuntimeInformation.ProcessArchitecture.ToString()}, {Environment.ProcessorCount} logical CPUs, {RuntimeInformation.OSDescription}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"runtime: {RuntimeInformation.FrameworkDescription}, SkiaSharp native {SkiaSharpVersion.Native}, native batch path: {SkiaVertexInterop.IsNativePathAvailable}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"setup: 360x360 DIP layer at 2x = 720x720 px, 56 DIP tiles; preset re-triggered every {TriggerEvery} frames (select and trail every 6); {WarmFrames} warm-up frames, {MeasuredFrames} measured frames at a fixed 1/60 s step.");
        sb.AppendLine("update = command + simulation step; render = drawing into the raster surface; total = update + render. Milliseconds: avg / p50 / p95 / max.");
        sb.AppendLine("Low is the tier Auto picks without a GPU; High on CPU is the worst case (SkSL and blur on the CPU).");
        sb.AppendLine();
        sb.AppendLine(Row.Header);
        foreach (string row in rows)
        {
            sb.AppendLine(row);
        }

        return sb.ToString();
    }

    private readonly record struct Stats(double Average, double P50, double P95, double Max)
    {
        public static Stats Of(double[] values)
        {
            double[] sorted = [.. values.Order()];
            return new Stats(values.Average(), sorted[sorted.Length / 2], sorted[(int)Math.Ceiling(sorted.Length * 0.95) - 1], sorted[^1]);
        }

        public override string ToString() =>
            string.Create(CultureInfo.InvariantCulture, $"{Average,6:F3} / {P50,6:F3} / {P95,6:F3} / {Max,6:F3}");
    }

    private readonly record struct Row(string Name, FxQualityMode Quality, Stats Update, Stats Render, Stats Total, int PeakParticles, double BytesPerFrame)
    {
        public static string Header =>
            $"{"preset",-24} {"tier",-5} {"update ms",-34} {"render ms",-34} {"total ms",-34} {"peak",5} {"B/frame",8}";

        public override string ToString() => string.Create(
            CultureInfo.InvariantCulture,
            $"{Name,-24} {Quality,-5} {Update,-34} {Render,-34} {Total,-34} {PeakParticles,5} {BytesPerFrame,8:F1}");
    }
}
