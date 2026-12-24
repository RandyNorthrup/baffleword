// <copyright file="FeverState.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Fever: a word of <see cref="FeverTuning.WordLength"/> letters or more, or filling the combo
/// meter, starts <see cref="FeverTuning.Duration"/> of multiplied points (7 letters, 10 s of double points shipped). A
/// trigger during Fever starts the time over; it isn't a new Fever. The word that triggers Fever scores before it starts.
/// </summary>
public sealed class FeverState
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FeverState"/> class, off.
    /// </summary>
    /// <param name="tuning">Fever's tuning; the shipped catalog's when <see langword="null"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The tuning's Fever lasts no time or multiplies by less than 1.</exception>
    public FeverState(FeverTuning? tuning = null)
    {
        Tuning = tuning ?? ArcadeTuning.Shipped.Fever;
        if (Tuning.Multiplier < 1 || Tuning.Duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(tuning), Tuning, "Fever multiplies by at least 1 and lasts above zero.");
        }
    }

    /// <summary>Gets Fever's tuning.</summary>
    public FeverTuning Tuning { get; }

    /// <summary>Gets the Fever time left; zero when Fever is off.</summary>
    public TimeSpan Remaining { get; private set; }

    /// <summary>Gets a value indicating whether Fever is on.</summary>
    public bool IsActive => Remaining > TimeSpan.Zero;

    /// <summary>Gets the multiplier words score at now: <see cref="FeverTuning.Multiplier"/> during Fever, otherwise 1.</summary>
    public int CurrentMultiplier => IsActive ? Tuning.Multiplier : 1;

    /// <summary>Gets how many Fevers have started in the session.</summary>
    public int Count { get; private set; }

    /// <summary>
    /// Gets a value indicating whether a valid word starts Fever by its length.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns><see langword="true"/> for <see cref="FeverTuning.WordLength"/> letters or more.</returns>
    public bool StartsFever(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        return word.Length >= Tuning.WordLength;
    }

    /// <summary>
    /// Starts Fever, or starts its time over during one.
    /// </summary>
    /// <returns><see langword="true"/> when a new Fever started; <see langword="false"/> when a running one was refreshed.</returns>
    public bool Start()
    {
        bool started = !IsActive;
        Remaining = Tuning.Duration;
        if (started)
        {
            Count++;
        }

        return started;
    }

    /// <summary>
    /// Lets play time pass.
    /// </summary>
    /// <param name="elapsed">The play time since the previous call.</param>
    /// <returns><see langword="true"/> when Fever ended during this time.</returns>
    public bool Advance(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        if (!IsActive)
        {
            return false;
        }

        Remaining = elapsed >= Remaining ? TimeSpan.Zero : Remaining - elapsed;
        return !IsActive;
    }
}
