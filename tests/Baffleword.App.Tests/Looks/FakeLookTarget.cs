// <copyright file="FakeLookTarget.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using Avalonia.Controls;
using Baffleword.App.Looks;

/// <summary>
/// Stands in for the application's resources: keeps only the dictionary showing now, as the application does, and
/// checks that every swap replaces the dictionary that was showing.
/// </summary>
internal sealed class FakeLookTarget : ILookResourceTarget
{
    public IResourceDictionary? Current { get; private set; }

    public int Swaps { get; private set; }

    public void Swap(IResourceDictionary? previous, IResourceDictionary replacement)
    {
        if (!ReferenceEquals(previous, Current))
        {
            throw new InvalidOperationException("The look service swapped out a dictionary that was not showing.");
        }

        Current = replacement;
        Swaps++;
    }
}
