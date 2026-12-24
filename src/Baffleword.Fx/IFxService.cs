// <copyright file="IFxService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// Semantic effect events raised by view models and views. Implementations translate them into immutable
/// <see cref="FxCommand"/> messages for the render thread; none of them block or touch rendering state.
/// Call from the UI thread.
/// </summary>
public interface IFxService
{
    /// <summary>
    /// Publishes where each board tile is in effects-layer coordinates, so events can be raised by tile index.
    /// </summary>
    /// <param name="layout">The board layout.</param>
    void SetBoardLayout(FxBoardLayout layout);

    /// <summary>
    /// A tile joined the selection.
    /// </summary>
    /// <param name="tileIndex">The row-major tile index; unknown indices are ignored.</param>
    void TileSelected(int tileIndex);

    /// <summary>
    /// A tile joined the selection.
    /// </summary>
    /// <param name="tile">The tile rectangle in effects-layer coordinates.</param>
    void TileSelected(FxRect tile);

    /// <summary>
    /// The selection path changed. An empty list fades the trail out.
    /// </summary>
    /// <param name="tileIndices">The selected tiles in order; unknown indices are skipped.</param>
    void PathUpdated(IReadOnlyList<int> tileIndices);

    /// <summary>
    /// The selection path changed. An empty list fades the trail out.
    /// </summary>
    /// <param name="points">The path points in effects-layer coordinates.</param>
    void PathUpdated(IReadOnlyList<FxPoint> points);

    /// <summary>
    /// A submitted word was accepted.
    /// </summary>
    /// <param name="tileIndices">The word's tiles in order; unknown indices are skipped.</param>
    /// <param name="wordLength">The number of letters.</param>
    /// <param name="score">The points awarded.</param>
    void WordAccepted(IReadOnlyList<int> tileIndices, int wordLength, int score);

    /// <summary>
    /// A submitted word was accepted.
    /// </summary>
    /// <param name="tiles">The word's tile rectangles in order.</param>
    /// <param name="wordLength">The number of letters.</param>
    /// <param name="score">The points awarded.</param>
    void WordAccepted(IReadOnlyList<FxRect> tiles, int wordLength, int score);

    /// <summary>
    /// A submitted word was rejected.
    /// </summary>
    /// <param name="tileIndices">The word's tiles in order; unknown indices are skipped.</param>
    void WordRejected(IReadOnlyList<int> tileIndices);

    /// <summary>
    /// A submitted word was rejected.
    /// </summary>
    /// <param name="tiles">The word's tile rectangles in order.</param>
    void WordRejected(IReadOnlyList<FxRect> tiles);

    /// <summary>
    /// A floating score label pops at a point.
    /// </summary>
    /// <param name="position">The label center in effects-layer coordinates.</param>
    /// <param name="text">The label text, for example "+120".</param>
    void ScorePopped(FxPoint position, string text);

    /// <summary>
    /// A floating score label pops above a tile.
    /// </summary>
    /// <param name="tileIndex">The row-major tile index; unknown indices are ignored.</param>
    /// <param name="text">The label text, for example "+120".</param>
    void ScorePopped(int tileIndex, string text);

    /// <summary>
    /// A gold sparkle burst at a point.
    /// </summary>
    /// <param name="position">The burst center in effects-layer coordinates.</param>
    void AchievementSparkle(FxPoint position);

    /// <summary>
    /// A hint points at a tile: a glow pulse with the select pop.
    /// </summary>
    /// <param name="tileIndex">The row-major tile index; unknown indices are ignored.</param>
    void HintPulse(int tileIndex);

    /// <summary>
    /// A hint points at a tile: a glow pulse with the select pop.
    /// </summary>
    /// <param name="tile">The tile rectangle in effects-layer coordinates.</param>
    void HintPulse(FxRect tile);

    /// <summary>
    /// A hint reveals a word's path as a ghost trail that draws itself, holds and fades. The selection trail is left
    /// alone, and nothing is selected or submitted.
    /// </summary>
    /// <param name="tileIndices">The path's tiles in order; unknown indices are skipped.</param>
    void HintTrail(IReadOnlyList<int> tileIndices);

    /// <summary>
    /// A hint reveals a word's path as a ghost trail that draws itself, holds and fades.
    /// </summary>
    /// <param name="points">The path points in effects-layer coordinates.</param>
    void HintTrail(IReadOnlyList<FxPoint> points);

    /// <summary>
    /// A found word revealed letters of a Cipher round: the tiles that show them pop one after another as their symbols
    /// turn into letters. Under reduced motion the pop keeps still and fewer sparkles show.
    /// </summary>
    /// <param name="tileIndices">The revealed tiles, in reveal order; unknown indices are skipped.</param>
    void TilesRevealed(IReadOnlyList<int> tileIndices);

    /// <summary>
    /// A found word revealed letters of a Cipher round.
    /// </summary>
    /// <param name="tiles">The revealed tiles' rectangles, in reveal order.</param>
    void TilesRevealed(IReadOnlyList<FxRect> tiles);

    /// <summary>
    /// A sprite sheet plays once over a tile, drawn above the tiles by the layer that shows sprites (a used Gold tile's
    /// burst, a wildcard's reveal). Under reduced motion it crossfades from its first frame to its last instead.
    /// </summary>
    /// <param name="sheet">
    /// The sheet's name in the sprite library; an unknown sheet, a still sheet (an icon atlas) and a tile skin drawn
    /// under a letter (<c>gold_shimmer</c>) play nothing.
    /// </param>
    /// <param name="tileIndex">The row-major tile index; unknown indices are ignored.</param>
    /// <param name="segment">A named segment of the sheet to play, or <see langword="null"/> for every frame.</param>
    void SpritePlayed(string sheet, int tileIndex, string? segment = null);

    /// <summary>
    /// A sprite sheet plays once over a tile.
    /// </summary>
    /// <param name="sheet">
    /// The sheet's name in the sprite library; an unknown sheet, a still sheet and a tile skin drawn under a letter play
    /// nothing.
    /// </param>
    /// <param name="tile">The tile rectangle in effects-layer coordinates.</param>
    /// <param name="segment">A named segment of the sheet to play, or <see langword="null"/> for every frame.</param>
    void SpritePlayed(string sheet, FxRect tile, string? segment = null);

    /// <summary>
    /// A sprite sheet plays once while its art moves evenly from one rectangle to another (a sweep across the board: the
    /// Torch's flame wall, the Shears' snip). Under reduced motion it plays where it ends, without moving.
    /// </summary>
    /// <param name="sheet">The sheet's name in the sprite library.</param>
    /// <param name="start">Where the art starts, in effects-layer coordinates.</param>
    /// <param name="finish">Where it ends.</param>
    void SpriteSwept(string sheet, FxRect start, FxRect finish);

    /// <summary>
    /// Coins are collected from a tile and fly to a point, one after another, with sparkles where they leave and land.
    /// Under reduced motion the coin's pop crossfades on the tile and no coin flies.
    /// </summary>
    /// <param name="tileIndex">The row-major tile index the coins come from; unknown indices are ignored.</param>
    /// <param name="target">The point they fly to (the HUD's coin counter), in effects-layer coordinates.</param>
    /// <param name="coins">How many coins; at most a few are drawn flying.</param>
    void CoinsFlown(int tileIndex, FxPoint target, int coins);

    /// <summary>
    /// Coins are collected from a tile and fly to a point.
    /// </summary>
    /// <param name="from">The tile rectangle the coins come from, in effects-layer coordinates.</param>
    /// <param name="target">The point they fly to, in effects-layer coordinates.</param>
    /// <param name="coins">How many coins; at most a few are drawn flying.</param>
    void CoinsFlown(FxRect from, FxPoint target, int coins);

    /// <summary>
    /// Plays a registered preset on a tile: a bomb's blast (its sparks, shake and hit-stop).
    /// </summary>
    /// <param name="presetId">The preset's id.</param>
    /// <param name="target">The tile rectangle, in effects-layer coordinates.</param>
    void PresetPlayed(string presetId, FxRect target);

    /// <summary>
    /// Starts a steady ambience over an area, such as a weather's rain or snow, or stops it.
    /// </summary>
    /// <param name="presetId">The ambient preset's id; <see langword="null"/> stops the ambience.</param>
    /// <param name="area">The area it falls over, in effects-layer coordinates.</param>
    void SetAmbient(string? presetId, FxRect area);

    /// <summary>
    /// Sets the effects-quality preference.
    /// </summary>
    /// <param name="mode">The preference; <see cref="FxQualityMode.Auto"/> follows GPU availability.</param>
    void SetQuality(FxQualityMode mode);

    /// <summary>
    /// Turns reduced motion on or off, independently of the quality preference.
    /// </summary>
    /// <param name="enabled">Whether reduced motion is on.</param>
    void SetReducedMotion(bool enabled);

    /// <summary>
    /// Sets the colors the word trail is drawn in: the showing look's, or the trail preset's own. A preference, kept
    /// for layers that join later.
    /// </summary>
    /// <param name="colors">The look's trail colors, or <see langword="null"/> for the preset's.</param>
    void SetTrailColors(Engine.FxTrailColors? colors);

    /// <summary>
    /// Asks for a warm-up pass so the first use of each effect does not stall. Call at mode start.
    /// </summary>
    void Warmup();

    /// <summary>
    /// Stops every running effect, for example on pause or round end.
    /// </summary>
    void ClearEffects();
}
