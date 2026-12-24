// <copyright file="HitStop.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Hit-stop: briefly drops the world time scale (a near freeze) on a big moment, then eases back to real time.
/// It scales world time only; shake decay and the clock's step count keep running in real time.
/// </summary>
public sealed class HitStop
{
    private float _hold;
    private float _recover;
    private float _recoverTotal;
    private float _floor = 1f;
    private bool _isEnabled = true;

    /// <summary>Gets or sets a value indicating whether hit-stop may change time; disabling ends any hit-stop.</summary>
    public bool IsEnabled
    {
        get
        {
            return _isEnabled;
        }

        set
        {
            _isEnabled = value;
            if (!value)
            {
                Reset();
            }
        }
    }

    /// <summary>Gets the time scale of the last step, in (0, 1].</summary>
    public float TimeScale { get; private set; } = 1f;

    /// <summary>Gets a value indicating whether a hit-stop is in progress.</summary>
    public bool IsActive => _hold > 0f || _recover > 0f;

    /// <summary>
    /// Starts a hit-stop. Ignored while disabled.
    /// </summary>
    /// <param name="holdSeconds">How long the world stays at <paramref name="scale"/>, in real seconds.</param>
    /// <param name="scale">The time scale during the hold, in (0, 1].</param>
    /// <param name="recoverSeconds">How long the ease back to real time takes, in real seconds.</param>
    public void Trigger(float holdSeconds, float scale, float recoverSeconds)
    {
        if (!_isEnabled)
        {
            return;
        }

        _hold = Math.Max(0f, holdSeconds);
        _floor = Math.Clamp(scale, 0.01f, 1f);
        _recover = Math.Max(0f, recoverSeconds);
        _recoverTotal = _recover;
    }

    /// <summary>
    /// Advances by one real step and returns the time scale for it.
    /// </summary>
    /// <param name="realDelta">The real time step.</param>
    /// <returns>The world time scale in (0, 1].</returns>
    public float Step(float realDelta)
    {
        if (_hold > 0f)
        {
            _hold -= realDelta;
            TimeScale = _floor;
        }
        else if (_recover > 0f)
        {
            _recover = Math.Max(0f, _recover - realDelta);
            float progress = 1f - (_recover / _recoverTotal);
            TimeScale = Ease.Lerp(_floor, 1f, Ease.OutCubic(progress));
        }
        else
        {
            TimeScale = 1f;
        }

        return TimeScale;
    }

    /// <summary>
    /// Ends any hit-stop immediately.
    /// </summary>
    public void Reset()
    {
        _hold = 0f;
        _recover = 0f;
        _recoverTotal = 0f;
        TimeScale = 1f;
    }
}
