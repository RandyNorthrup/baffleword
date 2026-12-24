// <copyright file="FxService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

using System.Collections.Immutable;

/// <summary>
/// The application's <see cref="IFxService"/>: resolves tile indices through the current board layout, keeps the
/// quality and reduced-motion preferences, and posts immutable commands to the attached sink (the effects layer).
/// Events raised while no sink is attached are dropped; preferences are replayed when a sink attaches.
/// Not thread-safe: use it from the UI thread.
/// </summary>
public sealed class FxService : IFxService
{
    /// <summary>The reference tile size used before a board layout is published.</summary>
    public const float DefaultUnitSize = 56f;

    private const float ScoreLiftFraction = 0.15f;

    private IFxCommandSink? _sink;

    /// <summary>Gets the current board layout.</summary>
    public FxBoardLayout BoardLayout { get; private set; } = FxBoardLayout.Empty;

    /// <summary>Gets the current quality preference.</summary>
    public FxQualityMode QualityMode { get; private set; }

    /// <summary>Gets a value indicating whether reduced motion is on.</summary>
    public bool ReducedMotion { get; private set; }

    /// <summary>Gets the colors the word trail is drawn in, or <see langword="null"/> for its preset's.</summary>
    public Engine.FxTrailColors? TrailColors { get; private set; }

    /// <summary>Gets a value indicating whether a sink is attached.</summary>
    public bool IsAttached => _sink is not null;

    private float UnitSize => BoardLayout.TileSize > 0f ? BoardLayout.TileSize : DefaultUnitSize;

    /// <summary>
    /// Attaches the sink that receives commands and replays the current preferences to it.
    /// </summary>
    /// <param name="sink">The sink, typically the effects layer.</param>
    public void Attach(IFxCommandSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        _sink = sink;
        sink.Post(new SetQualityCommand(QualityMode));
        sink.Post(new SetReducedMotionCommand(ReducedMotion));
        sink.Post(new SetTrailColorsCommand(TrailColors));
    }

    /// <summary>
    /// Detaches the sink if it is the attached one.
    /// </summary>
    /// <param name="sink">The sink to detach.</param>
    public void Detach(IFxCommandSink sink)
    {
        if (ReferenceEquals(_sink, sink))
        {
            _sink = null;
        }
    }

    /// <inheritdoc/>
    public void SetBoardLayout(FxBoardLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        BoardLayout = layout;
    }

    /// <inheritdoc/>
    public void TileSelected(int tileIndex)
    {
        if (BoardLayout.TryGetTile(tileIndex, out FxRect tile))
        {
            TileSelected(tile);
        }
    }

    /// <inheritdoc/>
    public void TileSelected(FxRect tile) => Post(new TileSelectedCommand(tile));

    /// <inheritdoc/>
    public void PathUpdated(IReadOnlyList<int> tileIndices) => Post(new PathUpdatedCommand(ResolveCenters(tileIndices), UnitSize));

    /// <inheritdoc/>
    public void PathUpdated(IReadOnlyList<FxPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        Post(new PathUpdatedCommand([.. points], UnitSize));
    }

    /// <inheritdoc/>
    public void WordAccepted(IReadOnlyList<int> tileIndices, int wordLength, int score) =>
        WordAccepted(ResolveTiles(tileIndices), wordLength, score);

    /// <inheritdoc/>
    public void WordAccepted(IReadOnlyList<FxRect> tiles, int wordLength, int score)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        Post(new WordAcceptedCommand([.. tiles], wordLength, score));
    }

    /// <inheritdoc/>
    public void WordRejected(IReadOnlyList<int> tileIndices) => WordRejected(ResolveTiles(tileIndices));

    /// <inheritdoc/>
    public void WordRejected(IReadOnlyList<FxRect> tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        Post(new WordRejectedCommand([.. tiles]));
    }

    /// <inheritdoc/>
    public void ScorePopped(FxPoint position, string text)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        Post(new ScorePoppedCommand(position, text, UnitSize));
    }

    /// <inheritdoc/>
    public void ScorePopped(int tileIndex, string text)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        if (BoardLayout.TryGetTile(tileIndex, out FxRect tile))
        {
            // Start slightly above the tile center so the label clears the letter as it rises, but stays on the board:
            // above it, a word that ends in the top row would lose its score off the top of the screen.
            FxPoint center = tile.Center;
            Post(new ScorePoppedCommand(new FxPoint(center.X, center.Y - (tile.Height * ScoreLiftFraction)), text, UnitSize, BoardLayout.Top));
        }
    }

    /// <inheritdoc/>
    public void AchievementSparkle(FxPoint position) => Post(new AchievementSparkleCommand(position, UnitSize));

    /// <inheritdoc/>
    public void HintPulse(int tileIndex)
    {
        if (BoardLayout.TryGetTile(tileIndex, out FxRect tile))
        {
            HintPulse(tile);
        }
    }

    /// <inheritdoc/>
    public void HintPulse(FxRect tile) => Post(new HintPulseCommand(tile));

    /// <inheritdoc/>
    public void HintTrail(IReadOnlyList<int> tileIndices) => HintTrail(ResolveCenters(tileIndices));

    /// <inheritdoc/>
    public void HintTrail(IReadOnlyList<FxPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count > 0)
        {
            Post(new HintTrailCommand([.. points], UnitSize));
        }
    }

    /// <inheritdoc/>
    public void TilesRevealed(IReadOnlyList<int> tileIndices) => TilesRevealed(ResolveTiles(tileIndices));

    /// <inheritdoc/>
    public void TilesRevealed(IReadOnlyList<FxRect> tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        if (tiles.Count > 0)
        {
            Post(new TilesRevealedCommand([.. tiles]));
        }
    }

    /// <inheritdoc/>
    public void SpritePlayed(string sheet, int tileIndex, string? segment = null)
    {
        if (BoardLayout.TryGetTile(tileIndex, out FxRect tile))
        {
            SpritePlayed(sheet, tile, segment);
        }
    }

    /// <inheritdoc/>
    public void SpritePlayed(string sheet, FxRect tile, string? segment = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(sheet);
        Post(new SpritePlayedCommand(sheet, tile, segment));
    }

    /// <inheritdoc/>
    public void SpriteSwept(string sheet, FxRect start, FxRect finish)
    {
        ArgumentException.ThrowIfNullOrEmpty(sheet);
        Post(new SpritePlayedCommand(sheet, start, null) { SweptTo = finish });
    }

    /// <inheritdoc/>
    public void CoinsFlown(int tileIndex, FxPoint target, int coins)
    {
        if (BoardLayout.TryGetTile(tileIndex, out FxRect tile))
        {
            CoinsFlown(tile, target, coins);
        }
    }

    /// <inheritdoc/>
    public void CoinsFlown(FxRect from, FxPoint target, int coins)
    {
        if (coins > 0)
        {
            Post(new CoinsFlownCommand(from, target, coins));
        }
    }

    /// <inheritdoc/>
    public void PresetPlayed(string presetId, FxRect target)
    {
        ArgumentException.ThrowIfNullOrEmpty(presetId);
        if (!target.IsEmpty)
        {
            Post(new PresetPlayedCommand(presetId, target));
        }
    }

    /// <inheritdoc/>
    public void SetAmbient(string? presetId, FxRect area) => Post(new SetAmbientCommand(presetId, area));

    /// <inheritdoc/>
    public void SetQuality(FxQualityMode mode)
    {
        QualityMode = mode;
        Post(new SetQualityCommand(mode));
    }

    /// <inheritdoc/>
    public void SetReducedMotion(bool enabled)
    {
        ReducedMotion = enabled;
        Post(new SetReducedMotionCommand(enabled));
    }

    /// <inheritdoc/>
    public void SetTrailColors(Engine.FxTrailColors? colors)
    {
        TrailColors = colors;
        Post(new SetTrailColorsCommand(colors));
    }

    /// <inheritdoc/>
    public void Warmup() => Post(WarmupCommand.Instance);

    /// <inheritdoc/>
    public void ClearEffects() => Post(ClearEffectsCommand.Instance);

    private ImmutableArray<FxPoint> ResolveCenters(IReadOnlyList<int> tileIndices)
    {
        ArgumentNullException.ThrowIfNull(tileIndices);
        ImmutableArray<FxPoint>.Builder points = ImmutableArray.CreateBuilder<FxPoint>(tileIndices.Count);
        for (int i = 0; i < tileIndices.Count; i++)
        {
            if (BoardLayout.TryGetTile(tileIndices[i], out FxRect tile))
            {
                points.Add(tile.Center);
            }
        }

        return points.DrainToImmutable();
    }

    private FxRect[] ResolveTiles(IReadOnlyList<int> tileIndices)
    {
        ArgumentNullException.ThrowIfNull(tileIndices);
        var tiles = new List<FxRect>(tileIndices.Count);
        for (int i = 0; i < tileIndices.Count; i++)
        {
            if (BoardLayout.TryGetTile(tileIndices[i], out FxRect tile))
            {
                tiles.Add(tile);
            }
        }

        return [.. tiles];
    }

    private void Post(FxCommand command) => _sink?.Post(command);
}
