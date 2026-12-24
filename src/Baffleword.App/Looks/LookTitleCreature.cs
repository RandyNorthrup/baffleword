// <copyright file="LookTitleCreature.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// One of the game's creatures resting on the title table.
/// </summary>
/// <param name="Name">The creature's name, for example <c>sloth</c>.</param>
/// <param name="Pin">The frame edges it follows when the screen crops them.</param>
/// <param name="Item">The sprite and where it stands.</param>
/// <param name="Letter">The live letter on a tile it holds, or <see langword="null"/>.</param>
public sealed record LookTitleCreature(string Name, TitleEdges Pin, LookTitleItem Item, LookTitleLetter? Letter);
