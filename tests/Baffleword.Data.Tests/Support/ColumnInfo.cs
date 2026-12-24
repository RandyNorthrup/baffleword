// <copyright file="ColumnInfo.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests.Support;

/// <summary>
/// One row of <c>pragma_table_info</c>.
/// </summary>
/// <param name="Name">The column name.</param>
/// <param name="Type">The declared type.</param>
/// <param name="NotNull">Whether the column is NOT NULL.</param>
/// <param name="DefaultValue">The default value's SQL text, or <see langword="null"/> when there is none.</param>
internal sealed record ColumnInfo(string Name, string Type, bool NotNull, string? DefaultValue);
