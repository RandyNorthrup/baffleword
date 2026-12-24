// <copyright file="SpriteSheetPlayerRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.Fx.Engine;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The <see cref="Baffleword.Fx.Avalonia.SpriteSheetPlayer"/> control. The real gold_burst and
/// wildcard_reveal sheets play frame by frame on the host's stepped clock, each frame the one their timeline gives at
/// that time, drawn with the sheet's tile on the player and its margins past it, in both themes; a one-shot raises
/// Finished; under reduced motion a loop holds its still frame and a one-shot crossfades; a loop whose rate alone changes
/// keeps its phase; and the player lets go of its sheet when it leaves the
/// tree. Captures go to the capture folder for review.
/// </summary>
public sealed class SpriteSheetPlayerRenderTests
{
    // The steps between checks: 50, 200, 500 and 1000 ms into a clip.
    private static readonly int[] _checkpoints = [3, 9, 18, 30];

    [Theory(Timeout = 120_000)]
    [InlineData(FxSpriteNames.GoldBurst)]
    [InlineData(FxSpriteNames.WildcardReveal)]
    public async Task ARealOneShot_PlaysFrameByFrame_OnTheHostsClock_InBothThemes(string name)
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                using SpriteLibrary sprites = ArcadeSprites.Load(NullLogger.Instance);
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    using var scene = new SpriteScene(theme, sprites);
                    sprites.TryGet(name, out SpriteSheet? sheet).Should().BeTrue();
                    SpriteTimeline expected = SpriteTimeline.For(sheet!.Manifest, SpriteClip.Once);
                    int finished = 0;
                    scene.Player.Finished += (_, _) => finished++;
                    scene.Player.Playback = SpriteClip.Once;
                    scene.Player.Sheet = sheet;
                    scene.RenderNow();
                    RawFrame first = RawFrame.Last(scene.Window);
                    List<RawFrame> moments = [];

                    foreach (int steps in _checkpoints)
                    {
                        scene.Step(steps);
                        TimeSpan elapsed = scene.Player.Diagnostics.LastElapsed;
                        int? drawn = scene.Player.Diagnostics.LastFrame;
                        if (drawn != expected.At(elapsed).Frame)
                        {
                            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{name} {RenderHost.Name(theme)}: at {elapsed.TotalMilliseconds:F1} ms the player drew frame {drawn}, not {expected.At(elapsed).Frame}"));
                        }

                        RawFrame moment = RawFrame.Last(scene.Window);
                        moment.SavePng($"sprites/{name}-{RenderHost.Name(theme)}-frame-{drawn:00}.png");
                        moments.Add(moment);
                    }

                    // A little past the clip's end, wherever its first frame fell, then let Finished arrive.
                    scene.Step(6);
                    RenderHost.Pump();
                    Rect tile = SpriteScene.TileRect(1);
                    if (moments[^1].ChangedPixels(first, tile) == 0)
                    {
                        problems.Add($"{name} {RenderHost.Name(theme)}: the tile looked the same from the first frame to the last");
                    }

                    Rect margin = tile.Inflate(TileSizeShare(sheet.Manifest) * SpriteScene.TileSize);
                    if (moments[2].ChangedPixels(first, margin) <= moments[2].ChangedPixels(first, tile))
                    {
                        problems.Add($"{name} {RenderHost.Name(theme)}: halfway through, nothing was drawn past the tile, though the art's margins reach past it");
                    }

                    if (finished != 1 || scene.Player.Diagnostics.LastError is not null)
                    {
                        problems.Add($"{name} {RenderHost.Name(theme)}: Finished was raised {finished} times; error {scene.Player.Diagnostics.LastError?.Message}");
                    }
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 120_000)]
    public async Task UnderReducedMotion_ALoopHoldsItsStillFrame_AndAOneShotCrossfades()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                using SpriteLibrary sprites = ArcadeSprites.Load(NullLogger.Instance);
                using var scene = new SpriteScene(ThemeVariant.Light, sprites);
                sprites.TryGet(FxSpriteNames.GoldShimmer, out SpriteSheet? shimmer).Should().BeTrue();
                sprites.TryGet(FxSpriteNames.WildcardReveal, out SpriteSheet? reveal).Should().BeTrue();

                scene.Player.IsReducedMotion = true;
                scene.Player.Sheet = shimmer;
                scene.Step(30);
                if (scene.Player.Diagnostics.LastFrame != 11)
                {
                    problems.Add($"the gold skin under reduced motion drew frame {scene.Player.Diagnostics.LastFrame}, not its idle frame 11");
                }

                RawFrame.Last(scene.Window).SavePng("sprites/gold_shimmer-reduced-motion.png");
                scene.Player.Playback = SpriteClip.Once;
                scene.Player.Sheet = reveal;
                scene.Step(6);
                SpriteFrame? fading = scene.Player.Diagnostics.LastSpriteFrame;
                if (fading is not { Frame: 0, Next: 15 } || fading.Value.Blend is <= 0f or >= 1f)
                {
                    problems.Add($"100 ms into the reveal the player drew {fading}, not a crossfade from frame 0 to 15");
                }

                RawFrame.Last(scene.Window).SavePng("sprites/wildcard_reveal-reduced-motion-crossfade.png");
                scene.Step(12);
                if (scene.Player.Diagnostics.LastSpriteFrame != SpriteFrame.Of(15))
                {
                    problems.Add($"after the crossfade the player drew {scene.Player.Diagnostics.LastSpriteFrame}, not frame 15 alone");
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    // A loop whose rate alone changes (a bomb's fuse entering its last seconds) keeps its phase: the new clip goes on from
    // the old one's time scaled by the rates, so the loop never jumps back to its first frame. Any other change of clip
    // starts it over.
    [Fact(Timeout = 60_000)]
    public async Task ALoopWhoseRateAloneChanges_KeepsItsPhase_AndAnotherClipStartsOver()
    {
        (TimeSpan Before, TimeSpan Faster, int? FasterFrame, int? Expected, TimeSpan Other) seen = await RenderHost.Session.Dispatch(
            () =>
            {
                using SpriteLibrary sprites = ArcadeSprites.Load(NullLogger.Instance);
                using var scene = new SpriteScene(ThemeVariant.Light, sprites);
                sprites.TryGet(FxSpriteNames.CoinSpin, out SpriteSheet? coin).Should().BeTrue();
                scene.Player.Playback = SpriteClip.Loop;
                scene.Player.Sheet = coin;
                scene.RenderNow();
                scene.Step(20);
                TimeSpan before = scene.Player.Diagnostics.LastElapsed;

                scene.Player.Playback = SpriteClip.Loop.Faster(2);
                scene.Step(1);
                TimeSpan faster = scene.Player.Diagnostics.LastElapsed;
                int? fasterFrame = scene.Player.Diagnostics.LastFrame;
                int expected = SpriteTimeline.For(coin!.Manifest, SpriteClip.Loop.Faster(2)).At(faster).Frame;

                scene.Player.Playback = SpriteClip.Range(0, 3);
                scene.Step(1);
                return (before, faster, fasterFrame, (int?)expected, scene.Player.Diagnostics.LastElapsed);
            },
            TestContext.Current.CancellationToken);

        seen.Before.Should().BeGreaterThan(TimeSpan.FromMilliseconds(300), "the loop played twenty frames");

        // The change lands on the render thread as the next frame draws, before or after that frame's step.
        seen.Faster.Should().BeGreaterThanOrEqualTo(seen.Before / 2, "twice as fast, the loop goes on from half its time")
            .And.BeLessThanOrEqualTo((seen.Before / 2) + GameFxScene.SteppedFrame);
        seen.FasterFrame.Should().Be(seen.Expected);
        seen.Other.Should().BeLessThanOrEqualTo(GameFxScene.SteppedFrame, "another clip starts over");
    }

    [Fact(Timeout = 60_000)]
    public async Task ThePlayer_LetsGoOfItsSheet_WhenItLeavesTheTree()
    {
        (bool before, bool after) = await RenderHost.Session.Dispatch(
            () =>
            {
                using SpriteLibrary sprites = ArcadeSprites.Load(NullLogger.Instance);
                using var scene = new SpriteScene(ThemeVariant.Dark, sprites);
                sprites.TryGet(FxSpriteNames.CoinSpin, out SpriteSheet? coin).Should().BeTrue();
                scene.Player.Sheet = coin;
                scene.Step(2);
                bool held = scene.Player.Diagnostics.HoldsSheet;
                scene.Canvas.Children.Remove(scene.Player);
                scene.Step(2);
                return (held, scene.Player.Diagnostics.HoldsSheet);
            },
            TestContext.Current.CancellationToken);

        before.Should().BeTrue();
        after.Should().BeFalse("the render thread lets go of the sheet once the player leaves the tree");
    }

    // How far, as a share of the tile, the art's frame reaches past the tile on its widest side.
    private static double TileSizeShare(SpriteSheetManifest manifest)
    {
        float scale = 1f / manifest.TileRect[2];
        float left = manifest.TileRect[0] * scale;
        float right = (manifest.FrameWidth - manifest.TileRect[0] - manifest.TileRect[2]) * scale;
        return Math.Max(0.05, Math.Max(left, right));
    }
}
