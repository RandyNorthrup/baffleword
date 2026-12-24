// <copyright file="IFxCommandSink.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// Receives immutable effect commands, for example the effects layer that forwards them to the render thread.
/// </summary>
public interface IFxCommandSink
{
    /// <summary>
    /// Posts one command. Implementations must not mutate it; commands are shared across threads.
    /// </summary>
    /// <param name="command">The command to post.</param>
    void Post(FxCommand command);
}
