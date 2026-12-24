// <copyright file="CipherKeyViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using Baffleword.Core.Variants;

/// <summary>
/// The Cipher key beside the board: every letter on the board as a line of the key, the revealed ones first ("A =
/// symbol", A to Z) and the hidden ones after (their symbols with a question mark), with how many of the board's
/// letters are revealed ("9 of 14 letters revealed"). The results show the whole key.
/// </summary>
/// <remarks>
/// The count is of the board's letters: a round never has all 26, so the key is complete (and Codebreaker earned) when
/// every letter on the board is revealed. Hidden lines are ordered by symbol, which says nothing about their letters.
/// </remarks>
public sealed class CipherKeyViewModel : ViewModelBase
{
    private readonly CipherBoard _cipher;

    /// <summary>
    /// Initializes a new instance of the <see cref="CipherKeyViewModel"/> class for a round being played.
    /// </summary>
    /// <param name="cipher">The round's puzzle.</param>
    public CipherKeyViewModel(CipherBoard cipher)
    {
        _cipher = cipher ?? throw new ArgumentNullException(nameof(cipher));
        Entries = [];
        Refresh([]);
    }

    private CipherKeyViewModel(CipherBoard cipher, IEnumerable<CipherKeyEntryViewModel> entries)
    {
        _cipher = cipher;
        Entries = [.. entries];
    }

    /// <summary>Gets the key's lines: revealed letters A to Z, then the hidden symbols.</summary>
    public ObservableCollection<CipherKeyEntryViewModel> Entries { get; }

    /// <summary>Gets the number of the board's letters revealed.</summary>
    public int RevealedCount => _cipher.RevealedCount;

    /// <summary>Gets the number of distinct letters on the board.</summary>
    public int BoardLetterCount => _cipher.BoardLetterCount;

    /// <summary>Gets a value indicating whether every letter on the board is revealed.</summary>
    public bool IsComplete => _cipher.IsComplete;

    /// <summary>Gets the share of the board's letters revealed, 0 to 1.</summary>
    public double Progress => BoardLetterCount == 0 ? 0 : (double)RevealedCount / BoardLetterCount;

    /// <summary>
    /// Gets how much of the key is known, for example "9 of 14 letters revealed", or "All 14 letters revealed".
    /// </summary>
    public string SummaryText => IsComplete
        ? string.Create(CultureInfo.InvariantCulture, $"All {BoardLetterCount} letters revealed")
        : string.Create(CultureInfo.InvariantCulture, $"{RevealedCount} of {BoardLetterCount} letters revealed");

    /// <summary>
    /// Creates the results' key: every letter on the board with its symbol, all of them shown now, marking the ones
    /// the player never revealed.
    /// </summary>
    /// <param name="played">The round's puzzle as it ended (<see cref="CipherBoard.Replay"/>).</param>
    /// <returns>The key.</returns>
    public static CipherKeyViewModel ForResults(CipherBoard played)
    {
        ArgumentNullException.ThrowIfNull(played);
        return new CipherKeyViewModel(
            played,
            played.BoardLetters.Select(letter => new CipherKeyEntryViewModel(letter, played.Key.SymbolOf(letter), isRevealed: true, wasMissed: !played.IsRevealed(letter))));
    }

    /// <summary>
    /// Brings the key up to date after a word revealed letters: they move up among the revealed ones, marked as new
    /// until another word reveals letters.
    /// </summary>
    /// <param name="newlyRevealed">The letters the last word revealed.</param>
    internal void Refresh(IReadOnlyCollection<char> newlyRevealed)
    {
        ArgumentNullException.ThrowIfNull(newlyRevealed);
        List<CipherKeyEntryViewModel> entries =
        [
            .. _cipher.BoardLetters
                .Where(_cipher.IsRevealed)
                .Select(letter => Entry(letter, isNew: newlyRevealed.Contains(letter))),
            .. _cipher.BoardLetters
                .Where(letter => !_cipher.IsRevealed(letter))
                .OrderBy(letter => _cipher.Key.SymbolOf(letter))
                .Select(letter => Entry(letter, isNew: false)),
        ];

        Entries.Clear();
        foreach (CipherKeyEntryViewModel entry in entries)
        {
            Entries.Add(entry);
        }

        OnPropertyChanged(nameof(RevealedCount));
        OnPropertyChanged(nameof(IsComplete));
        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(SummaryText));
    }

    private CipherKeyEntryViewModel Entry(char letter, bool isNew) =>
        new(letter, _cipher.Key.SymbolOf(letter), _cipher.IsRevealed(letter)) { IsNew = isNew };
}
