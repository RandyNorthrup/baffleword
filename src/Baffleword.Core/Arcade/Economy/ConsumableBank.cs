// <copyright file="ConsumableBank.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The consumables the player keeps between runs, by id, each up to a stack cap. A full stack
/// takes no more, and taking from an empty one takes nothing.
/// </summary>
public sealed class ConsumableBank
{
    private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsumableBank"/> class.
    /// </summary>
    /// <param name="stackCap">The most of one consumable the bank holds.</param>
    /// <param name="counts">The counts held, by consumable id; any above the cap are held at the cap.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="stackCap"/> is below 1, or a count is negative.</exception>
    public ConsumableBank(int stackCap, IEnumerable<KeyValuePair<string, int>>? counts = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stackCap, 1);
        StackCap = stackCap;
        foreach ((string id, int count) in counts ?? [])
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            if (count > 0)
            {
                _counts[id] = Math.Min(count, stackCap);
            }
        }
    }

    /// <summary>Gets the most of one consumable the bank holds.</summary>
    public int StackCap { get; }

    /// <summary>Gets the counts held, by consumable id; consumables the bank has none of are left out.</summary>
    public IReadOnlyDictionary<string, int> Counts => _counts;

    /// <summary>Gets how many consumables the bank holds in all.</summary>
    public int Total => _counts.Values.Sum();

    /// <summary>
    /// Gets how many of a consumable the bank holds.
    /// </summary>
    /// <param name="id">The consumable's id.</param>
    /// <returns>The count; 0 when it holds none.</returns>
    public int CountOf(string id) => _counts.TryGetValue(id, out int count) ? count : 0;

    /// <summary>
    /// Gets a value indicating whether a consumable's stack is full.
    /// </summary>
    /// <param name="id">The consumable's id.</param>
    /// <returns><see langword="true"/> when it holds <see cref="StackCap"/>.</returns>
    public bool IsFull(string id) => CountOf(id) >= StackCap;

    /// <summary>
    /// Adds one of a consumable unless its stack is full.
    /// </summary>
    /// <param name="id">The consumable's id.</param>
    /// <returns><see langword="true"/> when it was added.</returns>
    public bool TryAdd(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (IsFull(id))
        {
            return false;
        }

        _counts[id] = CountOf(id) + 1;
        return true;
    }

    /// <summary>
    /// Takes one of a consumable when the bank holds any.
    /// </summary>
    /// <param name="id">The consumable's id.</param>
    /// <returns><see langword="true"/> when one was taken.</returns>
    public bool TryTake(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        int count = CountOf(id);
        if (count == 0)
        {
            return false;
        }

        if (count == 1)
        {
            _counts.Remove(id);
        }
        else
        {
            _counts[id] = count - 1;
        }

        return true;
    }
}
