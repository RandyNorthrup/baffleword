// <copyright file="ScriptedRandomSource.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Random;

using Baffleword.Core.Random;

/// <summary>
/// A <see cref="RandomSource"/> that returns a fixed script of raw 32-bit draws, so tests can drive the shared
/// bounded-integer and double algorithms through exact values.
/// </summary>
internal sealed class ScriptedRandomSource : RandomSource
{
    private readonly Queue<uint> _values;

    public ScriptedRandomSource(params uint[] values)
    {
        _values = new Queue<uint>(values);
    }

    /// <summary>Gets the number of raw draws taken so far.</summary>
    public int DrawCount { get; private set; }

    public override uint NextUInt32()
    {
        DrawCount++;
        return _values.Count > 0
            ? _values.Dequeue()
            : throw new InvalidOperationException("The script has no more values.");
    }
}
