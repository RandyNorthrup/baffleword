// <copyright file="LookTitleSpot.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// A place on the title table that belongs to one Arcade world: it holds the world's easter-egg prop once the player
/// has reached the world, and an everyday stand-in before.
/// </summary>
/// <param name="WorldId">The world, in look-id form (for example <c>glacier-peaks</c>).</param>
/// <param name="Pin">The frame edges the spot follows when the screen crops them; prop and stand-in move together.</param>
/// <param name="Motion">How the prop moves when clicked.</param>
/// <param name="Effect">The effects preset the prop plays when clicked.</param>
/// <param name="Prop">The world's prop.</param>
/// <param name="StandIn">The everyday object that holds the spot until the world is reached.</param>
public sealed record LookTitleSpot(string WorldId, TitleEdges Pin, TitleMotion Motion, string Effect, LookTitleItem Prop, LookTitleItem StandIn);
