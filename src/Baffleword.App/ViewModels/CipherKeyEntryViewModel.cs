// <copyright file="CipherKeyEntryViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.Core.Variants;

/// <summary>
/// One line of the cipher key: a board letter's symbol, with the letter once it is revealed ("A = symbol") and a
/// question mark while it is hidden.
/// </summary>
public sealed class CipherKeyEntryViewModel : ViewModelBase
{
    /// <summary>What a hidden letter shows in the key.</summary>
    public const string HiddenLetterText = "?";

    private bool _isRevealed;
    private bool _isNew;

    /// <summary>
    /// Initializes a new instance of the <see cref="CipherKeyEntryViewModel"/> class.
    /// </summary>
    /// <param name="letter">The letter, upper case.</param>
    /// <param name="symbol">Its symbol, 0 to 25.</param>
    /// <param name="isRevealed">Whether the letter is revealed.</param>
    /// <param name="wasMissed">For the results: whether the letter stayed hidden until the round ended.</param>
    public CipherKeyEntryViewModel(char letter, int symbol, bool isRevealed, bool wasMissed = false)
    {
        Letter = char.ToUpperInvariant(letter);
        Symbol = symbol;
        SymbolName = CipherSymbols.NameOf(symbol);
        _isRevealed = isRevealed;
        WasMissed = wasMissed;
    }

    /// <summary>Gets the letter, upper case.</summary>
    public char Letter { get; }

    /// <summary>Gets the letter's symbol, 0 to 25.</summary>
    public int Symbol { get; }

    /// <summary>Gets the symbol's spoken name.</summary>
    public string SymbolName { get; }

    /// <summary>Gets a value indicating whether the letter is revealed.</summary>
    public bool IsRevealed
    {
        get
        {
            return _isRevealed;
        }

        internal set
        {
            if (SetProperty(ref _isRevealed, value))
            {
                OnPropertyChanged(nameof(LetterText));
                OnPropertyChanged(nameof(AutomationName));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the letter was revealed by the last word that revealed letters, so the key can
    /// mark it.
    /// </summary>
    public bool IsNew
    {
        get => _isNew;
        internal set => SetProperty(ref _isNew, value);
    }

    /// <summary>Gets a value indicating whether the results show a letter the player never revealed.</summary>
    public bool WasMissed { get; }

    /// <summary>Gets what the key shows for the letter: the letter once revealed, otherwise a question mark.</summary>
    public string LetterText => IsRevealed ? Letter.ToString(CultureInfo.InvariantCulture) : HiddenLetterText;

    /// <summary>Gets the entry's accessible name, which never names a hidden letter.</summary>
    public string AutomationName => IsRevealed
        ? string.Create(CultureInfo.InvariantCulture, $"{Letter} is the {SymbolName}")
        : string.Create(CultureInfo.InvariantCulture, $"The {SymbolName} is still hidden");
}
