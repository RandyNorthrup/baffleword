// <copyright file="DelegateMigration.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests.Support;

using Baffleword.Data.Migrations;
using Microsoft.Data.Sqlite;

/// <summary>
/// A test migration whose step is a delegate, used to inject partial work and failures.
/// </summary>
internal sealed class DelegateMigration : IMigration
{
    private readonly Action<SqliteConnection, SqliteTransaction> _apply;

    public DelegateMigration(int version, string description, Action<SqliteConnection, SqliteTransaction> apply)
    {
        Version = version;
        Description = description;
        _apply = apply;
    }

    public int Version { get; }

    public string Description { get; }

    public int ApplyCount { get; private set; }

    // A migration that does real schema and data work, then throws before it can finish.
    public static DelegateMigration FailingAfter(int version, params string[] partialWork)
    {
        return new DelegateMigration(version, "Injected failure", (connection, transaction) =>
        {
            foreach (string sql in partialWork)
            {
                Sql.Execute(connection, transaction, sql);
            }

            throw new InvalidOperationException("Injected failure after partial work");
        });
    }

    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        ApplyCount++;
        _apply(connection, transaction);
    }
}
