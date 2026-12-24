// <copyright file="OnlineRound.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

using System.Globalization;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;

/// <summary>Owns the signed ticket, original tile paths and independent real-time deadline of a ranked round.</summary>
public sealed class OnlineRound
{
    private readonly TimeProvider _clock;
    private readonly long _start;
    private readonly List<RankedTrace> _traces = [];

    /// <summary>Initializes a new instance of the <see cref="OnlineRound"/> class.</summary>
    /// <param name="ticket">Service-issued board.</param>
    /// <param name="clock">Monotonic game clock.</param>
    public OnlineRound(RankedTicket ticket, TimeProvider clock)
    {
        Ticket = ticket;
        _clock = clock;
        _start = clock.GetTimestamp();
        GameMode mode = ticket.Size switch { 4 => GameMode.Standard, 5 => GameMode.BigBoard, 6 => GameMode.SuperBoard, _ => throw new InvalidDataException("Unknown online board size.") };
        GameVariants variant = ticket.Variant switch { "numbers" => GameVariants.Numbers, "cipher" => GameVariants.Cipher, _ => GameVariants.None };
        Setup = GameSetup.Tournament(mode, new BoardSeed(ulong.Parse(ticket.Seed, NumberStyles.HexNumber, CultureInfo.InvariantCulture)), variant);
    }

    /// <summary>Gets the authoritative ticket.</summary>
    public RankedTicket Ticket { get; }

    /// <summary>Gets or sets the most recent authoritative shared-match state.</summary>
    public MatchState? Match { get; set; }

    /// <summary>Gets the board setup for the existing round engine.</summary>
    public GameSetup Setup { get; }

    /// <summary>Gets the scored paths, in order.</summary>
    public IReadOnlyList<RankedTrace> Traces => _traces;

    /// <summary>Gets time remaining, including time in other windows.</summary>
    public TimeSpan Remaining => TimeSpan.FromMilliseconds(Math.Max(0, Ticket.DurationMs - _clock.GetElapsedTime(_start).TotalMilliseconds));

    /// <summary>Remembers an accepted word before the path is cleared.</summary>
    /// <param name="path">Original die positions.</param>
    public void Record(int[] path)
    {
        int elapsed = (int)Math.Min(int.MaxValue, _clock.GetElapsedTime(_start).TotalMilliseconds);
        if (elapsed <= Ticket.DurationMs)
        {
            _traces.Add(new RankedTrace([.. path], elapsed));
        }
    }
}
