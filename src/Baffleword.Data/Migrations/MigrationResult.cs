// <copyright file="MigrationResult.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

/// <summary>
/// The outcome of a <see cref="MigrationRunner.Migrate"/> call.
/// </summary>
/// <param name="StartVersion">The schema version the database reported before the run.</param>
/// <param name="EndVersion">The schema version the database reports after the run.</param>
/// <param name="AppliedVersions">The versions this run applied, in order; empty when the schema was already current.</param>
public sealed record MigrationResult(int StartVersion, int EndVersion, IReadOnlyList<int> AppliedVersions);
