// <copyright file="MathExpression.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Numeracy;

/// <summary>Evaluates traced integer expressions, using multiplication and division before addition and subtraction.</summary>
public static class MathExpression
{
    /// <summary>Checks whether an otherwise true equation would be false when evaluated strictly left to right.</summary>
    /// <param name="equation">A scored equation.</param>
    /// <returns>Whether operator precedence was necessary.</returns>
    public static bool RequiresPrecedence(string equation)
    {
        ArgumentNullException.ThrowIfNull(equation);
        int split = equation.IndexOf('=', StringComparison.Ordinal);
        if (equation.Length > MathBoardSolver.PathLimit || split < 1 || !TryEvaluate(equation.AsSpan(0, split), MathDifficulty.Hard, out int left)
            || !TryEvaluate(equation.AsSpan(split + 1), MathDifficulty.Hard, out int right) || left != right)
        {
            return false;
        }

        return Sequential(equation.AsSpan(0, split)) != Sequential(equation.AsSpan(split + 1));
    }

    /// <summary>Checks a complete expression. Division must be exact and multi-digit numbers cannot start with zero.</summary>
    /// <param name="text">The tiles in trace order.</param>
    /// <param name="difficulty">The number of digits permitted in each number.</param>
    /// <param name="value">The resulting integer.</param>
    /// <returns>Whether the trace is a valid expression.</returns>
    public static bool TryEvaluate(ReadOnlySpan<char> text, MathDifficulty difficulty, out int value)
    {
        value = 0;
        int digits = (int)difficulty + 1;
        long sum = 0;
        long term = 0;
        int pos = 0;
        char operation = '+';
        while (pos < text.Length)
        {
            int start = pos;
            int number = 0;
            while (pos < text.Length && char.IsAsciiDigit(text[pos]))
            {
                if (pos - start >= digits || (pos > start && text[start] == '0'))
                {
                    return false;
                }

                number = (number * 10) + text[pos++] - '0';
            }

            if (start == pos)
            {
                return false;
            }

            switch (operation)
            {
                case '+':
                case '−':
                    sum += term;
                    term = operation == '+' ? number : -number;
                    break;
                case '×':
                    term *= number;
                    break;
                case '÷' when number != 0 && term % number == 0:
                    term /= number;
                    break;
                default:
                    return false;
            }

            if (Math.Abs(term) > int.MaxValue || Math.Abs(sum) > int.MaxValue)
            {
                return false;
            }

            if (pos == text.Length)
            {
                if (sum + term is > int.MaxValue or < int.MinValue)
                {
                    return false;
                }

                value = (int)(sum + term);
                return true;
            }

            operation = text[pos++];
        }

        return false;
    }

    private static decimal? Sequential(ReadOnlySpan<char> expression)
    {
        decimal value = 0;
        char op = '+';
        int index = 0;
        while (index < expression.Length)
        {
            int number = 0;
            while (index < expression.Length && char.IsAsciiDigit(expression[index]))
            {
                number = (number * 10) + expression[index++] - '0';
            }

            // Called only for complete, already scored equations of at most seven tiles.
            if (op == '÷' && number == 0)
            {
                return null;
            }

            value = op switch { '+' => value + number, '−' => value - number, '×' => value * number, _ => value / number };
            if (index < expression.Length)
            {
                op = expression[index++];
            }
        }

        return value;
    }
}
