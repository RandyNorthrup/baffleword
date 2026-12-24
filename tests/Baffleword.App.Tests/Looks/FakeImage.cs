// <copyright file="FakeImage.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using Avalonia;
using Avalonia.Media;

/// <summary>
/// A picture that only records whether it was freed.
/// </summary>
internal sealed class FakeImage : IImage, IDisposable
{
    public Size Size => new(64, 64);

    public bool IsDisposed { get; private set; }

    public void Draw(DrawingContext context, Rect sourceRect, Rect destRect)
    {
    }

    public void Dispose() => IsDisposed = true;
}
