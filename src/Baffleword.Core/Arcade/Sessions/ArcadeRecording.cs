// <copyright file="ArcadeRecording.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Dictionary;
using Baffleword.Core.Random;
using Baffleword.Core.Services;

/// <summary>Compact deterministic input log for a server-issued, equipment-free Arcade game.</summary>
public sealed class ArcadeRecording
{
    /// <summary>The wire and simulation version of ranked Arcade.</summary>
    public const string Version = "arcade-replay-1";

    private const int TypeBits = 3;
    private const int KindMask = 7;
    private readonly List<byte> _bytes = [];

    /// <summary>Replays accepted inputs with the same rules and dictionary as the desktop game.</summary>
    /// <param name="data">Recorded player actions.</param>
    /// <param name="seed">Authoritative seed.</param>
    /// <param name="week">UTC date for a weekly course, or null for Endless.</param>
    /// <param name="words">Shipped word list.</param>
    /// <param name="solver">Shipped board solver.</param>
    /// <param name="wallTime">Real time available from the service.</param>
    /// <param name="cancellationToken">Cancels abandoned verification work.</param>
    /// <returns>The score, words, elapsed play time and cleared stages computed by replay.</returns>
    public static (int Score, int Words, long Milliseconds, int Clears) Verify(byte[] data, BoardSeed seed, DateOnly? week, IDictionaryProvider words, IBoardSolver solver, TimeSpan wallTime, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(solver);
        ArcadeCatalog catalog = ArcadeCatalog.Default;
        ArcadeChallenge? course = week is { } day ? ArcadeChallenge.Weekly(catalog, day) : null;
        if (course is not null && course.Seed != seed)
        {
            throw new InvalidDataException("Incorrect weekly seed.");
        }

        ArcadeRun? run = course is null ? null : ArcadeRun.Start(course.World, seed, catalog.Tuning);
        ArcadeSession session = run?.StartLevel(words, solver) ?? new ArcadeSession(ArcadeSessionRules.ForEndless(catalog.Endless, catalog.Tuning), seed, words, solver);
        int offset = 0;
        int previousWords = 0;
        int submissions = 0;
        long elapsed = 0;
        long actions = 0;
        while (offset < data.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (++actions > (120 * wallTime.TotalSeconds) + 256)
            {
                throw new InvalidDataException("Too many input events for the elapsed time.");
            }

            ulong encoded = Read(data, ref offset);
            ulong value = encoded >> TypeBits;
            int kind = (int)(encoded & KindMask);
            if (kind != 4 && session.IsOver)
            {
                throw new InvalidDataException("Input arrived after the stage ended.");
            }

            switch (kind)
            {
                case 0 when value > 0 && value <= (ulong)Math.Max(0, wallTime.Ticks - elapsed):
                    elapsed += (long)value;
                    session.Advance(TimeSpan.FromTicks((long)value));
                    break;
                case 1 when value >= 2 && value <= (ulong)(session.Board.Rows * session.Board.Columns * 2) && value <= (ulong)(data.Length - offset):
                    if (++submissions > 30 + (elapsed / TimeSpan.TicksPerSecond * 12))
                    {
                        throw new InvalidDataException("Too many word submissions for the elapsed time.");
                    }

                    var path = new TilePosition[(int)value];
                    for (int i = 0; i < path.Length; i++)
                    {
                        int square = data[offset++];
                        if (square >= session.Board.Rows * session.Board.Columns)
                        {
                            throw new InvalidDataException("Trace outside the board.");
                        }

                        path[i] = new TilePosition(square / session.Board.Columns, square % session.Board.Columns);
                    }

                    session.Submit(path);
                    break;
                case 2 when value < (ulong)(session.Board.Rows * session.Board.Columns):
                    var position = new TilePosition((int)value / session.Board.Columns, (int)value % session.Board.Columns);
                    if (session.DigSand(position) is null)
                    {
                        throw new InvalidDataException("The recorded sand action was unavailable.");
                    }

                    break;
                case 3 when value == 0 && run is not null && session.Boss is null && session.Score >= run.Level.Target:
                    session.End();
                    break;
                case 4 when value == 0 && run is not null && session.IsOver:
                    previousWords += session.Words.Count;
                    run.CompleteLevel(session);
                    if (run.IsOver)
                    {
                        throw new InvalidDataException("The course has already ended.");
                    }

                    session = run.StartLevel(words, solver);
                    break;
                default:
                    throw new InvalidDataException("Invalid Arcade input or clock.");
            }
        }

        if (!session.IsOver)
        {
            throw new InvalidDataException("The run is unfinished.");
        }

        run?.CompleteLevel(session);
        if (run is { IsOver: false })
        {
            throw new InvalidDataException("The course has unplayed stages.");
        }

        return (run?.TotalScore ?? session.Score, previousWords + session.Words.Count, elapsed / TimeSpan.TicksPerMillisecond, run?.LevelsCleared ?? 0);
    }

    /// <summary>Captures a play-clock update in exact .NET ticks.</summary>
    /// <param name="elapsed">Active play time passed to the simulation.</param>
    public void Advance(TimeSpan elapsed) => Write((ulong)elapsed.Ticks << TypeBits);

    /// <summary>Captures a submitted spatial trace.</summary>
    /// <param name="path">Submitted squares, in order.</param>
    /// <param name="width">Board width.</param>
    public void Word(IReadOnlyList<TilePosition> path, int width)
    {
        ArgumentNullException.ThrowIfNull(path);
        Write(((ulong)path.Count << TypeBits) | 1UL);
        foreach (TilePosition square in path)
        {
            _bytes.Add(checked((byte)((square.Row * width) + square.Column)));
        }
    }

    /// <summary>Captures one deliberate sand removal.</summary>
    /// <param name="square">Touched square.</param>
    /// <param name="width">Board width.</param>
    public void Dig(TilePosition square, int width) => Write(((ulong)((square.Row * width) + square.Column) << TypeBits) | 2UL);

    /// <summary>Captures banking a score after reaching the stage target.</summary>
    public void Bank() => Write(3);

    /// <summary>Captures a new stage in the weekly course.</summary>
    public void NextStage() => Write(4);

    /// <summary>Copies the log for an idempotent chunked upload.</summary>
    /// <returns>Canonical bytes.</returns>
    public byte[] ToArray() => [.. _bytes];

    private static ulong Read(byte[] bytes, ref int offset)
    {
        ulong value = 0;
        for (int shift = 0; shift <= 63 && offset < bytes.Length; shift += 7)
        {
            int next = bytes[offset++];
            if (shift == 63 && next > 1)
            {
                break;
            }

            value |= (ulong)(next & 127) << shift;
            if (next < 128)
            {
                return value;
            }
        }

        throw new InvalidDataException("Incomplete Arcade input.");
    }

    private void Write(ulong value)
    {
        while (value >= 128)
        {
            _bytes.Add((byte)((value & 127) | 128));
            value >>= 7;
        }

        _bytes.Add((byte)value);
    }
}
