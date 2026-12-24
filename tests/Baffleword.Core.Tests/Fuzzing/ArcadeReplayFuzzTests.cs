// <copyright file="ArcadeReplayFuzzTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Fuzzing;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Tests.Arcade;
using FsCheck;
using FsCheck.Fluent;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The recordings strangers send to the ranked Arcade judge. The judge answers a bad one with a refusal, which works
/// only while a bad one can cause no other error than <see cref="InvalidDataException"/>.
/// </summary>
public sealed class ArcadeReplayFuzzTests
{
    private const int SquareLimit = 40;
    private static readonly TimeSpan _wallTime = TimeSpan.FromMinutes(10);
    private static readonly BoardSolver _solver = new(ShippedWords.Dictionary, NullLogger<BoardSolver>.Instance);
    private static readonly RecordedCourse _course = RecordedCourse.Play(new DateOnly(2026, 11, 23), _solver);

    private static readonly Gen<Action<ArcadeRecording>> _moves = Gen.Frequency(
        (6, Gen.Choose(1, 30_000).Select<int, Action<ArcadeRecording>>(time => input => input.Advance(TimeSpan.FromMilliseconds(time)))),
        (6, Gen.Choose(0, SquareLimit).ArrayOf().Select<int[], Action<ArcadeRecording>>(squares => input => input.Word([.. squares.Select(s => new TilePosition(0, s))], SquareLimit))),
        (2, Gen.Choose(0, SquareLimit).Select<int, Action<ArcadeRecording>>(square => input => input.Dig(new TilePosition(0, square), SquareLimit))),
        (1, Gen.Constant<Action<ArcadeRecording>>(input => input.Bank())),
        (1, Gen.Constant<Action<ArcadeRecording>>(input => input.NextStage())));

    [Fact]
    public void AnyBytes_AreRefusedOrScored() => Fuzz.Check(
        Gen.Choose(0, 255).ArrayOf().Select(bytes => bytes.Select(b => (byte)b).ToArray()),
        bytes =>
        {
            Judge(bytes, null, new BoardSeed(42));
            Judge(bytes, _course.Week, _course.Seed);
        });

    [Fact]
    public void AnyMoves_AreRefusedOrScored() => Fuzz.Check(
        from moves in _moves.ArrayOf()
        from seed in Fuzz.Seeds
        select (Moves: moves, Seed: seed),
        play =>
        {
            var input = new ArcadeRecording();
            foreach (Action<ArcadeRecording> move in play.Moves)
            {
                move(input);
            }

            Judge(input.ToArray(), null, play.Seed);
            Judge(input.ToArray(), _course.Week, _course.Seed);
        });

    [Fact]
    public void ARealRunWithOneChangedByte_IsRefusedOrScored()
    {
        Gen<byte[]> changed =
            from place in Gen.Choose(0, _course.Input.Length - 1)
            from value in Gen.Choose(0, 255)
            select _course.Input.Select((old, index) => index == place ? (byte)value : old).ToArray();

        Fuzz.Check(changed, bytes => Judge(bytes, _course.Week, _course.Seed), runs: 200);
    }

    private static void Judge(byte[] bytes, DateOnly? week, BoardSeed seed)
    {
        try
        {
            (int score, int words, long milliseconds, int clears) = ArcadeRecording.Verify(bytes, seed, week, ShippedWords.Dictionary, _solver, _wallTime, CancellationToken.None);
            score.Should().BeGreaterThanOrEqualTo(0);
            words.Should().BeGreaterThanOrEqualTo(0);
            milliseconds.Should().BeInRange(0, (long)_wallTime.TotalMilliseconds);
            clears.Should().BeInRange(0, 3);
        }
        catch (InvalidDataException)
        {
            // Refused, as it should be.
        }
    }
}
