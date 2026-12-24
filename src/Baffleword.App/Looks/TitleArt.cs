// <copyright file="TitleArt.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia.Media;

/// <summary>
/// One theme variant of the title a look dresses: its illustrated wordmark, decoded the first time the title draws it.
/// Disposing it frees the picture; the look service does that when the look is swapped out. UI thread only.
/// </summary>
public sealed class TitleArt : IDisposable
{
    private readonly Func<IImage> _load;
    private IImage? _wordmark;

    /// <summary>
    /// Initializes a new instance of the <see cref="TitleArt"/> class.
    /// </summary>
    /// <param name="variant">The theme variant the art is for.</param>
    /// <param name="load">Decodes the wordmark.</param>
    public TitleArt(LookVariant variant, Func<IImage> load)
    {
        ArgumentNullException.ThrowIfNull(load);
        Variant = variant;
        _load = load;
    }

    /// <summary>Gets the theme variant the art is for.</summary>
    public LookVariant Variant { get; }

    /// <summary>Gets a value indicating whether the wordmark has been decoded and not freed.</summary>
    public bool IsLoaded => _wordmark is not null;

    /// <summary>Gets a value indicating whether the art has been freed.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Gets the illustrated wordmark, decoding it the first time.</summary>
    /// <exception cref="ObjectDisposedException">The art has been freed.</exception>
    public IImage Wordmark
    {
        get
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            return _wordmark ??= _load();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        IsDisposed = true;
        (_wordmark as IDisposable)?.Dispose();
        _wordmark = null;
    }
}
