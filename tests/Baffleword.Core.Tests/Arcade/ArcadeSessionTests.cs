// <copyright file="ArcadeSessionTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// An arcade session. A valid word scores at the combo and Fever it finds, steps the combo, may start Fever
/// and cascades its tiles; a word that isn't one drains the combo; Endless words add time and waves drain faster at
/// their boundaries; when the time runs out nothing more counts; and the same seed and moves always give the same
/// session. Sessions here open on seed 42's classic deal: T P S W / V A N E / I N N E / U P M D, with words loaded into
/// the dictionary as each test needs them.
/// </summary>
public sealed class ArcadeSessionTests
{
    private static readonly BoardSeed _seed = new(42);

    [Fact]
    public void AValidWord_Scores_StepsTheCombo_AndCascadesItsTiles()
    {
        (ArcadeSession session, _) = Session(Level(), "PAN");
        int[] untouched = [.. new[] { (2, 0), (3, 0), (2, 3), (3, 3) }.Select(square => session.Board.TileAt(new TilePosition(square.Item1, square.Item2)).Id)];

        ArcadeWordResult result = session.Submit(Path((0, 1), (1, 1), (1, 2)));

        result.Status.Should().Be(ArcadeWordStatus.Valid);
        result.Word.Should().Be("PAN");
        result.Score.Should().Be(new WordScore(100, 40 + 10 + 10, 1, 100, 1, 160));
        session.Score.Should().Be(160);
        session.Words.Should().Equal(new ArcadeWord("PAN", 160, TimeSpan.Zero));
        (result.ComboStepsBefore, result.ComboStepsAfter).Should().Be((0, 1));
        result.Cascade.Burst.Select(burst => burst.Position).Should().Equal(Path((0, 1), (1, 1), (1, 2)));
        result.Cascade.Drops.Should().HaveCount(3);
        new[] { (2, 0), (3, 0), (2, 3), (3, 3) }.Select(square => session.Board.TileAt(new TilePosition(square.Item1, square.Item2)).Id).Should().Equal(untouched, "columns the word left alone stay");
        result.FeverStarted.Should().BeFalse();
    }

    [Fact]
    public void TenSafeWordsCompleteAPerfectCascadeOnce()
    {
        (ArcadeSession session, TrieDictionaryProvider dictionary) = Session(Level());
        for (int count = 1; count <= 11; count++)
        {
            ArcadeWordResult word = SubmitFreshWord(session, dictionary);
            bool awarded = ArcadeEvents.ForWord(word).Any(e => e.CounterId == "board.perfect-cascades");
            awarded.Should().Be(count == 10);
        }
    }

    [Fact]
    public void TheNextWord_ScoresAtTheComboTheFirstBuilt()
    {
        (ArcadeSession session, TrieDictionaryProvider dictionary) = Session(Level(), "PAN");
        session.Submit(Path((0, 1), (1, 1), (1, 2)));

        // The bottom row kept U P M: the word only burst rows 0 to 1.
        TilePosition[] bottom = Path((3, 0), (3, 1), (3, 2));
        dictionary.LoadWords([Letters(session, bottom)]);
        ArcadeWordResult second = session.Submit(bottom);

        second.Word.Should().Be("UPM");
        second.Score!.ComboHundredths.Should().Be(125);
        second.Score.Total.Should().Be(238, "(100 + 10 + 40 + 40) × 1.25 = 237.5, rounded up");
        session.Score.Should().Be(160 + 238);
    }

    [Fact]
    public void AWordThatIsntOne_DrainsTheCombo_AndLeavesTheBoardAlone()
    {
        (ArcadeSession session, TrieDictionaryProvider dictionary) = Session(Level(), "PAN");
        session.Submit(Path((0, 1), (1, 1), (1, 2)));
        dictionary.LoadWords([Letters(session, Path((3, 0), (3, 1), (3, 2)))]);
        session.Submit(Path((3, 0), (3, 1), (3, 2)));
        string[] before = Faces(session);

        ArcadeWordResult result = session.Submit(Path((2, 0), (2, 1), (2, 2)));

        result.Status.Should().Be(ArcadeWordStatus.NotAWord);
        (result.ComboStepsBefore, result.ComboStepsAfter).Should().Be((2, 0));
        Faces(session).Should().Equal(before);
        result.Cascade.Should().BeSameAs(CascadeResult.None);
    }

    [Fact]
    public void ATooShortTrace_OrARefusedPath_ChangeNothing()
    {
        (ArcadeSession session, TrieDictionaryProvider dictionary) = Session(Level(), "PAN");
        session.Submit(Path((0, 1), (1, 1), (1, 2)));
        TilePosition[] bottom = Path((3, 0), (3, 1), (3, 2));
        dictionary.LoadWords([Letters(session, bottom)]);
        session.Submit(bottom);
        string[] before = Faces(session);
        int steps = session.Combo.Steps;

        session.Submit(Path((3, 3), (2, 3))).Status.Should().Be(ArcadeWordStatus.TooShort);
        session.Submit(Path((0, 0), (0, 2), (0, 3))).Status.Should().Be(ArcadeWordStatus.Rejected);
        session.Submit([]).Status.Should().Be(ArcadeWordStatus.Rejected);

        Faces(session).Should().Equal(before);
        session.Combo.Steps.Should().Be(steps);
        session.Words.Should().HaveCount(2);
    }

    [Fact]
    public void ASevenLetterWord_StartsFever_AndTheNextWordScoresDouble()
    {
        TilePosition[] snake = Path((0, 0), (0, 1), (0, 2), (0, 3), (1, 3), (1, 2), (1, 1));
        (ArcadeSession session, TrieDictionaryProvider dictionary) = Session(Level(), "TPSWENA");

        ArcadeWordResult seven = session.Submit(snake);

        seven.FeverStarted.Should().BeTrue();
        seven.Score!.FeverMultiplier.Should().Be(1, "the word that starts Fever scores before it");
        session.Fever.IsActive.Should().BeTrue();

        TilePosition[] bottom = Path((3, 0), (3, 1), (3, 2));
        dictionary.LoadWords([Letters(session, bottom)]);
        session.Submit(bottom).Score!.FeverMultiplier.Should().Be(2);
    }

    [Fact]
    public void FillingTheComboMeter_StartsFever()
    {
        (ArcadeSession session, TrieDictionaryProvider dictionary) = Session(Level(timer: 300));
        bool[] started = [.. Enumerable.Range(0, session.Combo.Tuning.MaximumSteps).Select(_ => SubmitFreshWord(session, dictionary).FeverStarted)];

        started.Should().Equal(false, false, false, false, false, false, false, true);
        session.Combo.IsFull.Should().BeTrue();
        session.Fever.Count.Should().Be(1);
    }

    [Fact]
    public void InEndless_WordsAddTimeByLength_UpToTheMaximum()
    {
        (ArcadeSession session, TrieDictionaryProvider dictionary) = Session(ArcadeSessionRules.ForEndless(ArcadeCatalog.Default.Endless), "PAN");

        ArcadeWordResult three = session.Submit(Path((0, 1), (1, 1), (1, 2)));

        three.TimeAdded.Should().Be(TimeSpan.FromSeconds(2));
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(62));
        for (int i = 0; i < 20; i++)
        {
            SubmitFreshWord(session, dictionary);
        }

        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(90), "the clock holds 90 s at most");
    }

    [Fact]
    public void InEndless_EachWaveDrainsFaster_FromExactlyItsBoundary()
    {
        ArcadeSessionRules rules = ArcadeSessionRules.ForEndless(ArcadeCatalog.Default.Endless) with
        {
            StartTime = TimeSpan.FromSeconds(100),
            MaximumTime = TimeSpan.FromSeconds(200),
            WaveLength = TimeSpan.FromSeconds(10),
            DrainPerWave = 0.5,
            MaximumDrain = 2.0,
        };
        (ArcadeSession session, _) = Session(rules);

        ArcadeTick first = session.Advance(TimeSpan.FromSeconds(15));

        first.WaveStarted.Should().Be(2);
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(100 - 10 - (5 * 1.5)));

        ArcadeTick second = session.Advance(TimeSpan.FromSeconds(30));

        // 15-20 s at ×1.5, 20-30 s at ×2.0, 30-40 s at ×2.0 (the cap), 40-45 s at ×2.0.
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(82.5 - 7.5 - 20 - 20 - 10));
        second.WaveStarted.Should().Be(5);
        session.Wave.Should().Be(5);
    }

    [Fact]
    public void ALevelsClock_HasNoWaves()
    {
        (ArcadeSession session, _) = Session(Level(timer: 100));

        session.Advance(TimeSpan.FromSeconds(80)).WaveStarted.Should().BeNull();

        session.Wave.Should().Be(1);
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void WhenTheTimeRunsOut_TheSessionIsOver_AndNothingMoreCounts()
    {
        (ArcadeSession session, _) = Session(Level(timer: 30), "PAN");

        session.Advance(TimeSpan.FromSeconds(29)).TimeUp.Should().BeFalse();
        session.Advance(TimeSpan.FromSeconds(5)).TimeUp.Should().BeTrue();

        session.IsOver.Should().BeTrue();
        session.Submit(Path((0, 1), (1, 1), (1, 2))).Status.Should().Be(ArcadeWordStatus.SessionOver);
        session.Advance(TimeSpan.FromSeconds(1)).Should().BeSameAs(ArcadeTick.Quiet);
        session.Score.Should().Be(0);
    }

    [Fact]
    public void EndingASessionEarly_StopsIt()
    {
        (ArcadeSession session, _) = Session(Level(), "PAN");

        session.End();

        session.IsOver.Should().BeTrue();
        session.Submit(Path((0, 1), (1, 1), (1, 2))).Status.Should().Be(ArcadeWordStatus.SessionOver);
    }

    [Fact]
    public void IdlingDrainsTheCombo_AndFeverRunsOut_AsPlayTimePasses()
    {
        (ArcadeSession session, _) = Session(Level(timer: 100), "TPSWENA");
        session.Submit(Path((0, 0), (0, 1), (0, 2), (0, 3), (1, 3), (1, 2), (1, 1)));

        ArcadeTick tick = session.Advance(TimeSpan.FromSeconds(10));

        tick.FeverEnded.Should().BeTrue();
        tick.ComboStepsDrained.Should().Be(1);
        session.Combo.Steps.Should().Be(0);
    }

    [Fact]
    public void AStepPastTheEndOfTheClock_RunsTheComboAndFever_OnlyUntilTheClockRanOut()
    {
        (ArcadeSession session, _) = Session(Level(timer: 3), "TPSWENA");
        session.Submit(Path((0, 0), (0, 1), (0, 2), (0, 3), (1, 3), (1, 2), (1, 1)));

        ArcadeTick tick = session.Advance(TimeSpan.FromSeconds(60));

        tick.TimeUp.Should().BeTrue();
        session.Timer.Elapsed.Should().Be(TimeSpan.FromSeconds(3));
        session.Combo.Idle.Should().Be(TimeSpan.FromSeconds(3), "the meter idled only until the clock ran out");
        (tick.ComboStepsDrained, session.Combo.Steps).Should().Be((0, 1), "3 s is inside the combo's 4 s window");
        session.Fever.Remaining.Should().Be(TimeSpan.FromSeconds(7), "Fever's 10 s ran for the 3 s the clock had left");
        tick.FeverEnded.Should().BeFalse();
    }

    [Fact]
    public void TheSameSeedAndMoves_GiveTheSameSession()
    {
        static string Play()
        {
            (ArcadeSession session, TrieDictionaryProvider dictionary) = Session(Level(spawns: [new(GoldModifier.ModifierId, 0.3, 2)], timer: 300));
            for (int i = 0; i < 12; i++)
            {
                SubmitFreshWord(session, dictionary);
                session.Advance(TimeSpan.FromSeconds(1.5));
            }

            return string.Join(",", session.Board.Tiles.Select(tile => $"{tile.Id}{tile.Face}{tile.Modifier?.Id}")) + $"|{session.Score}|{session.Combo.Steps}";
        }

        Play().Should().Be(Play());
    }

    [Fact]
    public void APoorOpeningDeal_IsDealtAgain_FromTheDealStream()
    {
        var solver = new Mock<IBoardSolver>();
        int deals = 0;
        solver.Setup(s => s.Solve(It.IsAny<GameBoard>(), It.IsAny<int>())).Returns(() => ++deals == 1 ? [] : ["ONE", "TWO"]);
        BoardSeed expected = ArcadeSeeds.NextSeed(ArcadeSeeds.Open(_seed, ArcadeSeeds.DealStream));

        var session = new ArcadeSession(Level(minimumWords: 2), _seed, new TrieDictionaryProvider(), solver.Object);

        session.OpeningDeals.Should().Be(2);
        session.Board.Tiles.Select(tile => tile.Face).Should().Equal(ArcadeBoardFactory.Deal(GameMode.Standard, expected).Tiles.Select(tile => tile.Face));
    }

    [Fact]
    public void EveryMeadowLevelAndEndless_OpenWithEnoughWords_OnRealBoards()
    {
        TrieDictionaryProvider dictionary = ShippedWords.Dictionary;
        var solver = new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance);
        ArcadeSessionRules[] rules = [.. ArcadeCatalog.Default.GetWorld("meadow").Levels.Select(level => ArcadeSessionRules.ForLevel(level)), ArcadeSessionRules.ForEndless(ArcadeCatalog.Default.Endless)];
        var health = new BoardHealth(solver, 3, 12);

        int[] counts = [.. Enumerable.Range(0, 60).Select(i => health.CountWords(new ArcadeSession(rules[i % rules.Length], new BoardSeed((ulong)(i * 7919)), dictionary, solver).Board))];

        counts.Should().AllSatisfy(count => count.Should().BeGreaterThanOrEqualTo(12));
    }

    [Fact]
    public void TheSpawnTable_DressesTheOpeningDeal()
    {
        (ArcadeSession session, _) = Session(Level(spawns: [new(GoldModifier.ModifierId, 1.0, 2)]));

        session.Board.Tiles.Select(tile => tile.Modifier?.Id).Take(3).Should().Equal(GoldModifier.ModifierId, GoldModifier.ModifierId, null);
    }

    [Fact]
    public void AGoldTile_DoublesTheWord_AndIsReportedAsUsed()
    {
        (ArcadeSession session, _) = Session(Level(spawns: [new(GoldModifier.ModifierId, 1.0, 1)]), "TAP");
        int goldTile = session.Board.TileAt(new TilePosition(0, 0)).Id;

        ArcadeWordResult result = session.Submit(Path((0, 0), (1, 1), (0, 1)));

        result.Score.Should().Be(new WordScore(100, 0 + 10 + 40, 2, 100, 1, 300));
        result.UsedModifiers.Should().Equal(new UsedModifier(goldTile, new TilePosition(0, 0), GoldModifier.ModifierId, null));
    }

    [Fact]
    public void AWildcard_SaysWhichLetterItBecame()
    {
        (ArcadeSession session, _) = Session(Level(spawns: [new(WildcardModifier.ModifierId, 1.0, 1)]), "CAP", "ZAP");
        int wildcard = session.Board.TileAt(new TilePosition(0, 0)).Id;

        ArcadeWordResult result = session.Submit(Path((0, 0), (1, 1), (0, 1)));

        result.Word.Should().Be("ZAP");
        result.UsedModifiers.Should().Equal(new UsedModifier(wildcard, new TilePosition(0, 0), WildcardModifier.ModifierId, 'Z'));
        session.LettersUsed.Should().Be("APZ", "a wildcard counts as the letter it became");
    }

    [Fact]
    public void ASession_PlaysByItsRulesTuning()
    {
        ArcadeTuning tuning = ArcadeTuning.Shipped with
        {
            Combo = ArcadeTuning.Shipped.Combo with { MaximumSteps = 2, WarmSteps = 1, HotSteps = 2 },
            Fever = ArcadeTuning.Shipped.Fever with { WordLength = 3 },
            SlowedClockRate = 0.25,
            PointsPerTournamentPoint = 10,
        };
        (ArcadeSession session, _) = Session(Level() with { Tuning = tuning }, "PAN");

        ArcadeWordResult pan = session.Submit(Path((0, 1), (1, 1), (1, 2)));

        pan.Score!.BasePoints.Should().Be(10);
        pan.FeverStarted.Should().BeTrue("this session's Fever starts with a three-letter word");
        session.Combo.Tuning.MaximumSteps.Should().Be(2);
        session.Timer.SlowedRate.Should().Be(0.25);
        session.Scoring.Tuning.Should().BeSameAs(tuning);
        Level().Tuning.Should().BeSameAs(ArcadeCatalog.Default.Tuning, "rules play by the catalog's tuning unless told otherwise");
    }

    [Fact]
    public void TheLettersUsed_AreEachLetterOfTheWordsFound_InAlphabeticalOrder()
    {
        (ArcadeSession session, TrieDictionaryProvider dictionary) = Session(Level(), "PAN");
        session.LettersUsed.Should().BeEmpty();

        session.Submit(Path((0, 1), (1, 1), (1, 2)));
        TilePosition[] bottom = Path((3, 0), (3, 1), (3, 2));
        dictionary.LoadWords([Letters(session, bottom)]);
        session.Submit(bottom);

        session.LettersUsed.Should().Be("AMNPU", "PAN and UPM");
    }

    [Fact]
    public void EndlessWaves_SwitchTheSpawnTable_AtTheirBoundary()
    {
        var dictionary = new TrieDictionaryProvider();
        ArcadeSessionRules rules = ArcadeSessionRules.ForEndless(ArcadeCatalog.Default.Endless) with
        {
            StartTime = TimeSpan.FromSeconds(90),
            Spawns = [],
            WaveSpawns = [new EndlessWave(2, [new(VineModifier.ModifierId, 1.0, 16)])],
            MinimumWords = 0,
        };
        var session = new ArcadeSession(rules, _seed, dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance));

        SubmitFreshWord(session, dictionary);
        int vinesInWaveOne = session.Board.Count(VineModifier.ModifierId);
        session.Advance(TimeSpan.FromSeconds(60));
        ArcadeWordResult second = SubmitFreshWord(session, dictionary);

        vinesInWaveOne.Should().Be(0, "wave 1 spawns from its own, empty table");
        session.Wave.Should().Be(2);
        second.Cascade.Drops.Should().NotBeEmpty().And.AllSatisfy(drop => session.Board.TileAt(drop.To).Has(VineModifier.ModifierId).Should().BeTrue());
    }

    internal static (ArcadeSession Session, TrieDictionaryProvider Dictionary) Session(ArcadeSessionRules rules, params string[] words)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(words);
        var solver = new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance);
        return (new ArcadeSession(rules, _seed, dictionary, solver), dictionary);
    }

    internal static ArcadeSessionRules Level(int timer = 90, IReadOnlyList<ModifierSpawn>? spawns = null, int minimumWords = 0) => new()
    {
        Mode = ArcadeMode.LevelRun,
        Board = GameMode.Standard,
        StartTime = TimeSpan.FromSeconds(timer),
        Spawns = spawns ?? [],
        MinimumWords = minimumWords,
    };

    internal static TilePosition[] Path(params (int Row, int Column)[] squares) => [.. squares.Select(square => new TilePosition(square.Row, square.Column))];

    internal static string Letters(ArcadeSession session, IReadOnlyList<TilePosition> path) => string.Concat(path.Select(square => session.Board.TileAt(square).Face));

    // Traces the first straight run of three tiles (rows, then columns) whose letters were not found yet, as a new word.
    internal static ArcadeWordResult SubmitFreshWord(ArcadeSession session, TrieDictionaryProvider dictionary)
    {
        IEnumerable<TilePosition[]> runs = Enumerable.Range(0, 4).SelectMany(row => Enumerable.Range(0, 2).Select(column => Path((row, column), (row, column + 1), (row, column + 2))))
            .Concat(Enumerable.Range(0, 4).SelectMany(column => Enumerable.Range(0, 2).Select(row => Path((row, column), (row + 1, column), (row + 2, column)))));
        TilePosition[] path = runs.First(run => run.All(square => session.Board.TileAt(square).IsSelectable && !session.Board.TileAt(square).IsWildcard)
            && !session.Words.Any(word => word.Word == Letters(session, run)));
        dictionary.LoadWords([Letters(session, path)]);
        ArcadeWordResult result = session.Submit(path);
        result.Status.Should().Be(ArcadeWordStatus.Valid);
        return result;
    }

    private static string[] Faces(ArcadeSession session) => [.. session.Board.Tiles.Select(tile => tile.Face)];
}
