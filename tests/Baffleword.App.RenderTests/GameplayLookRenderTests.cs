// <copyright file="GameplayLookRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Controls;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Looks;
using Baffleword.App.ViewModels;
using Baffleword.Fx.Avalonia;
using Baffleword.Fx.Engine;
using Baffleword.Fx.Scenes;
using Xunit;

/// <summary>
/// On screen: in every world and scape, the classic round, the Casual HUD and the Arcade game are dressed
/// in the look's own scene and frames: the scene, the tray and its floor, the tiles (normal, lit and selected), the
/// timer bar and fills and the HUD's frames, and no frame of another look; the Gold and wildcard skins draw over the
/// look's tile faces unchanged. The pause menus and the Finish confirmation are drawn in the look's own card
/// frame over the look's own scrim.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class GameplayLookRenderTests
{
    // The pieces every look's gameplay screens show between them.
    private static readonly LookFrameSlot[] _gameplaySlots =
    [
        LookFrameSlot.Tray, LookFrameSlot.TrayInner, LookFrameSlot.TileNormal, LookFrameSlot.TileLit, LookFrameSlot.TileSelected, LookFrameSlot.TimerBar,
        LookFrameSlot.TimerFill, LookFrameSlot.Card,
    ];

    private static readonly string[] _screens = ["02-game", "02b-game-casual", "18-arcade-game"];

    public static TheoryData<string> LookIds => [.. LookGates.LookIds];

    [Theory(Timeout = 300_000)]
    [MemberData(nameof(LookIds))]
    public async Task ThePauseMenusAndTheFinishConfirmation_AreDrawnInTheLooksCard_OverTheLooksScrim(string lookId)
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                HeadlessTestApp.Looks.ShowLook(lookId);
                LookDefinition look = HeadlessTestApp.Looks.Current!;
                ThemeVariant theme = ThemeVariant.Dark;
                var resources = (Avalonia.Controls.ResourceDictionary)HeadlessTestApp.Looks.Active!.Resources.ThemeDictionaries[theme];
                object card = resources[LookResourceKeys.Frame(LookFrameSlot.Card)]!;
                if (!look.Colors[look.VariantFor(LookVariant.Dark)].TryGetValue("Scrim", out Avalonia.Media.Color scrim))
                {
                    return [$"{lookId} has no Scrim"];
                }

                List<(string Screen, string Overlay)> dialogs = [("03-game-paused", "PauseOverlay"), ("02c-game-casual-finish", "FinishOverlay")];
                if (look.Kind == LookKind.World)
                {
                    dialogs.Add(("18e-arcade-paused", "PauseOverlay"));
                }

                foreach ((string screenId, string overlayName) in dialogs)
                {
                    Control view = Screens.All.Single(screen => screen.Id == screenId).Create(theme);
                    Window window = RenderHost.Show(view, theme, 1280, 800);
                    try
                    {
                        Grid overlay = RenderHost.Find<Grid>(window, grid => grid.Name == overlayName);
                        if (overlay.Background is not Avalonia.Media.ISolidColorBrush { Color: var color } || color != scrim)
                        {
                            problems.Add($"{lookId}, {screenId}: the scrim is {overlay.Background}, not the look's {scrim}");
                        }

                        NineSliceFrame dialog = RenderHost.Find<NineSliceFrame>(overlay, frame => frame.Classes.Contains("dialog"));
                        if (!ReferenceEquals(dialog.Skin, card))
                        {
                            problems.Add($"{lookId}, {screenId}: the dialog isn't drawn in the look's card frame");
                        }
                    }
                    finally
                    {
                        window.Close();
                        (view.DataContext as IDisposable)?.Dispose();
                        RenderHost.Pump(1);
                    }
                }

                HeadlessTestApp.Looks.Show(LookContext.Menus);
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    // Three screens a case, each settled and captured: the look gates' time for one screen, about two and a half
    // times, so a busy machine or a slow CI runner doesn't cut a case short.
    [Theory(Timeout = 300_000)]
    [MemberData(nameof(LookIds))]
    public async Task EveryGameplayScreen_IsDressedInTheLooksOwnSceneAndFrames(string lookId)
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                HeadlessTestApp.Looks.ShowLook(lookId);
                ThemeVariant theme = ThemeVariant.Light;
                var resources = (Avalonia.Controls.ResourceDictionary)HeadlessTestApp.Looks.Active!.Resources.ThemeDictionaries[theme];
                HashSet<FrameSkin> own = new(Enum.GetValues<LookFrameSlot>().Select(slot => (FrameSkin)resources[LookResourceKeys.Frame(slot)]!), ReferenceEqualityComparer.Instance);
                object scene = resources[LookResourceKeys.RoomScene(LookRoom.Game)]!;
                HashSet<LookFrameSlot> seen = [];
                foreach (string screenId in _screens)
                {
                    Control view = Screens.All.Single(screen => screen.Id == screenId).Create(theme);
                    Window window = RenderHost.Show(view, theme, 1280, 800);
                    try
                    {
                        RenderHost.SettleUntilStill(window, Screens.SettleTime);
                        string where = $"{lookId}, {screenId}";
                        LivingScene living = RenderHost.Find<LivingScene>(window, candidate => candidate.Name == "Scene");
                        if (!ReferenceEquals(living.Scene, scene))
                        {
                            problems.Add($"{where}: the scene is {(living.Scene as SceneAsset)?.Name ?? "none"}, not the look's game scene");
                        }

                        foreach (NineSliceFrame frame in RenderHost.FindAll<NineSliceFrame>(window, frame => frame.IsEffectivelyVisible && frame.Skin is not null))
                        {
                            if (!own.Contains(frame.Skin!))
                            {
                                problems.Add($"{where}: a {frame.Skin!.Slot} frame ({frame.Name ?? string.Join(' ', frame.Classes)}) shows art that is not {lookId}'s");
                            }

                            seen.Add(frame.Skin!.Slot);
                        }

                        if (screenId == "18-arcade-game")
                        {
                            problems.AddRange(SpecialTiles(window, own).Select(problem => $"{where}: {problem}"));
                        }

                        RenderHost.SaveCapture(window, Path.Combine("looks", lookId, "dressed", $"{screenId}.png"));
                    }
                    finally
                    {
                        window.Close();
                        (view.DataContext as IDisposable)?.Dispose();
                        RenderHost.Pump(1);
                    }
                }

                problems.AddRange(_gameplaySlots.Where(slot => !seen.Contains(slot)).Select(slot => $"{lookId}: no gameplay screen shows the look's {slot} frame"));
                problems.AddRange(RenderLogSink.Instance.Drain().Select(entry => $"{lookId}: {entry}"));
                HeadlessTestApp.Looks.Show(LookContext.Menus);
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    // The Gold and wildcard tiles: the shared sprite skins over the look's own tile faces.
    private static IEnumerable<string> SpecialTiles(Window window, HashSet<FrameSkin> own)
    {
        foreach ((string name, Func<ArcadeTileViewModel, bool> isSpecial, string sheet) in new (string, Func<ArcadeTileViewModel, bool>, string)[]
        {
            ("Gold", tile => tile.IsGold, FxSpriteNames.GoldShimmer),
            ("wildcard", tile => tile.IsWildcard, FxSpriteNames.WildcardSwirl),
        })
        {
            NineSliceFrame? face = RenderHost.FindAll<NineSliceFrame>(window, frame => frame.Tag is ArcadeTileViewModel tile && isSpecial(tile)).FirstOrDefault();
            if (face is null)
            {
                yield return $"the board has no {name} tile";
                continue;
            }

            if (face.Skin is null || !own.Contains(face.Skin))
            {
                yield return $"the {name} tile's face is not the look's tile";
            }

            SpriteSheetPlayer? skin = (face.Parent as Panel)?.Children.OfType<SpriteSheetPlayer>().FirstOrDefault(player => player.IsVisible);
            if (skin?.Sheet?.Manifest.Name != sheet)
            {
                yield return $"the {name} tile shows {skin?.Sheet?.Manifest.Name ?? "no skin"} over its face, not {sheet}";
            }
        }
    }
}
