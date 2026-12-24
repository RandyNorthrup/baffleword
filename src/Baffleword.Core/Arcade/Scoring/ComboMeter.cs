// <copyright file="ComboMeter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The combo meter: quick valid words build the multiplier from ×1.0 up (to ×3.0 with the
/// shipped <see cref="ComboTuning"/>); an invalid word or idling drains it.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>The meter has <see cref="ComboTuning.MaximumSteps"/> steps, each worth
/// <see cref="ComboTuning.HundredthsPerStep"/> hundredths (8 of ×0.25 shipped). A word scores at the multiplier it finds;
/// then every valid word adds a step and restarts the idle clock.</description></item>
/// <item><description>Idling drains it: once <see cref="ComboTuning.Window"/> passes without a valid word, the meter
/// loses a step, and another every <see cref="ComboTuning.DrainInterval"/> after that.</description></item>
/// <item><description>A word that isn't a word costs <see cref="ComboTuning.InvalidWordPenalty"/> steps at once. A word
/// found again, a too-short trace or a refused path changes nothing.</description></item>
/// <item><description>Filling the meter is one of Fever's two triggers.</description></item>
/// </list>
/// </remarks>
public sealed class ComboMeter
{
    private const int BaseHundredths = 100;

    private TimeSpan _idle;

    /// <summary>
    /// Initializes a new instance of the <see cref="ComboMeter"/> class, empty.
    /// </summary>
    /// <param name="tuning">The meter's tuning; the shipped catalog's when <see langword="null"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The tuning has no steps or no drain interval.</exception>
    public ComboMeter(ComboTuning? tuning = null)
    {
        Tuning = tuning ?? ArcadeTuning.Shipped.Combo;
        if (Tuning.MaximumSteps < 1 || Tuning.DrainInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(tuning), Tuning, "A combo meter needs at least one step and a drain interval above zero.");
        }
    }

    /// <summary>Gets the meter's tuning.</summary>
    public ComboTuning Tuning { get; }

    /// <summary>Gets the meter's steps, 0 to <see cref="ComboTuning.MaximumSteps"/>.</summary>
    public int Steps { get; private set; }

    /// <summary>Gets the multiplier in hundredths: 100 (×1.0) and up, 300 (×3.0) when full with the shipped tuning.</summary>
    public int MultiplierHundredths => BaseHundredths + (Steps * Tuning.HundredthsPerStep);

    /// <summary>Gets the highest multiplier the meter has reached, in hundredths.</summary>
    public int BestMultiplierHundredths { get; private set; } = BaseHundredths;

    /// <summary>Gets a value indicating whether the meter is full.</summary>
    public bool IsFull => Steps == Tuning.MaximumSteps;

    /// <summary>Gets how full the meter is, from 0 to 1.</summary>
    public double Fill => Steps / (double)Tuning.MaximumSteps;

    /// <summary>Gets how hot the meter is.</summary>
    public ComboHeat Heat => Steps switch
    {
        _ when IsFull => ComboHeat.WhiteHot,
        int steps when steps >= Tuning.HotSteps => ComboHeat.Hot,
        int steps when steps >= Tuning.WarmSteps => ComboHeat.Warm,
        _ => ComboHeat.Cool,
    };

    /// <summary>Gets the play time since the last valid word.</summary>
    public TimeSpan Idle => _idle;

    /// <summary>
    /// Counts a valid word: one more step, and the idle clock starts again.
    /// </summary>
    /// <returns><see langword="true"/> when this word filled the meter.</returns>
    public bool CountValidWord()
    {
        bool wasFull = IsFull;
        Steps = Math.Min(Tuning.MaximumSteps, Steps + 1);
        _idle = TimeSpan.Zero;
        BestMultiplierHundredths = Math.Max(BestMultiplierHundredths, MultiplierHundredths);
        return IsFull && !wasFull;
    }

    /// <summary>
    /// Counts a word that isn't a word: <see cref="ComboTuning.InvalidWordPenalty"/> steps fewer.
    /// </summary>
    /// <returns>The steps lost.</returns>
    public int CountInvalidWord()
    {
        int before = Steps;
        Steps = Math.Max(0, Steps - Tuning.InvalidWordPenalty);
        return before - Steps;
    }

    /// <summary>
    /// Lets play time pass: an idle meter drains.
    /// </summary>
    /// <param name="elapsed">The play time since the previous call.</param>
    /// <returns>The steps lost.</returns>
    public int Advance(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        int drainedBefore = DrainedBy(_idle);
        _idle += elapsed;
        int lost = Math.Min(Steps, DrainedBy(_idle) - drainedBefore);
        Steps -= lost;
        return lost;
    }

    // The steps an idle meter has lost after a time without a valid word: one when the window ends, then one per
    // interval.
    private int DrainedBy(TimeSpan idle) =>
        idle < Tuning.Window ? 0 : (int)((idle - Tuning.Window).Ticks / Tuning.DrainInterval.Ticks) + 1;
}
