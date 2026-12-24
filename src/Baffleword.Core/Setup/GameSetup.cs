// <copyright file="GameSetup.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Setup;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;

/// <summary>
/// Everything that defines a round before it starts: the board, the play style, the variants, the board seed, the
/// timer, the minimum word length, whether hints are allowed and, for a Daily, its date. Immutable, and validated when
/// it is created.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Tournament(GameMode)"/> is the classic game and reproduces <see cref="GameModeConfig"/> exactly: the
/// board's official timer and minimum word length, no variants and a random board. Every setup with the
/// <see cref="PlayStyle.Tournament"/> style has those official rules, so Tournament high scores stay comparable.
/// <see cref="Tournament(GameMode, BoardSeed)"/> plays a shared board code under the same rules, with the
/// <see cref="GameVariants.Seeded"/> variant and a high-score table of its own.
/// </para>
/// <para>
/// <see cref="Casual(GameMode)"/> has no timer and the board's official minimum word length, with hints.
/// <see cref="Custom"/> takes the player's own board, timer (<see cref="CustomRules"/>), minimum word length and hints
/// choice. Both are unranked (<see cref="IsRanked"/>): they count toward lifetime statistics and achievements but
/// never enter a high-score table. Hints are only ever allowed in Casual and Custom.
/// </para>
/// <para>
/// <see cref="Daily"/> plays the board of a date (<see cref="DailySeed"/>) under the official Tournament rules: ranked,
/// in the Daily records rather than a high-score table. <see cref="Practice"/> replays a known board under the same
/// rules, unranked.
/// </para>
/// <para>
/// The display variants (<see cref="GameVariants.Numbers"/> and <see cref="GameVariants.Cipher"/>) change only what the
/// player sees. <see cref="Tournament(GameMode, GameVariants)"/> plays one on a fresh board under the official rules,
/// and a Custom setup may add one (<see cref="VariantRules"/> refuses them anywhere else, and refuses both together).
/// </para>
/// <para>
/// High scores are kept per board, <see cref="PlayStyleKey"/> and <see cref="VariantsKey"/> (see
/// <see cref="HighScoreTable"/>). Both keys are stable text: a Tournament round with no variants has the keys
/// <c>"Tournament"</c> and <c>""</c>, the table that every score recorded before setups existed belongs to, so a
/// Numbers or Cipher round is ranked in a table of its own.
/// </para>
/// </remarks>
public sealed record GameSetup
{
    /// <summary>
    /// The lowest minimum word length a setup may ask for.
    /// </summary>
    public const int ShortestMinimumWordLength = 3;

    private const string VariantsSeparator = ",";

    // The canonical key lists variant names in ordinal name order. Stored high scores depend on that rule.
    private static readonly (GameVariants Flag, string Name)[] _variantsInKeyOrder = Enum.GetValues<GameVariants>()
        .Where(flag => flag != GameVariants.None)
        .Select(flag => (Flag: flag, Name: flag.ToString()))
        .OrderBy(variant => variant.Name, StringComparer.Ordinal)
        .ToArray();

    private static readonly GameVariants _knownVariants = _variantsInKeyOrder.Aggregate(GameVariants.None, (all, variant) => all | variant.Flag);

    /// <summary>
    /// Initializes a new instance of the <see cref="GameSetup"/> class.
    /// </summary>
    /// <param name="board">The board: its size and dice.</param>
    /// <param name="style">The play style.</param>
    /// <param name="variants">The variants; <see cref="GameVariants.None"/> for none.</param>
    /// <param name="boardSeed">
    /// The seed of the board to play, or <see langword="null"/> for a random board. Required by
    /// <see cref="GameVariants.Seeded"/> and allowed otherwise only for <see cref="PlayStyle.Daily"/>, whose seed is
    /// the one <see cref="DailySeed"/> gives its date and board.
    /// </param>
    /// <param name="timerDuration">The round timer, or <see langword="null"/> for an untimed round.</param>
    /// <param name="minimumWordLength">The fewest letters a word needs to count.</param>
    /// <param name="hintsEnabled">
    /// Whether the player may ask for hints; only <see cref="PlayStyle.Casual"/> and <see cref="PlayStyle.Custom"/>
    /// allow them.
    /// </param>
    /// <param name="dailyDate">The date of a <see cref="PlayStyle.Daily"/> setup; <see langword="null"/> for every other style.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The board, play style or a variant is unknown, the minimum word length is below
    /// <see cref="ShortestMinimumWordLength"/> or above the number of dice on the board, the timer is not
    /// longer than zero, or a Custom setup breaks <see cref="CustomRules"/>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// The seed does not fit the variants and play style, the display variants break <see cref="VariantRules"/> (both
    /// at once, or one outside Tournament and Custom), a Daily setup has no date or another board's seed, a Practice
    /// setup has no seed, a Tournament, Daily or Practice setup does not use the board's official timer and minimum word
    /// length, a Casual setup is timed or changes the official minimum word length, or hints are asked for outside
    /// Casual and Custom. The message says which.
    /// </exception>
    public GameSetup(
        GameMode board,
        PlayStyle style,
        GameVariants variants,
        BoardSeed? boardSeed,
        TimeSpan? timerDuration,
        int minimumWordLength,
        bool hintsEnabled = false,
        DateOnly? dailyDate = null)
    {
        GameModeConfig config = ConfigFor(board);
        ValidateStyleAndVariants(style, variants, boardSeed);
        if (VariantRules.Check(style, variants) is { } variantProblem)
        {
            throw new ArgumentException(variantProblem, nameof(variants));
        }

        ValidateDailyAndPractice(board, style, variants, boardSeed, dailyDate);
        ValidateRules(config, timerDuration, minimumWordLength);
        switch (style)
        {
            case PlayStyle.Tournament:
            case PlayStyle.Daily:
            case PlayStyle.Practice:
                ValidateOfficialRules(style, config, timerDuration, minimumWordLength);
                break;
            case PlayStyle.Casual:
                ValidateCasualRules(config, timerDuration, minimumWordLength);
                break;
            case PlayStyle.Custom:
                ValidateCustomRules(board, timerDuration, minimumWordLength);
                break;
            default:
                break;
        }

        if (hintsEnabled && !AllowsHints(style))
        {
            throw new ArgumentException(
                $"Hints are only allowed in Casual and Custom rounds, not {style}.",
                nameof(hintsEnabled));
        }

        Board = board;
        Style = style;
        Variants = variants;
        BoardSeed = boardSeed;
        TimerDuration = timerDuration;
        MinimumWordLength = minimumWordLength;
        HintsEnabled = hintsEnabled;
        DailyDate = dailyDate;
    }

    /// <summary>
    /// Gets the board: its size and dice.
    /// </summary>
    public GameMode Board { get; }

    /// <summary>
    /// Gets the play style.
    /// </summary>
    public PlayStyle Style { get; }

    /// <summary>
    /// Gets the variants.
    /// </summary>
    public GameVariants Variants { get; }

    /// <summary>
    /// Gets the seed of the board to play, or <see langword="null"/> for a random board.
    /// </summary>
    public BoardSeed? BoardSeed { get; }

    /// <summary>
    /// Gets the round timer, or <see langword="null"/> for an untimed round (Casual, or Custom with no timer).
    /// </summary>
    public TimeSpan? TimerDuration { get; }

    /// <summary>
    /// Gets the fewest letters a word needs to count.
    /// </summary>
    public int MinimumWordLength { get; }

    /// <summary>
    /// Gets a value indicating whether the player may ask for hints. Only Casual and Custom setups allow them.
    /// </summary>
    public bool HintsEnabled { get; }

    /// <summary>
    /// Gets the date of a Daily setup: the player's local calendar date the board belongs to. <see langword="null"/>
    /// for every other style.
    /// </summary>
    public DateOnly? DailyDate { get; }

    /// <summary>
    /// Gets a value indicating whether the round has a timer.
    /// </summary>
    public bool IsTimed => TimerDuration is not null;

    /// <summary>
    /// Gets a value indicating whether the board comes from a shared board seed (<see cref="GameVariants.Seeded"/>).
    /// </summary>
    public bool IsSeeded => (Variants & GameVariants.Seeded) != GameVariants.None;

    /// <summary>
    /// Gets how the letters are shown: <see cref="GameVariants.Numbers"/>, <see cref="GameVariants.Cipher"/>, or
    /// <see cref="GameVariants.None"/> for plain letters.
    /// </summary>
    public GameVariants DisplayVariant => VariantRules.DisplayVariantOf(Variants);

    /// <summary>
    /// Gets a value indicating whether the tiles show numbers (<see cref="GameVariants.Numbers"/>).
    /// </summary>
    public bool IsNumbers => DisplayVariant == GameVariants.Numbers;

    /// <summary>
    /// Gets a value indicating whether the tiles show cipher symbols (<see cref="GameVariants.Cipher"/>).
    /// </summary>
    public bool IsCipher => DisplayVariant == GameVariants.Cipher;

    /// <summary>
    /// Gets a value indicating whether the round is ranked: its score is kept in a ranked table (a high-score table, or
    /// the Daily records for a Daily) and it counts toward the best ranked score. Casual, Custom and Practice rounds are
    /// unranked.
    /// </summary>
    public bool IsRanked => IsRankedStyle(Style);

    /// <summary>
    /// Gets the stable text for <see cref="Style"/> that high scores are stored under, such as <c>Tournament</c>.
    /// </summary>
    public string PlayStyleKey => FormatPlayStyleKey(Style);

    /// <summary>
    /// Gets the canonical text for <see cref="Variants"/> that high scores are stored under: the variant names in
    /// ordinal order, comma-separated, or an empty string for none (see <see cref="FormatVariantsKey"/>).
    /// </summary>
    public string VariantsKey => FormatVariantsKey(Variants);

    /// <summary>
    /// Creates the classic Tournament setup for a board: its official timer and minimum word length
    /// (<see cref="GameModeConfig"/>), no variants and a random board.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The Tournament setup for <paramref name="board"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    public static GameSetup Tournament(GameMode board)
    {
        GameModeConfig config = ConfigFor(board);
        return new GameSetup(board, PlayStyle.Tournament, GameVariants.None, boardSeed: null, OfficialTimer(config), config.MinWordLength);
    }

    /// <summary>
    /// Creates a Tournament setup on the board that <paramref name="seed"/> identifies, with the
    /// <see cref="GameVariants.Seeded"/> variant. A known board can be practised, so seeded scores keep a table of
    /// their own.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="seed">The seed of the board to play.</param>
    /// <returns>The seeded Tournament setup.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    public static GameSetup Tournament(GameMode board, BoardSeed seed)
    {
        GameModeConfig config = ConfigFor(board);
        return new GameSetup(board, PlayStyle.Tournament, GameVariants.Seeded, seed, OfficialTimer(config), config.MinWordLength);
    }

    /// <summary>
    /// Creates a Tournament setup on a fresh board shown with a display variant: the board's official timer and minimum
    /// word length, ranked in a high-score table of the variant's own (the Play hub's Variants cards).
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="variant">
    /// <see cref="GameVariants.Numbers"/> or <see cref="GameVariants.Cipher"/>; <see cref="GameVariants.None"/> is the
    /// plain <see cref="Tournament(GameMode)"/> setup.
    /// </param>
    /// <returns>The Tournament setup with the variant.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="variant"/> is not a display variant (Seeded needs a seed), or names both display variants.
    /// </exception>
    public static GameSetup Tournament(GameMode board, GameVariants variant)
    {
        GameModeConfig config = ConfigFor(board);
        return new GameSetup(board, PlayStyle.Tournament, DisplayOnly(variant), boardSeed: null, OfficialTimer(config), config.MinWordLength);
    }

    /// <summary>
    /// Creates a Tournament setup on the board a board code names, shown with the code's display variant: the official
    /// rules, the <see cref="GameVariants.Seeded"/> variant and a high-score table of its own. A Cipher code reproduces
    /// the round's whole key, which is drawn from the board seed.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="seed">The seed of the board to play.</param>
    /// <param name="variant">The code's display variant: Numbers, Cipher, or None for plain letters.</param>
    /// <returns>The seeded Tournament setup.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    /// <exception cref="ArgumentException"><paramref name="variant"/> is not a display variant, or names both.</exception>
    public static GameSetup Tournament(GameMode board, BoardSeed seed, GameVariants variant)
    {
        GameModeConfig config = ConfigFor(board);
        return new GameSetup(board, PlayStyle.Tournament, DisplayOnly(variant) | GameVariants.Seeded, seed, OfficialTimer(config), config.MinWordLength);
    }

    /// <summary>
    /// Creates the Casual setup for a board: no timer, the board's official minimum word length, hints allowed, no
    /// variants and a random board. Casual rounds are unranked.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The Casual setup for <paramref name="board"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    public static GameSetup Casual(GameMode board)
    {
        GameModeConfig config = ConfigFor(board);
        return new GameSetup(board, PlayStyle.Casual, GameVariants.None, boardSeed: null, timerDuration: null, config.MinWordLength, hintsEnabled: true);
    }

    /// <summary>
    /// Creates a Custom setup with the player's own rules, checked against <see cref="CustomRules"/>. Custom rounds are
    /// unranked.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="timerDuration">A timer of 1 to 10 whole minutes, or <see langword="null"/> for no timer.</param>
    /// <param name="minimumWordLength">The fewest letters a word needs to count: 3 to 5.</param>
    /// <param name="hintsEnabled">Whether the player may ask for hints.</param>
    /// <param name="variant">The display variant: Numbers, Cipher, or None (the default) for plain letters.</param>
    /// <returns>The Custom setup.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The board is unknown or a rule breaks <see cref="CustomRules"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="variant"/> is not a display variant, or names both.</exception>
    public static GameSetup Custom(GameMode board, TimeSpan? timerDuration, int minimumWordLength, bool hintsEnabled, GameVariants variant = GameVariants.None) =>
        new(board, PlayStyle.Custom, DisplayOnly(variant), boardSeed: null, timerDuration, minimumWordLength, hintsEnabled);

    /// <summary>
    /// Creates the Daily setup of a board for a date: the board <see cref="DailySeed"/> gives that date, under the
    /// board's official Tournament timer and minimum word length, with no hints. Daily rounds are ranked in the Daily
    /// records, one attempt per board per day.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="date">The Daily's date: the player's local calendar date.</param>
    /// <returns>The Daily setup.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    public static GameSetup Daily(GameMode board, DateOnly date)
    {
        GameModeConfig config = ConfigFor(board);
        return new GameSetup(
            board,
            PlayStyle.Daily,
            GameVariants.None,
            DailySeed.For(date, board),
            OfficialTimer(config),
            config.MinWordLength,
            hintsEnabled: false,
            dailyDate: date);
    }

    /// <summary>
    /// Creates a Practice setup: the board <paramref name="seed"/> identifies, replayed under the board's official
    /// Tournament timer and minimum word length, unranked and without hints. "Practice this board" on a used Daily
    /// starts one; it never touches a high-score table, the Daily records or the streak.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="seed">The seed of the board to replay.</param>
    /// <returns>The Practice setup, with the <see cref="GameVariants.Seeded"/> variant.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    public static GameSetup Practice(GameMode board, BoardSeed seed)
    {
        GameModeConfig config = ConfigFor(board);
        return new GameSetup(board, PlayStyle.Practice, GameVariants.Seeded, seed, OfficialTimer(config), config.MinWordLength);
    }

    /// <summary>
    /// Gets a value indicating whether a play style is ranked (<see cref="IsRanked"/>).
    /// </summary>
    /// <param name="style">The play style.</param>
    /// <returns><see langword="false"/> for Casual, Custom and Practice; <see langword="true"/> otherwise.</returns>
    public static bool IsRankedStyle(PlayStyle style) => style is not (PlayStyle.Casual or PlayStyle.Custom or PlayStyle.Practice);

    /// <summary>
    /// Gets a value indicating whether a play style allows hints.
    /// </summary>
    /// <param name="style">The play style.</param>
    /// <returns><see langword="true"/> for Casual and Custom only.</returns>
    public static bool AllowsHints(PlayStyle style) => style is PlayStyle.Casual or PlayStyle.Custom;

    /// <summary>
    /// Describes a round given only its board, timer and minimum word length: the Tournament setup when those are
    /// the board's official rules, otherwise a <see cref="PlayStyle.Custom"/> setup with them (and no hints). Used by
    /// callers that still start rounds from rules rather than from a setup.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="timerDuration">The round timer.</param>
    /// <param name="minimumWordLength">The fewest letters a word needs to count.</param>
    /// <returns>The setup those rules describe.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The board is unknown or a rule is out of range, including rules that are not official and break
    /// <see cref="CustomRules"/>.
    /// </exception>
    public static GameSetup ForRules(GameMode board, TimeSpan timerDuration, int minimumWordLength)
    {
        GameModeConfig config = ConfigFor(board);
        return timerDuration == OfficialTimer(config) && minimumWordLength == config.MinWordLength
            ? Tournament(board)
            : new GameSetup(board, PlayStyle.Custom, GameVariants.None, boardSeed: null, timerDuration, minimumWordLength);
    }

    /// <summary>
    /// Gets the stable text for a play style: its member name, such as <c>Tournament</c>.
    /// </summary>
    /// <param name="style">The play style.</param>
    /// <returns>The play style's key.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="style"/> is not a known play style.</exception>
    public static string FormatPlayStyleKey(PlayStyle style)
    {
        return Enum.IsDefined(style)
            ? style.ToString()
            : throw new ArgumentOutOfRangeException(nameof(style), style, "Unknown play style.");
    }

    /// <summary>
    /// Parses a play style key written by <see cref="FormatPlayStyleKey"/>. Matching is exact: case and
    /// numeric values are not accepted.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="style">The play style, or <see cref="PlayStyle.Tournament"/> when parsing fails.</param>
    /// <returns><see langword="true"/> if <paramref name="key"/> names a play style.</returns>
    public static bool TryParsePlayStyleKey([NotNullWhen(true)] string? key, out PlayStyle style)
    {
        // Enum.TryParse also accepts numbers, lists and padded names; only an exact member name is a key.
        if (key is not null && Enum.TryParse(key, ignoreCase: false, out PlayStyle parsed) && IsMemberName(parsed, key))
        {
            style = parsed;
            return true;
        }

        style = PlayStyle.Tournament;
        return false;
    }

    /// <summary>
    /// Gets the canonical text for a set of variants: each set flag's name, in ordinal name order, joined by
    /// commas without spaces. <see cref="GameVariants.None"/> is the empty string. For example,
    /// <c>Seeded | Cipher</c> is <c>"Cipher,Seeded"</c>.
    /// </summary>
    /// <param name="variants">The variants.</param>
    /// <returns>The canonical key; the same set always gives the same text.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="variants"/> has an unknown flag.</exception>
    public static string FormatVariantsKey(GameVariants variants)
    {
        if ((variants & ~_knownVariants) != GameVariants.None)
        {
            throw new ArgumentOutOfRangeException(nameof(variants), variants, "Unknown variant flags.");
        }

        return string.Join(
            VariantsSeparator,
            _variantsInKeyOrder.Where(variant => (variants & variant.Flag) != GameVariants.None).Select(variant => variant.Name));
    }

    /// <summary>
    /// Parses a variants key written by <see cref="FormatVariantsKey"/>. Only the canonical text is accepted:
    /// names in order, no repeats, no spaces.
    /// </summary>
    /// <param name="key">The key; the empty string is <see cref="GameVariants.None"/>.</param>
    /// <param name="variants">The variants, or <see cref="GameVariants.None"/> when parsing fails.</param>
    /// <returns><see langword="true"/> if <paramref name="key"/> is a canonical variants key.</returns>
    public static bool TryParseVariantsKey([NotNullWhen(true)] string? key, out GameVariants variants)
    {
        variants = GameVariants.None;
        if (key is null)
        {
            return false;
        }

        if (key.Length == 0)
        {
            return true;
        }

        GameVariants parsed = GameVariants.None;
        foreach (string name in key.Split(VariantsSeparator))
        {
            (GameVariants Flag, string Name) match = Array.Find(_variantsInKeyOrder, variant => string.Equals(variant.Name, name, StringComparison.Ordinal));
            if (match.Flag == GameVariants.None)
            {
                return false;
            }

            parsed |= match.Flag;
        }

        if (!string.Equals(FormatVariantsKey(parsed), key, StringComparison.Ordinal))
        {
            return false;
        }

        variants = parsed;
        return true;
    }

    private static TimeSpan OfficialTimer(GameModeConfig config) => TimeSpan.FromSeconds(config.DefaultTimerSeconds);

    private static GameVariants DisplayOnly(GameVariants variant)
    {
        return (variant & ~VariantRules.DisplayVariants) == GameVariants.None
            ? variant
            : throw new ArgumentException(
                $"Only a display variant (Numbers or Cipher) can be chosen here, not {variant}. A seeded board takes its seed instead.",
                nameof(variant));
    }

    private static bool IsMemberName(PlayStyle style, string key) =>
        Enum.IsDefined(style) && string.Equals(style.ToString(), key, StringComparison.Ordinal);

    private static GameModeConfig ConfigFor(GameMode board)
    {
        return Enum.IsDefined(board)
            ? GameModeConfig.ForMode(board)
            : throw new ArgumentOutOfRangeException(nameof(board), board, "Unknown board.");
    }

    private static string FormatTimer(TimeSpan timer) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)timer.TotalMinutes}:{timer.Seconds:00}");

    private static void ValidateStyleAndVariants(PlayStyle style, GameVariants variants, BoardSeed? boardSeed)
    {
        if (!Enum.IsDefined(style))
        {
            throw new ArgumentOutOfRangeException(nameof(style), style, "Unknown play style.");
        }

        if ((variants & ~_knownVariants) != GameVariants.None)
        {
            throw new ArgumentOutOfRangeException(nameof(variants), variants, "Unknown variant flags.");
        }

        bool seeded = (variants & GameVariants.Seeded) != GameVariants.None;
        if (seeded && boardSeed is null)
        {
            throw new ArgumentException("The Seeded variant needs a board seed.", nameof(boardSeed));
        }

        if (!seeded && boardSeed is not null && style != PlayStyle.Daily)
        {
            throw new ArgumentException(
                "A board seed needs the Seeded variant (or the Daily play style). Without it the board must be random, so seeded and random boards never share a high-score table.",
                nameof(boardSeed));
        }
    }

    private static void ValidateDailyAndPractice(GameMode board, PlayStyle style, GameVariants variants, BoardSeed? boardSeed, DateOnly? dailyDate)
    {
        if (style != PlayStyle.Daily)
        {
            if (dailyDate is not null)
            {
                throw new ArgumentException($"Only a Daily setup has a date, not a {style} setup.", nameof(dailyDate));
            }

            if (style == PlayStyle.Practice && boardSeed is null)
            {
                throw new ArgumentException("A Practice round replays a known board, so it needs a board seed (the Seeded variant).", nameof(boardSeed));
            }

            return;
        }

        if (dailyDate is not { } date)
        {
            throw new ArgumentException("A Daily setup needs its date.", nameof(dailyDate));
        }

        if ((variants & GameVariants.Seeded) != GameVariants.None)
        {
            throw new ArgumentException("A Daily plays the board of its date, not a shared board code, so it can't have the Seeded variant.", nameof(variants));
        }

        BoardSeed expected = DailySeed.For(date, board);
        if (boardSeed != expected)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The {board} Daily of {DailySeed.FormatDate(date)} plays seed {expected.Code}, not {boardSeed?.Code ?? "a random board"}."),
                nameof(boardSeed));
        }
    }

    private static void ValidateRules(GameModeConfig config, TimeSpan? timerDuration, int minimumWordLength)
    {
        int dice = config.GridSize * config.GridSize;
        if (minimumWordLength < ShortestMinimumWordLength || minimumWordLength > dice)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimumWordLength),
                minimumWordLength,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The minimum word length must be from {ShortestMinimumWordLength} to {dice}, the number of dice on the {config.Mode} board."));
        }

        if (timerDuration is { } timer && timer <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timerDuration),
                timer,
                "A timed round needs a timer longer than zero. Use no timer (null) for an untimed round.");
        }
    }

    private static void ValidateOfficialRules(PlayStyle style, GameModeConfig config, TimeSpan? timerDuration, int minimumWordLength)
    {
        TimeSpan official = OfficialTimer(config);
        if (timerDuration != official)
        {
            string actual = timerDuration is { } timer ? FormatTimer(timer) : "no timer";
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A {style} round on the {config.Mode} board uses the official {FormatTimer(official)} timer, not {actual}. Use the Custom play style for other timers."),
                nameof(timerDuration));
        }

        if (minimumWordLength != config.MinWordLength)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A {style} round on the {config.Mode} board counts words of {config.MinWordLength} or more letters, not {minimumWordLength}. Use the Custom play style for other minimum lengths."),
                nameof(minimumWordLength));
        }
    }

    private static void ValidateCasualRules(GameModeConfig config, TimeSpan? timerDuration, int minimumWordLength)
    {
        if (timerDuration is { } timer)
        {
            throw new ArgumentException(
                $"A Casual round has no timer, not {FormatTimer(timer)}. Use the Custom play style for a timed round.",
                nameof(timerDuration));
        }

        if (minimumWordLength != config.MinWordLength)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A Casual round on the {config.Mode} board counts words of {config.MinWordLength} or more letters, not {minimumWordLength}. Use the Custom play style for other minimum lengths."),
                nameof(minimumWordLength));
        }
    }

    private static void ValidateCustomRules(GameMode board, TimeSpan? timerDuration, int minimumWordLength)
    {
        if (CustomRules.CheckTimer(timerDuration) is { } timerProblem)
        {
            throw new ArgumentOutOfRangeException(nameof(timerDuration), timerDuration, timerProblem);
        }

        if (CustomRules.CheckMinimumWordLength(board, minimumWordLength) is { } lengthProblem)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumWordLength), minimumWordLength, lengthProblem);
        }
    }
}
