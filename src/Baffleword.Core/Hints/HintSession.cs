// <copyright file="HintSession.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Hints;

using Baffleword.Core.Dictionary;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;

/// <summary>
/// The hints of one round. A single hint button escalates per word: the first request picks a word the player has not
/// found and shows its start tile; asking again shows its length and opening, then its whole path. Finding the hinted
/// word resets the hint, and the next request picks a new word. Every request that gives a hint counts toward
/// <see cref="GameRound.HintsUsed"/>.
/// </summary>
/// <remarks>
/// The word is drawn with a <see cref="SeededRandomSource"/> from the words not yet found, in the board's solved order
/// (shortest first, then alphabetical), so the same seed, board and requests always give the same hints.
/// </remarks>
public sealed class HintSession
{
    private readonly GameRound _round;
    private readonly SeededRandomSource _random;
    private readonly HashSet<string> _untraceable = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="HintSession"/> class.
    /// </summary>
    /// <param name="round">The round; its setup must allow hints and its board must be solved.</param>
    /// <param name="seed">The seed the hinted words are drawn with.</param>
    /// <exception cref="ArgumentException">The round's setup does not allow hints, or its board is not solved.</exception>
    public HintSession(GameRound round, ulong seed)
    {
        ArgumentNullException.ThrowIfNull(round);
        if (!round.Setup.HintsEnabled)
        {
            throw new ArgumentException($"Hints are not allowed in this {round.Setup.PlayStyleKey} round.", nameof(round));
        }

        if (round.AllPossibleWords is null)
        {
            throw new ArgumentException("Hints need the board's words; solve the board when the round starts.", nameof(round));
        }

        _round = round;
        Seed = seed;
        _random = SeededRandomSource.FromSeed(seed);
    }

    /// <summary>
    /// Gets the seed the hinted words are drawn with.
    /// </summary>
    public ulong Seed { get; }

    /// <summary>
    /// Gets the hint showing now, or <see langword="null"/> when there is none (none asked for yet, or its word was
    /// found).
    /// </summary>
    public Hint? Current { get; private set; }

    /// <summary>
    /// Gets the number of hints given this round (<see cref="GameRound.HintsUsed"/>).
    /// </summary>
    public int HintsUsed => _round.HintsUsed;

    /// <summary>
    /// Gets a value indicating whether a hint can be given now: the round is being played and a word is left to find.
    /// </summary>
    public bool CanHint => _round.State == GameRoundState.Playing && (Current is not null || Candidates().Count > 0);

    /// <summary>
    /// Gives the next hint: one tier more for the word being hinted, or the start tile of a new word when there is no
    /// hint yet or its word has been found. After <see cref="HintTier.FullPath"/> the full path is shown again.
    /// </summary>
    /// <returns>The hint, or <see langword="null"/> when no hint can be given (see <see cref="CanHint"/>).</returns>
    public Hint? Request()
    {
        if (_round.State != GameRoundState.Playing)
        {
            return null;
        }

        if (Current is { } current && _round.HasBeenSubmitted(current.Word))
        {
            Current = null;
        }

        Hint? next = Current is { } hint ? Escalate(hint) : PickNew();
        if (next is null)
        {
            return null;
        }

        _round.RecordHint();
        Current = next;
        return next;
    }

    /// <summary>
    /// Tells the session a word was found. Finding the hinted word resets the hint.
    /// </summary>
    /// <param name="word">The word found.</param>
    /// <returns><see langword="true"/> if it was the hinted word, so the hint was cleared.</returns>
    public bool OnWordFound(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        if (Current is { } hint && string.Equals(hint.Word, word.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            Current = null;
            return true;
        }

        return false;
    }

    private static Hint Escalate(Hint hint)
    {
        HintTier tier = hint.Tier < HintTier.FullPath ? hint.Tier + 1 : HintTier.FullPath;
        return new Hint(hint.Word, tier, hint.Path);
    }

    private List<string> Candidates() =>
        [.. _round.AllPossibleWords!.Where(word => !_round.HasBeenSubmitted(word) && !_untraceable.Contains(word) && QuietWords.MayAsk(word))];

    private Hint? PickNew()
    {
        List<string> candidates = Candidates();
        while (candidates.Count > 0)
        {
            int index = _random.NextInt(candidates.Count);
            string word = candidates[index];
            if (WordPathFinder.TryFind(_round.Board, word, out IReadOnlyList<BoardCell> path))
            {
                return new Hint(word.ToUpperInvariant(), HintTier.StartTile, path);
            }

            // A solved word always traces; never offer one that does not.
            _untraceable.Add(word);
            candidates.RemoveAt(index);
        }

        return null;
    }
}
