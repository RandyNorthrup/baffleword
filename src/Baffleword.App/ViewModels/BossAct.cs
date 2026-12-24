// <copyright file="BossAct.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Baffleword.Fx.Engine;

/// <summary>
/// What the boss stage plays: a sheet and its clip, numbered so the same act asked for again plays again.
/// </summary>
/// <param name="Kind">What it is.</param>
/// <param name="Sheet">The sheet.</param>
/// <param name="Clip">The clip.</param>
/// <param name="Number">Its number, counting every act the stage asked for.</param>
/// <param name="StartFrame">The frame it starts on, counted from 0 (a hurt restarting starts on its second).</param>
public sealed record BossAct(BossActKind Kind, string Sheet, SpriteClip Clip, int Number, int StartFrame);
