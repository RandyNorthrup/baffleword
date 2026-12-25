// <copyright file="BoardCodeEntryViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Windows.Input;
using Baffleword.Core.Random;

/// <summary>
/// "Play a board code" on the Play hub: a text box checked as the player types (<see cref="BoardCode.Check"/>), with a
/// clear message for a mistake, and Play once the code is complete. Typing a code is not word entry: the board it names
/// is played by tracing, like any other.
/// </summary>
public sealed class BoardCodeEntryViewModel : ViewModelBase
{
    /// <summary>The prompt shown before anything is typed.</summary>
    public const string Prompt = "Type or paste a code from a results screen.";

    /// <summary>The longest text the box takes: a code with generous spacing.</summary>
    public const int MaximumLength = 40;

    private readonly Func<BoardCode, Task> _play;
    private readonly Func<Task<string?>>? _paste;
    private string _text = string.Empty;
    private BoardCodeCheck _check = BoardCode.Check(null);

    /// <summary>
    /// Initializes a new instance of the <see cref="BoardCodeEntryViewModel"/> class.
    /// </summary>
    /// <param name="play">Starts the board a valid code names.</param>
    /// <param name="paste">Reads the clipboard's text, for Paste; without it there is nothing to paste.</param>
    public BoardCodeEntryViewModel(Func<BoardCode, Task> play, Func<Task<string?>>? paste = null)
    {
        _play = play ?? throw new ArgumentNullException(nameof(play));
        _paste = paste;
        PlayCommand = new RelayCommand(() => _ = PlayAsync(), () => IsValid);
        PasteCommand = new RelayCommand(() => _ = PasteAsync(), () => _paste is not null);
    }

    /// <summary>
    /// Gets or sets the typed text. Each change is checked at once.
    /// </summary>
    public string Text
    {
        get
        {
            return _text;
        }

        set
        {
            if (!SetProperty(ref _text, value ?? string.Empty))
            {
                return;
            }

            _check = BoardCode.Check(_text);
            OnPropertyChanged(nameof(IsValid));
            OnPropertyChanged(nameof(IsError));
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(Code));
            ((RelayCommand)PlayCommand).RaiseCanExecuteChanged();
        }
    }

    /// <summary>
    /// Gets the code once the text is a valid board code.
    /// </summary>
    public BoardCode? Code => _check.Code;

    /// <summary>
    /// Gets a value indicating whether the text is a playable board code.
    /// </summary>
    public bool IsValid => _check.IsValid;

    /// <summary>
    /// Gets a value indicating whether the text has a mistake the player must fix.
    /// </summary>
    public bool IsError => _check.IsError;

    /// <summary>
    /// Gets the line under the box: the prompt, the characters typed so far, what is wrong, or the board a valid code
    /// names (for example "Big Board 5 × 5, ready to play: 5-0K3M-9X2Q-HT7B-1E").
    /// </summary>
    public string StatusText => _check.Status switch
    {
        BoardCodeStatus.Empty => Prompt,
        BoardCodeStatus.Valid when _check.Code is { } code => DescribeCode(code),
        _ => _check.Message,
    };

    /// <summary>
    /// Gets the command that plays the board a valid code names.
    /// </summary>
    public ICommand PlayCommand { get; }

    /// <summary>
    /// Gets the command that pastes the clipboard's text into the field, so a code shared to the Steam Deck needs no
    /// on-screen keyboard; the pasted code is checked as typed text is.
    /// </summary>
    public ICommand PasteCommand { get; }

    /// <summary>
    /// Pastes the clipboard's text, trimmed, into the field; an empty clipboard leaves the field as it is.
    /// </summary>
    /// <returns>A task that completes once the text is in.</returns>
    public async Task PasteAsync()
    {
        if (_paste is null || await _paste().ConfigureAwait(true) is not { } text || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        Text = text.Trim();
    }

    /// <summary>
    /// Describes a valid code: its variant (if any), its board and the code as it is written.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>
    /// For example "Standard 4 × 4, ready to play: 4-0K3M-9X2Q-HT7B-1K", or for a Cipher code "Cipher · Standard 4 × 4,
    /// ready to play: C4-...".
    /// </returns>
    internal static string DescribeCode(BoardCode code)
    {
        int size = Core.Models.GameModeConfig.ForMode(code.Board).GridSize;
        string variant = Core.Setup.VariantRules.NameOf(code.Variant);
        return string.Concat(
            variant.Length == 0 ? string.Empty : variant + " · ",
            GameViewModel.GetModeDisplayName(code.Board),
            " ",
            size.ToString(System.Globalization.CultureInfo.InvariantCulture),
            " × ",
            size.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ", ready to play: ",
            code.Text);
    }

    private Task PlayAsync() => _check.Code is { } code ? _play(code) : Task.CompletedTask;
}
