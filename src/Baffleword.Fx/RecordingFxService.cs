// <copyright file="RecordingFxService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// A test double that behaves exactly like <see cref="FxService"/> (same index resolution and command shapes) but
/// records the commands instead of rendering them. View-model tests assert on <see cref="Commands"/>, and can replay
/// them into an offscreen <c>FxEngine</c> to check what would be drawn.
/// </summary>
public sealed class RecordingFxService : IFxService
{
    private readonly FxService _inner = new();
    private readonly Recorder _recorder = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="RecordingFxService"/> class.
    /// </summary>
    public RecordingFxService()
    {
        _inner.Attach(_recorder);
        _recorder.Commands.Clear();
    }

    /// <summary>Gets the commands posted so far, oldest first.</summary>
    public IReadOnlyList<FxCommand> Commands => _recorder.Commands;

    /// <summary>Gets the current board layout.</summary>
    public FxBoardLayout BoardLayout => _inner.BoardLayout;

    /// <summary>Gets the current quality preference.</summary>
    public FxQualityMode QualityMode => _inner.QualityMode;

    /// <summary>Gets a value indicating whether reduced motion is on.</summary>
    public bool ReducedMotion => _inner.ReducedMotion;

    /// <summary>Gets the colors the word trail is drawn in, or <see langword="null"/> for its preset's.</summary>
    public Engine.FxTrailColors? TrailColors => _inner.TrailColors;

    /// <summary>
    /// Returns the recorded commands of one type, oldest first.
    /// </summary>
    /// <typeparam name="TCommand">The command type.</typeparam>
    /// <returns>The matching commands.</returns>
    public IReadOnlyList<TCommand> CommandsOf<TCommand>()
        where TCommand : FxCommand => [.. _recorder.Commands.OfType<TCommand>()];

    /// <summary>
    /// Forgets the recorded commands.
    /// </summary>
    public void Clear() => _recorder.Commands.Clear();

    /// <inheritdoc/>
    public void SetBoardLayout(FxBoardLayout layout) => _inner.SetBoardLayout(layout);

    /// <inheritdoc/>
    public void TileSelected(int tileIndex) => _inner.TileSelected(tileIndex);

    /// <inheritdoc/>
    public void TileSelected(FxRect tile) => _inner.TileSelected(tile);

    /// <inheritdoc/>
    public void PathUpdated(IReadOnlyList<int> tileIndices) => _inner.PathUpdated(tileIndices);

    /// <inheritdoc/>
    public void PathUpdated(IReadOnlyList<FxPoint> points) => _inner.PathUpdated(points);

    /// <inheritdoc/>
    public void WordAccepted(IReadOnlyList<int> tileIndices, int wordLength, int score) =>
        _inner.WordAccepted(tileIndices, wordLength, score);

    /// <inheritdoc/>
    public void WordAccepted(IReadOnlyList<FxRect> tiles, int wordLength, int score) =>
        _inner.WordAccepted(tiles, wordLength, score);

    /// <inheritdoc/>
    public void WordRejected(IReadOnlyList<int> tileIndices) => _inner.WordRejected(tileIndices);

    /// <inheritdoc/>
    public void WordRejected(IReadOnlyList<FxRect> tiles) => _inner.WordRejected(tiles);

    /// <inheritdoc/>
    public void ScorePopped(FxPoint position, string text) => _inner.ScorePopped(position, text);

    /// <inheritdoc/>
    public void ScorePopped(int tileIndex, string text) => _inner.ScorePopped(tileIndex, text);

    /// <inheritdoc/>
    public void AchievementSparkle(FxPoint position) => _inner.AchievementSparkle(position);

    /// <inheritdoc/>
    public void HintPulse(int tileIndex) => _inner.HintPulse(tileIndex);

    /// <inheritdoc/>
    public void HintPulse(FxRect tile) => _inner.HintPulse(tile);

    /// <inheritdoc/>
    public void HintTrail(IReadOnlyList<int> tileIndices) => _inner.HintTrail(tileIndices);

    /// <inheritdoc/>
    public void HintTrail(IReadOnlyList<FxPoint> points) => _inner.HintTrail(points);

    /// <inheritdoc/>
    public void TilesRevealed(IReadOnlyList<int> tileIndices) => _inner.TilesRevealed(tileIndices);

    /// <inheritdoc/>
    public void TilesRevealed(IReadOnlyList<FxRect> tiles) => _inner.TilesRevealed(tiles);

    /// <inheritdoc/>
    public void SpritePlayed(string sheet, int tileIndex, string? segment = null) => _inner.SpritePlayed(sheet, tileIndex, segment);

    /// <inheritdoc/>
    public void SpritePlayed(string sheet, FxRect tile, string? segment = null) => _inner.SpritePlayed(sheet, tile, segment);

    /// <inheritdoc/>
    public void SpriteSwept(string sheet, FxRect start, FxRect finish) => _inner.SpriteSwept(sheet, start, finish);

    /// <inheritdoc/>
    public void CoinsFlown(int tileIndex, FxPoint target, int coins) => _inner.CoinsFlown(tileIndex, target, coins);

    /// <inheritdoc/>
    public void CoinsFlown(FxRect from, FxPoint target, int coins) => _inner.CoinsFlown(from, target, coins);

    /// <inheritdoc/>
    public void PresetPlayed(string presetId, FxRect target) => _inner.PresetPlayed(presetId, target);

    /// <inheritdoc/>
    public void SetAmbient(string? presetId, FxRect area) => _inner.SetAmbient(presetId, area);

    /// <inheritdoc/>
    public void SetQuality(FxQualityMode mode) => _inner.SetQuality(mode);

    /// <inheritdoc/>
    public void SetReducedMotion(bool enabled) => _inner.SetReducedMotion(enabled);

    /// <inheritdoc/>
    public void SetTrailColors(Engine.FxTrailColors? colors) => _inner.SetTrailColors(colors);

    /// <inheritdoc/>
    public void Warmup() => _inner.Warmup();

    /// <inheritdoc/>
    public void ClearEffects() => _inner.ClearEffects();

    private sealed class Recorder : IFxCommandSink
    {
        public List<FxCommand> Commands { get; } = [];

        public void Post(FxCommand command) => Commands.Add(command);
    }
}
