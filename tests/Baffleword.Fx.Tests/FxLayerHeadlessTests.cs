// <copyright file="FxLayerHeadlessTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Avalonia;
using Baffleword.Fx.Engine;
using global::Avalonia.Controls;
using global::Avalonia.Headless;
using global::Avalonia.Media;
using global::Avalonia.Media.Imaging;
using global::Avalonia.Threading;
using SkiaSharp;
using Xunit;

/// <summary>
/// The effects layer in a real (headless, Skia-drawn) Avalonia window: events are forwarded as messages to the
/// composition visual, which renders them on the compositor without errors.
/// </summary>
public sealed class FxLayerHeadlessTests
{
    private const int WindowSize = 360;
    private const int ForcedFrames = 24;

    private static readonly HeadlessUnitTestSession _session = HeadlessUnitTestSession.StartNew(typeof(HeadlessFxTestApp));

    [Fact(Timeout = 60_000)]
    public async Task FxLayer_ForwardsServiceEvents_AndRendersThemOnTheCompositor()
    {
        LayerResult result = await _session.Dispatch(
            () =>
            {
                var service = new FxService();
                var layer = new FxLayer { Service = service };
                Window window = ShowWindow(layer);
                service.SetBoardLayout(FxTestScene.Board);
                service.TileSelected(0);
                service.PathUpdated([0, 1, 5]);
                service.WordAccepted([0, 1, 5], 3, 120);
                service.ScorePopped(5, FxTestScene.ScoreText);
                service.WordRejected([2, 3]);
                service.AchievementSparkle(new FxPoint(180f, 180f));
                LayerResult captured = Capture(window, layer);
                window.Close();
                Flush();
                return captured with { Released = layer.Diagnostics.EnginesReleased };
            },
            TestContext.Current.CancellationToken);

        result.Error.Should().BeNull("the layer must render without exceptions");
        result.Released.Should().Be(1, "detaching releases the engine's Skia resources on the render thread");
        result.Posted.Should().Be(9, "three replayed preferences (quality, reduced motion and the trail colors) plus six events");
        result.Received.Should().Be(result.Posted, "every message reaches the render-thread handler");
        result.Frames.Should().BePositive();
        result.MessageThread.Should().Be(result.RenderThread, "commands and frames run on the same (render) thread");
        result.HasGpu.Should().BeFalse("the headless platform draws with Skia raster");
        result.Quality.Should().Be(FxQuality.Low, "Auto resolves to Low without a GPU context");
        result.WarmupPresets.Should().Be(9, "the first frame warms every classic preset");
        result.LitPixels.Should().BeGreaterThan(500, "the effects are visible in the captured frame");
    }

    [Fact(Timeout = 60_000)]
    public async Task FxLayer_WithoutASharedService_ImplementsTheServiceItself()
    {
        LayerResult result = await _session.Dispatch(
            () =>
            {
                var layer = new FxLayer();
                Window window = ShowWindow(layer);
                layer.IsHitTestVisible.Should().BeFalse();
                layer.IsConnected.Should().BeTrue();
                layer.SetReducedMotion(true);
                layer.TileSelected(new FxRect(100f, 100f, 56f, 56f));
                layer.WordRejected([new FxRect(100f, 100f, 56f, 56f)]);
                LayerResult captured = Capture(window, layer);
                window.Close();
                layer.IsConnected.Should().BeFalse("closing the window detaches the visual");
                return captured;
            },
            TestContext.Current.CancellationToken);

        result.Error.Should().BeNull();
        result.Posted.Should().Be(6, "three replayed preferences plus the three calls");
        result.Received.Should().Be(6);
        result.Frames.Should().BePositive();
    }

    private static void Flush()
    {
        for (int i = 0; i < 4; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static Window ShowWindow(FxLayer layer)
    {
        var window = new Window { Width = WindowSize, Height = WindowSize, Background = Brushes.Black, Content = layer };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static LayerResult Capture(Window window, FxLayer layer)
    {
        int lit = 0;
        for (int i = 0; i < ForcedFrames; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            using Bitmap? frame = window.CaptureRenderedFrame();
            lit = Math.Max(lit, CountLitPixels(frame));
        }

        FxLayerDiagnostics d = layer.Diagnostics;
        return new LayerResult(
            d.CommandsPosted,
            d.CommandsReceived,
            d.FramesRendered,
            d.MessageThreadId,
            d.RenderThreadId,
            d.HasGpu,
            d.Quality,
            d.LastWarmup?.PresetIds.Length ?? 0,
            d.LastError,
            lit,
            d.EnginesReleased);
    }

    private static int CountLitPixels(Bitmap? frame)
    {
        if (frame is null)
        {
            return 0;
        }

        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        using SKBitmap bitmap = SKBitmap.Decode(stream);
        int lit = 0;
        for (int y = 0; y < bitmap.Height; y += 2)
        {
            for (int x = 0; x < bitmap.Width; x += 2)
            {
                SKColor c = bitmap.GetPixel(x, y);
                if (c.Red + c.Green + c.Blue > 60)
                {
                    lit++;
                }
            }
        }

        return lit;
    }

    private sealed record LayerResult(
        long Posted,
        long Received,
        long Frames,
        int MessageThread,
        int RenderThread,
        bool? HasGpu,
        FxQuality? Quality,
        int WarmupPresets,
        Exception? Error,
        int LitPixels,
        long Released);
}
