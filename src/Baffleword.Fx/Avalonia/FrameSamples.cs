// <copyright file="FrameSamples.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using System.Diagnostics;

/// <summary>
/// The cost of a control's recent frames, written on the render thread and readable from any thread: how long each took
/// and what the render thread allocated while drawing it, the last <see cref="Capacity"/> of them. Recording a frame
/// allocates nothing, so the samples never cost what they measure.
/// </summary>
public sealed class FrameSamples
{
    /// <summary>The number of recent frames kept.</summary>
    public const int Capacity = 240;

    private readonly double[] _milliseconds = new double[Capacity];
    private readonly long[] _allocations = new long[Capacity];
    private readonly Lock _gate = new();
    private int _cursor;
    private int _count;

    /// <summary>
    /// Gets the recent frames' cost, oldest first, in milliseconds.
    /// </summary>
    /// <returns>A copy of the samples.</returns>
    public double[] Milliseconds() => Snapshot(_milliseconds);

    /// <summary>
    /// Gets the bytes the render thread allocated in each recent frame, oldest first.
    /// </summary>
    /// <returns>A copy of the samples.</returns>
    public long[] Allocations() => Snapshot(_allocations);

    /// <summary>Forgets the samples, so a measurement starts clean.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _cursor = 0;
            _count = 0;
        }
    }

    /// <summary>
    /// Records a frame.
    /// </summary>
    /// <param name="startTimestamp">The <see cref="Stopwatch"/> timestamp at which the frame started.</param>
    /// <param name="allocated">The bytes the render thread allocated while drawing it.</param>
    public void Record(long startTimestamp, long allocated)
    {
        double milliseconds = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
        lock (_gate)
        {
            _milliseconds[_cursor] = milliseconds;
            _allocations[_cursor] = allocated;
            _cursor = (_cursor + 1) % Capacity;
            _count = Math.Min(Capacity, _count + 1);
        }
    }

    private T[] Snapshot<T>(T[] ring)
    {
        lock (_gate)
        {
            var copy = new T[_count];
            int start = (_cursor - _count + Capacity) % Capacity;
            for (int i = 0; i < _count; i++)
            {
                copy[i] = ring[(start + i) % Capacity];
            }

            return copy;
        }
    }
}
