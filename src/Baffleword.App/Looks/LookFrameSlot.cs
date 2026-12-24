// <copyright file="LookFrameSlot.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// The 9-slice frames every look provides. Screens draw their panels, buttons, HUD, board tray and tiles from these,
/// so a look re-skins the whole experience without changing a layout.
/// </summary>
public enum LookFrameSlot
{
    /// <summary>A felt panel (light text).</summary>
    Panel,

    /// <summary>A parchment card (dark text): content, dialogs, toasts and the HUD bar.</summary>
    Card,

    /// <summary>A ruled ledger for lists, such as the found words.</summary>
    ListPanel,

    /// <summary>The header plaque behind a screen title.</summary>
    Plaque,

    /// <summary>A secondary button, an unselected tab or chip.</summary>
    Button,

    /// <summary>The primary button, a selected tab or chip.</summary>
    ButtonPrimary,

    /// <summary>A button that quits or gives something up.</summary>
    ButtonDanger,

    /// <summary>A round icon button, such as Pause.</summary>
    IconButton,

    /// <summary>The timer bar's track.</summary>
    TimerBar,

    /// <summary>The timer bar's fill.</summary>
    TimerFill,

    /// <summary>The timer bar's fill in the last seconds.</summary>
    TimerFillWarning,

    /// <summary>The board tray's frame.</summary>
    Tray,

    /// <summary>The felt (or tray floor) inside the board tray, beneath the tiles.</summary>
    TrayInner,

    /// <summary>A tile face.</summary>
    TileNormal,

    /// <summary>A tile face lit by a hint.</summary>
    TileLit,

    /// <summary>A tile face on the traced path.</summary>
    TileSelected,
}
