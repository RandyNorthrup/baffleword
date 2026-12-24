// <copyright file="MathBoardCode.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Numeracy;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Baffleword.Core.Random;

/// <summary>A versioned code carrying every rule needed to reproduce a math board.</summary>
/// <param name="Mode">The math mode.</param>
/// <param name="Size">The board size.</param>
/// <param name="Difficulty">The difficulty.</param>
/// <param name="Practice">The practice rules.</param>
/// <param name="Seed">The random seed.</param>
public sealed record MathBoardCode(MathPuzzleMode Mode, int Size, MathDifficulty Difficulty, MathPractice Practice, BoardSeed Seed)
{
    private const string Modes = "SETW";
    private const string Difficulties = "EMH";
    private const string Practices = "NKDAT";

    /// <inheritdoc/>
    public override string ToString()
    {
        string payload = string.Create(CultureInfo.InvariantCulture, $"M1-{Modes[(int)Mode]}{Size}{Difficulties[(int)Difficulty]}{Practices[(int)Practice]}-{Seed.Code}");
        return $"{payload}-{Check(payload)}";
    }

    /// <summary>Parses a complete code and verifies its check character.</summary>
    /// <param name="text">The shared code.</param>
    /// <param name="code">The decoded rules and seed.</param>
    /// <returns>Whether the code is valid.</returns>
    public static bool TryParse(string? text, [NotNullWhen(true)] out MathBoardCode? code)
    {
        code = null;
        string[] parts = (text ?? string.Empty).Trim().ToUpperInvariant().Split('-');
        if (parts.Length != 4 || parts[0] != "M1" || parts[1].Length != 4 || parts[2].Length != BoardSeed.CodeLength || parts[3].Length != 1
            || parts[3][0] != Check(string.Join('-', parts, 0, 3)) || !BoardSeed.TryParse(parts[2], out BoardSeed seed))
        {
            return false;
        }

        int mode = Modes.IndexOf(parts[1][0], StringComparison.Ordinal);
        int size = parts[1][1] - '0';
        int difficulty = Difficulties.IndexOf(parts[1][2], StringComparison.Ordinal);
        int practice = Practices.IndexOf(parts[1][3], StringComparison.Ordinal);
        if (mode < 0 || size is < 4 or > 6 || difficulty < 0 || practice < 0)
        {
            return false;
        }

        if (practice != 0 && (size != 4 || difficulty != (int)MathDifficulty.Easy || mode != (practice == (int)MathPractice.TimesTables ? (int)MathPuzzleMode.MakeTheTarget : (int)MathPuzzleMode.SumHunt)))
        {
            return false;
        }

        code = new MathBoardCode((MathPuzzleMode)mode, size, (MathDifficulty)difficulty, (MathPractice)practice, seed);
        return true;
    }

    private static char Check(string payload)
    {
        int hash = 0;
        foreach (char c in payload)
        {
            hash = ((hash * 31) + c) % BoardSeed.Alphabet.Length;
        }

        return BoardSeed.Alphabet[hash];
    }
}
