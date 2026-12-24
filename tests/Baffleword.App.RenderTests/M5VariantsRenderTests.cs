// <copyright file="M5VariantsRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Core.Variants;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SkiaSharp;
using Xunit;

/// <summary>
/// M5, rendered headlessly in both themes at 800 x 600: the Play hub's Variants row; Numbers boards on 4 x 4 and on a
/// 6 x 6 board crowded with two-letter tiles; a Cipher board at the start and mid-round with its key; a found word
/// turning its letters over with the reveal rings, and reduced motion keeping the tiles still; the Cipher and Numbers
/// results; the Custom setup's variant toggles, one at a time and refused together; the variant tables and statistics;
/// How to Play; and the 26 symbols, which stay different from each other down to corner-mark size. Captures go to
/// <see cref="RenderHost.CaptureDirectory"/> (the folder in BAFFLEWORD_UI_CAPTURE_DIR when it is set).
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class M5VariantsRenderTests
{
    private const double Width = 800;
    private const double Height = 600;

    // A tile's text keeps this much room from the tile's edge on every side.
    private const double EdgeRoom = 2;

    // The smallest a two-letter Numbers tile's text may shrink to on 6 x 6, where tiles are 46 px.
    private const double SmallestNumbersFont6x6 = 12;

    // How far, in pixels, two symbols are shifted against each other to find their closest match.
    private const int SymbolShift = 2;

    // The reveal is watched a few effects steps past the end of the last ring.
    private const int RevealMarginFrames = 6;

    // The frame of the reveal saved for review: a quarter of a second in.
    private const int RevealCaptureFrame = 15;

    // The turned tiles are checked once they have had this many more frames to come to rest.
    private const int RestFrames = 30;

    // A 6 x 6 board with all six two-letter faces (a dealt Super Board has one or two), the widest numbers (V = 22 to
    // Z = 26) and a blocked square: the hardest Numbers board to fit.
    private static readonly string[][] _crowdedSuperBoard =
    [
        ["Qu", "A", "Th", "E", "W", "S"],
        ["In", "R", "O", "Er", "T", "Z"],
        ["L", "He", "N", "I", "X", "M"],
        ["An", "D", "Y", "U", Screens.BlockedSquare, "V"],
        ["B", "C", "E", "G", "K", "P"],
        ["O", "F", "H", "J", "A", "R"],
    ];

    // Paths on the STAR/ENIL/TOPS/DQuER board, as (row, column) pairs.
    private static readonly int[][] _star = [[0, 0], [0, 1], [0, 2], [0, 3]];
    private static readonly int[][] _tops = [[2, 0], [2, 1], [2, 2], [2, 3]];
    private static readonly int[][] _quote = [[3, 1], [2, 1], [2, 0], [1, 0]];
    private static readonly int[][] _note = [[1, 1], [2, 1], [2, 0], [1, 0]];

    // Paths on the crowded 6 x 6 board: OTHER (O, TH, ER) found, AND-Y (AN, D, Y) being traced.
    private static readonly int[][] _other = [[1, 2], [0, 2], [1, 3]];
    private static readonly int[][] _andy = [[3, 0], [3, 1], [3, 2]];

    private static readonly GameSetup _cipherSetup = GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher);

    // The sizes a symbol is drawn at and the share of their ink any two symbols must differ by there, however they are
    // lined up (a symbol against a copy of itself scores 0). A tile symbol on 6 x 6 is 20 px, and a two-letter tile's
    // symbols and the key's are 15 to 16 px: there the closest pair, the disc and the heart, differs by a quarter. The
    // corner marks a revealed letter keeps are 12 px, and 10 px on a two-letter tile, where only the letter beside them
    // has to be read: there the same pair differs by about a sixth.
    private static readonly (double Size, double Minimum)[] _symbolSizes = [(20, 0.2), (15, 0.2), (12, 0.12), (10, 0.12)];

    [Fact(Timeout = 60_000)]
    public async Task PlayHubVariantsRow_ShowsANumbersAndACipherCard_OnScreen_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    PlayViewModel hub = Screens.Play(lastPlayed: GameSetup.Tournament(GameMode.SuperBoard, GameVariants.Cipher));
                    Show(new PlayView { DataContext = hub }, theme, $"{name}-play-hub-variants-800x600.png", problems, window =>
                    {
                        ScrollTo(window, "VariantsSection");
                        List<NineSliceFrame> cards = RenderHost.FindAll<NineSliceFrame>(window, f => f.Classes.Contains("variant-card"));
                        Expect(problems, name, cards.Count == 2, $"two variant cards ({cards.Count})");
                        if (cards.Count != 2)
                        {
                            return;
                        }

                        Expect(problems, name, cards.TrueForAll(card => Inside(window, card)), "both cards are on screen at 800 x 600 once the row is scrolled to");
                        Expect(problems, name, Math.Abs(cards[0].Bounds.Height - cards[1].Bounds.Height) < 0.5, "the cards line up");
                        Expect(problems, name, Texts(window).Contains(PlayViewModel.VariantsTitle), "the row has its heading");
                        Expect(problems, name, ButtonsIn(cards[0], "Play Numbers").Count == 1 && ButtonsIn(cards[1], "Play Cipher").Count == 1, "each card has its Play button");
                        Expect(problems, name, Texts(cards[0]).Contains("1·26"), "the Numbers card's tile shows numbers");
                        Expect(problems, name, RenderHost.FindAll<CipherGlyph>(cards[1], g => g.IsEffectivelyVisible).Count == 1, "the Cipher card's tile shows a symbol");
                        List<RadioButton> numbersChips = Chips(cards[0]);
                        List<RadioButton> cipherChips = Chips(cards[1]);
                        Expect(problems, name, numbersChips.Count == 3 && cipherChips.Count == 3, "each card offers the three boards");
                        Expect(problems, name, numbersChips[0].IsChecked == true && numbersChips.Count(c => c.IsChecked == true) == 1, "Numbers starts on 4 x 4");
                        Expect(problems, name, cipherChips[2].IsChecked == true && cipherChips.Count(c => c.IsChecked == true) == 1, "Cipher opens on the 6 x 6 board it was last played on");
                        Expect(problems, name, Texts(cards[1]).Contains("Last played") && !Texts(cards[0]).Contains("Last played"), "only the Cipher card is marked as last played");
                        Expect(problems, name, Texts(cards[0]).Contains("3:00 timer · 3+ letters") && Texts(cards[1]).Contains("4:00 timer · 4+ letters"), "each card shows its board's Tournament rules");
                        Expect(problems, name, Texts(window).Contains(PlayViewModel.VariantsDescription), "the row says its rounds are ranked under Tournament rules");
                    });
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        ExpectNone(failures);
    }

    [Fact(Timeout = 60_000)]
    public async Task NumbersBoards_ShowEveryTilesNumbers_LegiblyOnItsTile_On4x4AndACrowded6x6_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    GameViewModel standard = Screens.NewGame(NullFxService.Instance, out _, GameSetup.Tournament(GameMode.Standard, GameVariants.Numbers));
                    Play(standard, _star, _quote);
                    Screens.Trace(standard, _tops);
                    Show(new GameView { DataContext = standard }, theme, $"{name}-numbers-4x4-800x600.png", problems, window =>
                    {
                        CheckNumbersBoard(window, standard, problems, $"{name} 4x4", smallestFont: 20);
                        Expect(problems, name, Named<TextBlock>(window, "CurrentWordLine").Text == "20 15 16 19", "the word being traced shows its numbers");
                        List<string> texts = Texts(window);
                        Expect(problems, name, texts.Contains("QUOTE") && texts.Contains("17 21 15 20 5"), "a found word shows in letters with its numbers beside it");
                        Expect(problems, name, texts.Contains("STAR") && texts.Contains("19 20 1 18"), "every found word does");
                        Expect(problems, name, standard.StyleName == "Tournament · Numbers", $"the HUD names the variant ({standard.StyleName})");
                    });

                    GameViewModel crowded = Screens.NewGame(NullFxService.Instance, out _, GameSetup.Tournament(GameMode.SuperBoard, GameVariants.Numbers), _crowdedSuperBoard);
                    Play(crowded, _other);
                    Screens.Trace(crowded, _andy);
                    Show(new GameView { DataContext = crowded }, theme, $"{name}-numbers-6x6-800x600.png", problems, window =>
                    {
                        CheckNumbersBoard(window, crowded, problems, $"{name} 6x6", smallestFont: SmallestNumbersFont6x6);
                        Expect(problems, name, Named<TextBlock>(window, "CurrentWordLine").Text == "1·14 4 25", "a traced two-letter tile keeps its numbers together");
                        List<string> texts = Texts(window);
                        Expect(problems, name, texts.Contains("OTHER") && texts.Contains("15 20 8 5 18"), "the found word shows in letters and numbers");
                        NineSliceFrame board = Named<NineSliceFrame>(window, "BoardTray");
                        Expect(problems, name, Named<ItemsControl>(window, "BoardGrid").GetVisualAncestors().Contains(board), "the board sits in its tray");
                        Expect(problems, name, Inside(window, board), "the 6 x 6 board fits the 800 x 600 window");
                    });
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        ExpectNone(failures);
    }

    [Fact(Timeout = 60_000)]
    public async Task CipherBoard_AtTheStartAndMidRound_ShowsSymbolsTheRevealedLettersAndTheKey_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    GameViewModel start = Screens.NewGame(NullFxService.Instance, out _, GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher));
                    Show(new GameView { DataContext = start }, theme, $"{name}-cipher-start-800x600.png", problems, window =>
                    {
                        CheckCipherBoard(window, start, problems, $"{name} start");
                        CipherKeyViewModel key = start.CipherKey!;
                        Expect(problems, name, key.RevealedCount == 4 && key.BoardLetterCount == 13, $"a 4 x 4 board starts with 4 of its 13 letters revealed ({key.RevealedCount} of {key.BoardLetterCount})");
                        Expect(problems, name, Named<TextBlock>(window, "CipherKeySummary").Text == "4 of 13 letters revealed", "the key counts the board's letters");
                        Expect(problems, name, key.Entries.Take(4).All(entry => entry.IsRevealed) && key.Entries.Skip(4).All(entry => !entry.IsRevealed), "the revealed letters lead the key");
                        Expect(problems, name, start.StyleName == "Tournament · Cipher", $"the HUD names the variant ({start.StyleName})");
                    });

                    GameViewModel midRound = Screens.NewGame(NullFxService.Instance, out _, GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher));
                    Play(midRound, _star);
                    HashSet<char> afterStar = [.. midRound.CipherKey!.Entries.Where(entry => entry.IsRevealed).Select(entry => entry.Letter)];
                    Play(midRound, _tops);
                    HashSet<char> newByTops = [.. "TOPS".Where(letter => !afterStar.Contains(letter))];
                    Screens.Trace(midRound, _note);
                    Show(new GameView { DataContext = midRound }, theme, $"{name}-cipher-mid-round-800x600.png", problems, window =>
                    {
                        CheckCipherBoard(window, midRound, problems, $"{name} mid-round");
                        CipherKeyViewModel key = midRound.CipherKey!;
                        Expect(problems, name, "STAROP".All(letter => key.Entries.Single(entry => entry.Letter == letter).IsRevealed), "the found words' letters are revealed");
                        Expect(problems, name, Named<TextBlock>(window, "CipherKeySummary").Text == string.Create(CultureInfo.InvariantCulture, $"{key.RevealedCount} of 13 letters revealed"), "the key's count follows the reveals");
                        Expect(problems, name, newByTops.Count > 0, "control: TOPS reveals a letter STAR did not");
                        Expect(problems, name, key.Entries.Where(entry => entry.IsNew).Select(entry => entry.Letter).ToHashSet().SetEquals(newByTops), "the key marks the letters the last word revealed");
                        Expect(problems, name, KeyEntries(window, "CipherKeyEntries").Count(entry => entry.Classes.Contains("new")) == newByTops.Count, "and shows those marks");
                        CheckTracedWord(window, midRound, problems, name);
                    });
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        ExpectNone(failures);
    }

    [Fact(Timeout = 60_000)]
    public async Task ACipherSuperBoard_KeepsItsSymbolsMarksAndWholeKeyLegible_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);

                    // Every letter of the alphabet is on this board, so the key is as long as it gets.
                    GameViewModel crowded = Screens.NewGame(NullFxService.Instance, out _, GameSetup.Tournament(GameMode.SuperBoard, GameVariants.Cipher), _crowdedSuperBoard);
                    Play(crowded, _other);
                    Screens.Trace(crowded, _andy);
                    Show(new GameView { DataContext = crowded }, theme, $"{name}-cipher-6x6-800x600.png", problems, window =>
                    {
                        CheckCipherBoard(window, crowded, problems, $"{name} 6x6");
                        CipherKeyViewModel key = crowded.CipherKey!;
                        Expect(problems, name, key.BoardLetterCount == 26, $"every letter is on this board ({key.BoardLetterCount})");
                        Expect(problems, name, "OTHER".All(letter => key.Entries.Single(entry => entry.Letter == letter).IsRevealed), "OTHER revealed its letters, a two-letter tile's included");
                        List<CipherGlyph> symbols = RenderHost.FindAll<CipherGlyph>(Named<ItemsControl>(window, "LetterGrid"), g => g.IsEffectivelyVisible && g.Classes.Contains("tile-symbol"));
                        Expect(problems, name, symbols.Count > 0 && symbols.TrueForAll(g => g.Size >= 15), "every tile symbol is drawn at 15 px or more, two-letter tiles' too");
                        CheckTracedWord(window, crowded, problems, name);
                    });
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        ExpectNone(failures);
    }

    // One case per theme: the reveal is rendered frame by frame, so each theme gets its own time budget.
    [Theory(Timeout = 60_000)]
    [InlineData("light")]
    [InlineData("dark")]
    public async Task AFoundWord_TurnsItsLettersOverEverywhere_WithTheRevealRings_AndReducedMotionKeepsTheTilesStill(string themeName)
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes.Where(t => RenderHost.Name(t) == themeName))
                {
                    string name = RenderHost.Name(theme);

                    // The rings, with the tiles held still, so the pixels around each face change only by its ring (a
                    // turning tile overshoots its face).
                    using (GameFxScene still = GameFxScene.Show(theme, reducedMotion: false, _cipherSetup, Width, Height, steppedClock: true))
                    {
                        still.HoldTilesStill();
                        RevealWatch watch = WatchReveal(still, problems, name, $"{name}-cipher-reveal-800x600.png");
                        foreach ((int index, int ring) in watch.Rings)
                        {
                            Expect(problems, name, ring > 100, $"tile {index} gets a reveal ring ({ring} pixels changed around its face)");
                        }
                    }

                    // The turn: every tile off the word that the word revealed turns over, then rests flat on its letter.
                    using (GameFxScene turning = GameFxScene.Show(theme, reducedMotion: false, _cipherSetup, Width, Height, steppedClock: true))
                    {
                        RevealWatch watch = WatchReveal(turning, problems, name, capture: null);
                        foreach ((int index, double narrowest) in watch.Narrowest)
                        {
                            Expect(problems, name, narrowest < 0.5, string.Create(CultureInfo.InvariantCulture, $"tile {index} turns over (narrowest {narrowest:F3})"));
                        }

                        turning.Step(RestFrames);
                        foreach (int index in watch.Narrowest.Keys)
                        {
                            double scaleX = GameFxScene.Juice(Slot(turning, index)).Scale.ScaleX;
                            Expect(problems, name, Math.Abs(scaleX - 1) < 1e-6, string.Create(CultureInfo.InvariantCulture, $"tile {index} rests flat once revealed (scale {scaleX:F3})"));
                            TileGlyph letter = RenderHost.Find<TileGlyph>(Slot(turning, index), g => g.IsEffectivelyVisible && g.Classes.Contains("tile-letter"));
                            Expect(problems, name, letter.Text == turning.ViewModel.Tiles[index].Letter, $"tile {index} shows its letter");
                        }

                        Expect(problems, name, turning.Overlay.Diagnostics.LastError is null && turning.Underlay.Diagnostics.LastError is null, "the effect layers render without errors");
                    }

                    // Reduced motion: the rings still mark the reveal, and no tile moves.
                    using (GameFxScene reduced = GameFxScene.Show(theme, reducedMotion: true, _cipherSetup, Width, Height, steppedClock: true))
                    {
                        RevealWatch watch = WatchReveal(reduced, problems, name + " reduced motion", capture: null);
                        foreach ((int index, int ring) in watch.Rings)
                        {
                            Expect(problems, name, ring > 100, $"reduced motion: tile {index} still gets a reveal ring ({ring} pixels changed)");
                            Expect(problems, name, Math.Abs(watch.Narrowest[index] - 1) < 1e-9, string.Create(CultureInfo.InvariantCulture, $"reduced motion: tile {index} never moves (narrowest {watch.Narrowest[index]:F3})"));
                        }
                    }
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        ExpectNone(failures);
    }

    [Fact(Timeout = 60_000)]
    public async Task CipherAndNumbersResults_ShowTheVariant_AndCipherShowsTheRevealsAndTheWholeKey_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    RoundResultsViewModel partial = Results(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), "STAR", "TOPS", "NOTE", "RAIL");
                    Show(new RoundResultsView { DataContext = partial }, theme, $"{name}-cipher-results-800x600.png", problems, window =>
                    {
                        ScrollTo(window, "CipherResultsPanel");
                        NineSliceFrame panel = Named<NineSliceFrame>(window, "CipherResultsPanel");
                        Expect(problems, name, panel.IsEffectivelyVisible && Inside(window, panel), "the whole key shows on screen");
                        Expect(problems, name, Named<TextBlock>(window, "CipherSummaryLine").Text == $"You revealed {partial.CipherKey!.RevealedCount} of the board's 13 letters.", "it says how many letters were revealed");
                        List<Border> entries = KeyEntries(window, "CipherResultsKey");
                        Expect(problems, name, entries.Count == 13, $"the key lists every letter on the board ({entries.Count})");
                        Expect(problems, name, entries.Count(e => e.Classes.Contains("missed")) == 13 - partial.CipherKey!.RevealedCount, "the letters never revealed are marked");
                        Expect(problems, name, entries.TrueForAll(e => Texts(e).Any(t => t.Length == 1 && char.IsAsciiLetterUpper(t[0]))) && entries.TrueForAll(e => RenderHost.FindAll<CipherGlyph>(e, g => g.IsEffectivelyVisible).Count == 1), "every line shows its letter and its symbol");
                        Expect(problems, name, !Named<Border>(window, "CipherSolvedBanner").IsEffectivelyVisible, "no solved banner for a partial key");
                        Expect(problems, name, Texts(window).Contains("Tournament · Cipher · Standard"), "the subtitle names the variant");
                    });

                    string[] everyLetter = ["STAR", "TOPS", "NOTE", "RAIL", "QUOTED"];
                    Show(new RoundResultsView { DataContext = Results(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), everyLetter) }, theme, $"{name}-cipher-results-solved-800x600.png", problems, window =>
                    {
                        Border banner = Named<Border>(window, "CipherSolvedBanner");
                        Expect(problems, name, banner.IsEffectivelyVisible && Inside(window, banner), "a solved key is celebrated at the top");
                    });
                    Show(new RoundResultsView { DataContext = Results(GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher), everyLetter) }, theme, null, problems, window =>
                    {
                        ScrollTo(window, "CipherResultsPanel");
                        Expect(problems, name, Named<TextBlock>(window, "CipherSummaryLine").Text == "You revealed all 13 of the board's letters.", "it says every letter was revealed");
                        Expect(problems, name, KeyEntries(window, "CipherResultsKey").TrueForAll(e => !e.Classes.Contains("missed")), "no letter is marked as missed");
                    });

                    RoundResultsViewModel numbers = Results(GameSetup.Tournament(GameMode.Standard, GameVariants.Numbers), "QUOTES", "STAR");
                    Show(new RoundResultsView { DataContext = numbers }, theme, $"{name}-numbers-results-800x600.png", problems, window =>
                    {
                        List<string> texts = Texts(window);
                        Expect(problems, name, texts.Contains("Tournament · Numbers · Standard"), "the subtitle names the variant");
                        Expect(problems, name, texts.Contains("QUOTES") && texts.Contains("17 21 15 20 5 19"), "each found word shows its numbers beside it");
                        Expect(problems, name, !Named<NineSliceFrame>(window, "CipherResultsPanel").IsEffectivelyVisible, "no key outside Cipher");
                    });
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        ExpectNone(failures);
    }

    [Fact(Timeout = 60_000)]
    public async Task CustomSetup_VariantToggles_FitTheMinimumWindow_AndBothTogetherAreRefused_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    CustomSetupViewModel setup = Screens.CustomSetup(GameSetup.Custom(GameMode.BigBoard, TimeSpan.FromMinutes(5), 4, hintsEnabled: true, GameVariants.Cipher));
                    Window window = RenderHost.Show(new CustomSetupView { DataContext = setup }, theme, Width, Height);
                    try
                    {
                        RenderHost.Pump(4);
                        CheckBox numbersToggle = Named<CheckBox>(window, "NumbersToggle");
                        CheckBox cipherToggle = Named<CheckBox>(window, "CipherToggle");
                        Button start = Named<Button>(window, "StartButton");
                        Expect(problems, name, Inside(window, numbersToggle) && Inside(window, cipherToggle), "both toggles are on screen without scrolling");
                        Expect(problems, name, cipherToggle.IsChecked == true && numbersToggle.IsChecked != true, "the last Custom variant comes back");
                        Expect(problems, name, Named<TextBlock>(window, "SummaryLine").Text == "5 × 5 · 5:00 timer · words of 4+ letters · hints on · Cipher", "the summary names the variant");
                        Expect(problems, name, start.IsEffectivelyEnabled && Inside(window, start), "one variant can start");
                        ScrollViewer scroller = RenderHost.Find<ScrollViewer>(window);
                        Expect(problems, name, scroller.Extent.Height <= scroller.Viewport.Height + 0.5, $"the setup still fits without scrolling ({scroller.Extent.Height:F0} > {scroller.Viewport.Height:F0})");
                        problems.AddRange(ThemeRenderTests.LowContrastText(window).Select(p => $"{name} one variant: {p}"));
                        RenderHost.SaveCapture(window, $"{name}-custom-setup-variants-800x600.png");

                        setup.NumbersEnabled = true;
                        RenderHost.Pump(4);
                        TextBlock reason = Named<TextBlock>(window, "ValidationLine");
                        Expect(problems, name, reason.IsEffectivelyVisible && Inside(window, reason), "the refusal shows on screen");
                        Expect(problems, name, reason.TranslatePoint(new Point(0, reason.Bounds.Height), scroller)!.Value.Y <= scroller.Viewport.Height, "all of it, not cut off by the footer");
                        Expect(problems, name, reason.Text == VariantRules.CombinedVariantsProblem, $"it gives the reason ('{reason.Text}')");
                        Expect(problems, name, !start.IsEffectivelyEnabled, "Start waits until one variant is off");
                        problems.AddRange(ThemeRenderTests.LowContrastText(window).Select(p => $"{name} both variants: {p}"));
                        RenderHost.SaveCapture(window, $"{name}-custom-setup-both-variants-refused-800x600.png");

                        setup.CipherEnabled = false;
                        RenderHost.Pump(4);
                        Expect(problems, name, start.IsEffectivelyEnabled && !reason.IsEffectivelyVisible, "turning one off clears the refusal");
                    }
                    finally
                    {
                        window.Close();
                        RenderHost.Pump(1);
                    }
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        ExpectNone(failures);
    }

    [Fact(Timeout = 60_000)]
    public async Task HowToPlay_TheVariantTables_AndTheVariantStatistics_AreCapturedInBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    Show(new HowToPlayView { DataContext = Screens.HowToPlayAt("Variants") }, theme, $"{name}-how-to-play-variants-800x600.png", problems, window =>
                    {
                        string all = string.Join(" ", Texts(window));
                        Expect(problems, name, Inside(window, RenderHost.Find<TextBlock>(window, t => t.Text == "Numbers")), "the Variants tab shows Numbers");
                        Expect(problems, name, all.Contains("A is 1, B is 2", StringComparison.Ordinal) && all.Contains("TH is 20·8 and QU is 17·21", StringComparison.Ordinal), "How to Play explains the numbers and two-letter tiles");
                        Expect(problems, name, all.Contains("A round uses one variant at most", StringComparison.Ordinal), "it says the variants do not combine");
                    });
                    Show(new HowToPlayView { DataContext = Screens.HowToPlayAt("Variants") }, theme, $"{name}-how-to-play-cipher-800x600.png", problems, window =>
                    {
                        TextBlock cipherHeading = RenderHost.Find<TextBlock>(window, t => t.Text == "Cipher" && t.Classes.Contains("guide-heading"));
                        ScrollViewer guide = cipherHeading.GetVisualAncestors().OfType<ScrollViewer>().First();
                        guide.Offset = new Vector(0, Math.Max(0, (cipherHeading.TranslatePoint(default, (Visual)guide.Content!) ?? default).Y - 8));
                        RenderHost.Pump(6);
                        string all = string.Join(" ", Texts(window));
                        Expect(problems, name, Inside(window, cipherHeading), "the Cipher section scrolls into view");
                        Expect(problems, name, all.Contains("4 on 4 × 4, 5 on 5 × 5 and 6 on 6 × 6", StringComparison.Ordinal) && all.Contains("never reveal a letter", StringComparison.Ordinal) && all.Contains("Codebreaker", StringComparison.Ordinal), "it explains the start reveals, hints and the achievements");
                        string example = all.Split(' ').Single(word => word.StartsWith("C4-", StringComparison.Ordinal)).TrimEnd(',');
                        Expect(problems, name, BoardCode.TryParse(example, out BoardCode code) && code.Variant == GameVariants.Cipher, $"the example Cipher code ({example}) is a real Cipher code");
                    });

                    HighScoresViewModel scores = VariantHighScores();
                    scores.ShowCipherCommand.Execute(null);
                    RenderHost.PumpUntil(() => scores.LoadTask.IsCompleted && scores.Scores.Count == 3, "the Cipher table");
                    Show(new HighScoresView { DataContext = scores }, theme, $"{name}-high-scores-cipher-800x600.png", problems, window =>
                    {
                        Expect(problems, name, Named<UniformGrid>(window, "VariantTabs").IsEffectivelyVisible, "the variant tabs show for the Tournament table");
                        Expect(problems, name, Texts(window).Contains("Cipher rounds on a fresh board: official timers and word lengths, ranked apart."), "the Cipher table says what it holds");
                    });

                    StatisticsViewModel statistics = VariantStatistics();
                    statistics.Variants.Single(tab => tab.Label == "Numbers").SelectCommand.Execute(null);
                    RenderHost.PumpUntil(() => statistics.LoadTask.IsCompleted && statistics.RoundsPlayedText == "6", "the Numbers statistics");
                    Show(new StatisticsView { DataContext = statistics }, theme, $"{name}-statistics-numbers-800x600.png", problems, window =>
                    {
                        Expect(problems, name, Texts(window).Contains("Every play style on every board, in Numbers"), "the Numbers tab shows");
                        Expect(problems, name, Inside(window, Named<ItemsControl>(window, "VariantTabs")), "the variant tabs are on screen");
                    });
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        ExpectNone(failures);
    }

    [Fact(Timeout = 60_000)]
    public async Task TheCipherSymbols_AreAllDifferent_AtTileSizeAndAtCornerMarkSize()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                Expect(problems, "symbols", CipherGlyphShapes.All.Select(shape => shape.Name).SequenceEqual(CipherSymbols.Names), "every drawing to be the symbol a screen reader names");
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);

                    // A sheet to look over: every symbol with its name, at tile size.
                    Show(SymbolSheet(), theme, $"{name}-cipher-symbols-800x600.png", problems, _ => { });

                    foreach ((double size, double minimum) in _symbolSizes)
                    {
                        List<bool[]> masks = SymbolMasks(theme, size);
                        for (int a = 0; a < masks.Count; a++)
                        {
                            int covered = masks[a].Count(on => on);
                            Expect(problems, name, covered > size, string.Create(CultureInfo.InvariantCulture, $"{CipherSymbols.NameOf(a)} at {size} px draws something ({covered} pixels)"));
                            for (int b = a + 1; b < masks.Count; b++)
                            {
                                double difference = Difference(masks[a], masks[b]);
                                Expect(problems, name, difference >= minimum, string.Create(CultureInfo.InvariantCulture, $"{CipherSymbols.NameOf(a)} and {CipherSymbols.NameOf(b)} differ by at least {minimum:P0} at {size} px ({difference:P0})"));
                            }
                        }
                    }
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        ExpectNone(failures);
    }

    private static void ExpectNone(List<string> failures) =>
        failures.Should().BeEmpty("every check should hold, and these did not:{0}{1}", Environment.NewLine, string.Join(Environment.NewLine, failures));

    private static void Play(GameViewModel game, params int[][][] words)
    {
        foreach (int[][] word in words)
        {
            Screens.Trace(game, word);
            game.EndDragSelection();
        }
    }

    private static void CheckNumbersBoard(Window window, GameViewModel game, List<string> problems, string name, double smallestFont)
    {
        List<Panel> slots = Slots(window);
        List<NineSliceFrame> faces = Faces(window);
        List<Color> faceColors = TileFaces.MiddleColors(window, faces);
        Expect(problems, name, slots.Count == game.Tiles.Count && faces.Count == game.Tiles.Count, $"a slot and a face per tile ({slots.Count}, {faces.Count})");
        for (int i = 0; i < Math.Min(slots.Count, faces.Count); i++)
        {
            TileViewModel tile = (TileViewModel)slots[i].DataContext!;
            List<TileGlyph> glyphs = RenderHost.FindAll<TileGlyph>(slots[i], g => g.IsEffectivelyVisible);
            if (tile.IsBlocked)
            {
                Expect(problems, name, glyphs.TrueForAll(g => string.IsNullOrEmpty(g.Text)), "a blocked square shows no number");
                continue;
            }

            string expected = NumbersVariant.FaceText(tile.Letter);
            if (glyphs.Count != 1 || glyphs[0].Text != expected)
            {
                problems.Add($"{name}: tile {tile.Letter} shows [{string.Join(", ", glyphs.Select(g => g.Text))}], expected {expected}");
                continue;
            }

            TileGlyph glyph = glyphs[0];
            Rect face = InWindow(faces[i], window);

            // The text's own measured size, centered where it is drawn: the arranged bounds are clamped to the slot, so
            // text wider than its tile would still look as if it fitted.
            Rect slot = InWindow(glyph, window);
            Rect text = new Rect(glyph.DesiredSize).WithX(slot.Center.X - (glyph.DesiredSize.Width / 2)).WithY(slot.Center.Y - (glyph.DesiredSize.Height / 2));
            Expect(problems, name, face.Deflate(EdgeRoom).Contains(text), string.Create(CultureInfo.InvariantCulture, $"{expected} fits its tile ({text} in {face})"));
            Expect(problems, name, glyph.DrawnFontSize >= smallestFont, string.Create(CultureInfo.InvariantCulture, $"{expected} is drawn at {glyph.DrawnFontSize:F1} px, at least {smallestFont}"));
            Expect(problems, name, tile.Letter.Length > 1 || Math.Abs(glyph.DrawnFontSize - glyph.FontSize) < 0.01, $"a one-letter tile ({expected}) keeps the board's font size");
            CheckContrast(problems, name, expected, glyph.Foreground, faceColors[i], Wcag.MinimumTextContrast);
        }
    }

    private static void CheckCipherBoard(Window window, GameViewModel game, List<string> problems, string name)
    {
        List<Panel> slots = Slots(window);
        List<NineSliceFrame> faces = Faces(window);
        List<Color> faceColors = TileFaces.MiddleColors(window, faces);
        CipherKeyViewModel key = game.CipherKey!;
        HashSet<char> hidden = [.. key.Entries.Where(entry => !entry.IsRevealed).Select(entry => entry.Letter)];
        for (int i = 0; i < Math.Min(slots.Count, faces.Count); i++)
        {
            TileViewModel tile = (TileViewModel)slots[i].DataContext!;
            Rect face = InWindow(faces[i], window);
            List<TileGlyph> letters = RenderHost.FindAll<TileGlyph>(slots[i], g => g.IsEffectivelyVisible && !string.IsNullOrEmpty(g.Text));
            List<CipherGlyph> symbols = RenderHost.FindAll<CipherGlyph>(slots[i], g => g.IsEffectivelyVisible && g.Classes.Contains("tile-symbol"));
            List<CipherGlyph> marks = RenderHost.FindAll<CipherGlyph>(slots[i], g => g.IsEffectivelyVisible && g.Classes.Contains("tile-mark"));
            Expect(problems, name, letters.TrueForAll(g => g.Text!.All(c => !hidden.Contains(c))), $"tile {i} never shows a hidden letter");
            foreach (CipherCellViewModel cell in tile.CipherCells)
            {
                if (cell.IsHidden)
                {
                    Expect(problems, name, symbols.Exists(g => g.Symbol == cell.Symbol), $"tile {i} shows the {cell.SymbolName} for its hidden letter");
                }
                else
                {
                    Expect(problems, name, letters.Exists(g => g.Text == cell.LetterText), $"tile {i} shows its revealed {cell.Letter}");
                    Expect(problems, name, marks.Exists(g => g.Symbol == cell.Symbol), $"tile {i} keeps the {cell.SymbolName} as a corner mark");
                }
            }

            foreach (CipherGlyph symbol in symbols)
            {
                Expect(problems, name, face.Deflate(EdgeRoom).Contains(InWindow(symbol, window)), $"tile {i}'s {CipherSymbols.NameOf(symbol.Symbol)} fits its tile");
                CheckContrast(problems, name, $"tile {i}'s {CipherSymbols.NameOf(symbol.Symbol)}", symbol.Foreground, faceColors[i], Wcag.MinimumTextContrast);
            }

            foreach (CipherGlyph mark in marks)
            {
                Rect at = InWindow(mark, window);
                Expect(problems, name, face.Contains(at) && at.Center.X > face.Center.X && at.Center.Y < face.Center.Y, $"tile {i}'s mark sits in the top right corner");
                CheckContrast(problems, name, $"tile {i}'s corner mark", mark.Foreground, faceColors[i], 3.0);
            }
        }

        NineSliceFrame panel = Named<NineSliceFrame>(window, "CipherKeyPanel");
        Expect(problems, name, panel.IsEffectivelyVisible && Inside(window, panel), "the Cipher key is on screen beside the board");
        List<Border> entries = KeyEntries(window, "CipherKeyEntries");
        Expect(problems, name, entries.Count == key.BoardLetterCount, $"the key has a line per board letter ({entries.Count})");
        Expect(problems, name, entries.TrueForAll(entry => Inside(window, entry)), "every line of the key is on screen");
        ScrollViewer keyScroller = Named<ItemsControl>(window, "CipherKeyEntries").GetVisualAncestors().OfType<ScrollViewer>().First();
        Expect(problems, name, keyScroller.Extent.Height <= keyScroller.Viewport.Height + 0.5, string.Create(CultureInfo.InvariantCulture, $"the whole key shows without scrolling ({keyScroller.Extent.Height:F0} in {keyScroller.Viewport.Height:F0})"));
        Expect(problems, name, Texts(panel).All(text => text.Length != 1 || !hidden.Contains(text[0])), "the key never names a hidden letter");
        Expect(problems, name, entries.Count(entry => Texts(entry).Contains(CipherKeyEntryViewModel.HiddenLetterText)) == hidden.Count, "a hidden letter shows as ? beside its symbol");
    }

    private static void CheckTracedWord(Window window, GameViewModel game, List<string> problems, string name)
    {
        ItemsControl line = Named<ItemsControl>(window, "CipherWordLine");
        Expect(problems, name, line.IsEffectivelyVisible && !Named<TextBlock>(window, "CurrentWordLine").IsEffectivelyVisible, "a Cipher round shows the traced word as tokens");
        List<WordTokenViewModel> expected = [.. WordTokenViewModel.From(game.Tiles.Where(t => t.IsSelected).OrderBy(t => t.SelectionOrder).SelectMany(t => t.CipherCells))];
        List<string> shown = [];
        foreach (ContentPresenter token in line.GetVisualDescendants().OfType<ContentPresenter>().Where(p => p.DataContext is WordTokenViewModel))
        {
            TextBlock? text = RenderHost.FindAll<TextBlock>(token, t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)).FirstOrDefault();
            CipherGlyph? symbol = RenderHost.FindAll<CipherGlyph>(token, g => g.IsEffectivelyVisible).FirstOrDefault();
            shown.Add(text is not null ? text.Text! : "#" + symbol?.Symbol.ToString(CultureInfo.InvariantCulture));
        }

        List<string> wanted = [.. expected.Select(t => t.IsText ? t.Text : "#" + t.Symbol.ToString(CultureInfo.InvariantCulture))];
        Expect(problems, name, shown.SequenceEqual(wanted), $"the traced word shows [{string.Join(" ", shown)}], as the tiles do [{string.Join(" ", wanted)}]");
        Expect(problems, name, expected.Exists(t => t.IsSymbol), "control: the traced word includes a hidden letter");
    }

    private static void CheckContrast(List<string> problems, string name, string what, IBrush? foreground, Color paper, double minimum)
    {
        if (foreground is null)
        {
            problems.Add($"{name}: {what} has no colors");
            return;
        }

        // The tile's color is read from its rendered face (see TileFaces): the look's art, not a brush.
        Color ink = RenderHost.Colors(foreground).Single();
        double ratio = Wcag.ContrastRatio(Wcag.Over(ink, paper), paper);
        Expect(problems, name, ratio >= minimum, string.Create(CultureInfo.InvariantCulture, $"{what} contrasts {ratio:F2}:1 with its tile {Wcag.Hex(paper)}, at least {minimum:F1}:1"));
    }

    private static List<int> RevealedElsewhere(GameViewModel game, int[][] word)
    {
        HashSet<int> path = [.. word.Select(cell => (cell[0] * game.BoardColumns) + cell[1])];
        HashSet<char> letters = [.. path.SelectMany(index => game.Tiles[index].CipherCells).Where(cell => cell.IsHidden).Select(cell => cell.Letter)];
        return [.. Enumerable.Range(0, game.Tiles.Count).Where(index => !path.Contains(index) && game.Tiles[index].CipherCells.Any(cell => letters.Contains(cell.Letter)))];
    }

    private static RevealWatch WatchReveal(GameFxScene scene, List<string> problems, string name, string? capture)
    {
        List<int> elsewhere = RevealedElsewhere(scene.ViewModel, _star);
        Expect(problems, name, elsewhere.Count > 0, "control: STAR reveals a letter on a tile off its path");
        Dictionary<int, Rect> faces = elsewhere.ToDictionary(index => index, scene.FaceInWindow);
        var watch = new RevealWatch(elsewhere.ToDictionary(index => index, _ => 0), elsewhere.ToDictionary(index => index, _ => 1.0));
        scene.Step(1);
        RawFrame before = RawFrame.Last(scene.Window);

        // The reveal runs across the board, a tile every RevealStagger (the word's own tiles and the tiles elsewhere
        // showing its letters each take a turn), each ring lasting its overlay's duration. On the stepped clock the
        // word's effects reach the layers before any time passes; then every frame of the reveal is rendered at its own
        // moment, one effects step apart, at any machine speed, until the last ring has ended. Each tile's biggest ring
        // and narrowest turn are kept.
        scene.Trace(_star);
        scene.ViewModel.EndDragSelection();
        scene.RenderNow();
        int turns = _star.Length + elsewhere.Count;
        double revealSeconds = ((turns - 1) * ClassicPresets.RevealStagger) + ClassicPresets.CipherReveal.Overlay.Duration;
        int frames = (int)Math.Ceiling(revealSeconds / FxClock.StepSeconds) + RevealMarginFrames;
        for (int frame = 1; frame <= frames; frame++)
        {
            scene.Step(1);
            foreach (int index in elsewhere.Where(index => Slot(scene, index).RenderTransform is not null))
            {
                watch.Narrowest[index] = Math.Min(watch.Narrowest[index], GameFxScene.Juice(Slot(scene, index)).Scale.ScaleX);
            }

            RawFrame shown = RawFrame.Last(scene.Window);
            foreach (int index in elsewhere)
            {
                watch.Rings[index] = Math.Max(watch.Rings[index], RingPixels(before, shown, faces[index]));
            }

            // A quarter of a second in, the rings are out on the first tiles and starting on the last. (Saving renders
            // again, but no time passes on the stepped clock.)
            if (capture is not null && frame == RevealCaptureFrame)
            {
                RenderHost.SaveCapture(scene.Window, capture);
            }
        }

        return watch;
    }

    private static Control Slot(GameFxScene scene, int index) =>
        ((ContentPresenter)scene.LetterGrid.ContainerFromIndex(index)!).Child!;

    private static RoundResultsViewModel Results(GameSetup setup, params string[] found)
    {
        string[] rows = ["STAR", "ENIL", "TOPS", "DQER"];
        BoardCell[][] cells = [.. rows.Select((row, r) => row.Select((letter, c) => new BoardCell(letter == 'Q' ? "Qu" : letter.ToString(), r, c)).ToArray())];
        var round = new GameRound(new GameBoard(cells), setup) { BoardSeed = Screens.ExampleSeed, AllPossibleWords = Screens.BoardWords, TotalPossibleWords = Screens.BoardWords.Count };
        foreach (string word in found)
        {
            round.AddWordResult(new WordResult(word, WordStatus.Valid, word.Length - 2));
        }

        var viewModel = new RoundResultsViewModel(Screens.Navigation(), new Mock<IGameSession>().Object, new Mock<IClipboardService>().Object, NullLogger<RoundResultsViewModel>.Instance);
        viewModel.LoadResults(round, isNewHighScore: false);
        return viewModel;
    }

    private static HighScoresViewModel VariantHighScores()
    {
        var service = new Mock<IHighScoreService>();
        service.Setup(s => s.GetTopScoresAsync(It.IsAny<HighScoreTable>(), It.IsAny<int>())).ReturnsAsync([]);
        service.Setup(s => s.GetTopScoresAsync(HighScoreTable.Tournament(GameMode.Standard, GameVariants.Cipher), It.IsAny<int>())).ReturnsAsync(
        [
            Entry(164, "STRAINER"),
            Entry(122, "RETAINS"),
            Entry(96, "STAIN"),
        ]);
        return new HighScoresViewModel(service.Object, Screens.Daily(), Screens.Navigation(), NullLogger<HighScoresViewModel>.Instance);

        static HighScoreEntry Entry(int score, string longest) => new()
        {
            Score = score,
            WordsFound = score / 5,
            LongestWord = longest,
            CompletionPercentage = score / 4.0,
            GameMode = GameMode.Standard,
            TimerDuration = TimeSpan.FromMinutes(3),
            AchievedAt = new DateTime(2026, 10, 19, 20, 30, 0, DateTimeKind.Utc),
        };
    }

    private static StatisticsViewModel VariantStatistics()
    {
        var service = new Mock<IStatisticsService>();
        service.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics { TotalRoundsPlayed = 37 });
        service.Setup(s => s.GetStatisticsAsync(null, null, GameVariants.Numbers)).ReturnsAsync(new GameStatistics
        {
            TotalRoundsPlayed = 6,
            RankedRoundsPlayed = 6,
            TotalScore = 412,
            HighestRoundScore = 103,
            TotalWordsFound = 131,
            LongestWordEver = "TRAINERS",
            BestCompletionPercentage = 31.5,
            TotalPlayTime = new TimeSpan(0, 18, 0),
        });
        var viewModel = new StatisticsViewModel(service.Object, Screens.Navigation(), NullLogger<StatisticsViewModel>.Instance);
        RenderHost.PumpUntil(() => viewModel.LoadTask.IsCompleted, "statistics");
        return viewModel;
    }

    private static UserControl SymbolSheet()
    {
        var grid = new UniformGrid { Columns = 7 };
        for (int symbol = 0; symbol < CipherSymbols.Count; symbol++)
        {
            var cell = new StackPanel { Spacing = 4, Margin = new Thickness(6) };
            var tile = new NineSliceFrame { Classes = { "tile" }, Width = 56, Height = 56, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center };
            tile.Child = new CipherGlyph { Classes = { "tile-symbol" }, Symbol = symbol, Size = 30, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            cell.Children.Add(tile);
            cell.Children.Add(new TextBlock { Text = CipherSymbols.NameOf(symbol), Classes = { "caption" }, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center });
            grid.Children.Add(cell);
        }

        // Laid out on a card, as the key and the How to Play tables show them.
        return new UserControl { Content = new NineSliceFrame { Classes = { "card" }, Margin = new Thickness(16), Child = grid } };
    }

    private static List<bool[]> SymbolMasks(ThemeVariant theme, double size)
    {
        // Each symbol alone in its own cell, black on white with no halo, so its pixels are its shape.
        int cell = (int)Math.Ceiling(size) + 8;
        var canvas = new Canvas { Width = cell * CipherSymbols.Count, Height = cell, Background = Brushes.White };
        for (int symbol = 0; symbol < CipherSymbols.Count; symbol++)
        {
            var glyph = new CipherGlyph { Symbol = symbol, Size = size, Foreground = Brushes.Black, HaloRatio = 0 };
            Canvas.SetLeft(glyph, (symbol * cell) + 4);
            Canvas.SetTop(glyph, 4);
            canvas.Children.Add(glyph);
        }

        Window window = RenderHost.Show(canvas, theme, canvas.Width, canvas.Height);
        try
        {
            RenderHost.Pump(3);
            using Bitmap frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No frame was rendered.");
            using SKBitmap pixels = GameFxScene.Decode(frame);
            Point origin = canvas.TranslatePoint(default, window) ?? default;
            List<bool[]> masks = [];
            for (int symbol = 0; symbol < CipherSymbols.Count; symbol++)
            {
                bool[] mask = new bool[cell * cell];
                for (int y = 0; y < cell; y++)
                {
                    for (int x = 0; x < cell; x++)
                    {
                        SKColor pixel = pixels.GetPixel((int)origin.X + (symbol * cell) + x, (int)origin.Y + y);
                        mask[(y * cell) + x] = pixel.Red + pixel.Green + pixel.Blue < 3 * 160;
                    }
                }

                masks.Add(mask);
            }

            return masks;
        }
        finally
        {
            window.Close();
            RenderHost.Pump(1);
        }
    }

    private static double Difference(bool[] a, bool[] b)
    {
        // However the two are lined up (within two pixels either way), this share of their ink differs: a symbol drawn
        // twice, or a pixel off, scores near zero.
        int cell = (int)Math.Sqrt(a.Length);
        double least = 1;
        for (int dy = -SymbolShift; dy <= SymbolShift; dy++)
        {
            for (int dx = -SymbolShift; dx <= SymbolShift; dx++)
            {
                least = Math.Min(least, Difference(a, b, cell, dx, dy));
            }
        }

        return least;
    }

    private static double Difference(bool[] a, bool[] b, int cell, int dx, int dy)
    {
        int either = 0;
        int one = 0;
        for (int y = 0; y < cell; y++)
        {
            for (int x = 0; x < cell; x++)
            {
                int bx = x + dx;
                int by = y + dy;
                bool p = a[(y * cell) + x];
                bool q = bx >= 0 && by >= 0 && bx < cell && by < cell && b[(by * cell) + bx];
                either += p || q ? 1 : 0;
                one += p != q ? 1 : 0;
            }
        }

        return either == 0 ? 0 : one / (double)either;
    }

    private static int RingPixels(RawFrame before, RawFrame during, Rect face)
    {
        // The ring pops out from the tile's edge to about an eighth of a tile beyond it; on a board held still, only the
        // rings and their twinkles change the pixels around a tile's face.
        const double Reach = 10;
        return before.ChangedPixels(during, face.Inflate(Reach)) - before.ChangedPixels(during, face);
    }

    private static void Show(Control view, ThemeVariant theme, string? file, List<string> problems, Action<Window> inspect)
    {
        Window window = RenderHost.Show(view, theme, Width, Height);
        try
        {
            RenderHost.Pump(4);
            inspect(window);
            RenderHost.Pump(2);
            problems.AddRange(ThemeRenderTests.LowContrastText(window).Select(p => $"{file ?? view.GetType().Name}: {p}"));
            if (file is not null)
            {
                RenderHost.SaveCapture(window, file);
            }
        }
        finally
        {
            window.Close();
            (view.DataContext as IDisposable)?.Dispose();
            RenderHost.Pump(1);
        }
    }

    private static void ScrollTo(Window window, string name)
    {
        Control target = RenderHost.Find<Control>(window, c => c.Name == name);
        ScrollViewer scroller = target.GetVisualAncestors().OfType<ScrollViewer>().First();
        Point top = target.TranslatePoint(default, (Visual)scroller.Content!) ?? default;
        scroller.Offset = new Vector(0, Math.Clamp(top.Y - 8, 0, Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height)));
        RenderHost.Pump(6);
    }

    private static List<Panel> Slots(Visual root) => RenderHost.FindAll<Panel>(root, p => p.Classes.Contains("tile-slot"));

    private static List<NineSliceFrame> Faces(Visual root) => RenderHost.FindAll<NineSliceFrame>(root, f => f.Classes.Contains("tile"));

    private static List<Border> KeyEntries(Visual root, string listName) =>
        RenderHost.FindAll<Border>(Named<ItemsControl>(root, listName), b => b.Classes.Contains("key-entry"));

    private static List<RadioButton> Chips(Visual root) => RenderHost.FindAll<RadioButton>(root, r => r.Classes.Contains("chip"));

    private static List<Button> ButtonsIn(Visual root, string label) =>
        RenderHost.FindAll<Button>(root, b => b.IsEffectivelyVisible && (b.Content as string) == label);

    private static List<string> Texts(Visual root) =>
        [.. RenderHost.FindAll<TextBlock>(root, t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)).Select(t => t.Text!)];

    // Taken through every transform above it: a board is drawn at its board scale.
    private static Rect InWindow(Visual visual, Window window) =>
        new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(window) ?? throw new InvalidOperationException("Not in the window."));

    private static bool Inside(Window window, Control control) => new Rect(window.ClientSize).Contains(InWindow(control, window));

    private static T Named<T>(Visual root, string name)
        where T : Control =>
        RenderHost.Find<T>(root, control => control.Name == name);

    private static void Expect(List<string> problems, string name, bool condition, string what)
    {
        if (!condition)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: expected {what}"));
        }
    }

    /// <summary>
    /// What a reveal looked like on each tile it turned off the word: the most pixels its ring changed, and how narrow
    /// the tile got as it turned (1 when it never moved).
    /// </summary>
    /// <param name="Rings">The ring pixels by tile index.</param>
    /// <param name="Narrowest">The narrowest horizontal scale by tile index.</param>
    private sealed record RevealWatch(Dictionary<int, int> Rings, Dictionary<int, double> Narrowest);
}
