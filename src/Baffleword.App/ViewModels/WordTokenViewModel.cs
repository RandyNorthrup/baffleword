// <copyright file="WordTokenViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>
/// One piece of the word being traced in a Cipher round: revealed letters as text, or a hidden letter's symbol, so the
/// word shows exactly what the tiles show and tracing never gives a letter away.
/// </summary>
/// <param name="Text">The revealed letters; empty for a symbol.</param>
/// <param name="Symbol">The hidden letter's symbol, 0 to 25; -1 for text.</param>
public sealed record WordTokenViewModel(string Text, int Symbol)
{
    /// <summary>Gets a value indicating whether the token is a hidden letter's symbol.</summary>
    public bool IsSymbol => Symbol >= 0;

    /// <summary>Gets a value indicating whether the token is revealed letters.</summary>
    public bool IsText => !IsSymbol;

    /// <summary>
    /// Builds the tokens for the letters of a traced path: runs of revealed letters become one text token, and each
    /// hidden letter its symbol.
    /// </summary>
    /// <param name="cells">The traced tiles' cells, in order.</param>
    /// <returns>The tokens.</returns>
    public static IReadOnlyList<WordTokenViewModel> From(IEnumerable<CipherCellViewModel> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        List<WordTokenViewModel> tokens = [];
        foreach (CipherCellViewModel cell in cells)
        {
            if (cell.IsHidden)
            {
                tokens.Add(new WordTokenViewModel(string.Empty, cell.Symbol));
            }
            else if (tokens.Count > 0 && tokens[^1].IsText)
            {
                tokens[^1] = tokens[^1] with { Text = tokens[^1].Text + cell.LetterText };
            }
            else
            {
                tokens.Add(new WordTokenViewModel(cell.LetterText, -1));
            }
        }

        return tokens;
    }
}
