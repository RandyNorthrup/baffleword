// <copyright file="IntroCardView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Baffleword.App.Controls;
using Baffleword.App.ViewModels;

/// <summary>
/// The intro card over the Arcade board (<see cref="IntroCardViewModel"/>). Its button takes the focus as it opens, so
/// Enter closes it; Escape closes it from wherever the focus is, through the game screen's Escape.
/// </summary>
public sealed partial class IntroCardView : UserControl
{
    /// <summary>Defines the <see cref="IsReducedMotion"/> property.</summary>
    public static readonly StyledProperty<bool> IsReducedMotionProperty =
        AvaloniaProperty.Register<IntroCardView, bool>(nameof(IsReducedMotion));

    /// <summary>How long each step of a demo shows (a Spinner's turn, a Fading tile's fade, a board turn).</summary>
    public static readonly TimeSpan DemoStep = TimeSpan.FromSeconds(1.2);

    private static readonly string[] _spinnerLetters = ["A", "B", "C", "D"];
    private static readonly string[] _boardLetters = ["W", "O", "R", "D"];

    private readonly DispatcherTimer _demoTimer;
    private int _demoStep;

    /// <summary>
    /// Initializes a new instance of the <see cref="IntroCardView"/> class.
    /// </summary>
    public IntroCardView()
    {
        InitializeComponent();
        _demoTimer = new DispatcherTimer { Interval = DemoStep };
        _demoTimer.Tick += (_, _) => StepDemo();
    }

    /// <summary>Gets or sets a value indicating whether reduced motion is on (the preview holds still).</summary>
    public bool IsReducedMotion
    {
        get => GetValue(IsReducedMotionProperty);
        set => SetValue(IsReducedMotionProperty, value);
    }

    /// <summary>Gets the step the card's demo shows, for tests.</summary>
    internal int DemoStepShown => _demoStep;

    /// <summary>Moves the card's demo one step on, as its timer does.</summary>
    internal void StepDemo()
    {
        _demoStep++;
        ShowDemo();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _demoTimer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if ((change.Property == DataContextProperty || change.Property == IsVisibleProperty) && IsVisible && DataContext is IntroCardViewModel)
        {
            CloseButton.Focus(NavigationMethod.Tab);
        }

        if (change.Property == DataContextProperty || change.Property == IsVisibleProperty || change.Property == IsReducedMotionProperty)
        {
            _demoStep = 0;
            ShowDemo();
            bool runs = IsVisible && !IsReducedMotion && DataContext is IntroCardViewModel { Demo: not null };
            if (runs)
            {
                _demoTimer.Start();
            }
            else
            {
                _demoTimer.Stop();
            }
        }
    }

    // A demo's step: a Spinner's letter turns through its die with its ring; a Fading tile's letter fades to "?" and
    // back; a 2x2 board turns a quarter turn. Under reduced motion each holds its telling frame: the ring, the "?", the
    // board.
    private void ShowDemo()
    {
        string? demo = (DataContext as IntroCardViewModel)?.Demo;
        DemoRing.IsVisible = demo == "spinner";
        DemoBoard.IsVisible = demo == "board-turn";
        switch (demo)
        {
            case "spinner":
                TileLetter.Text = _spinnerLetters[_demoStep % _spinnerLetters.Length];
                break;
            case "fading":
                TileLetter.Text = IsReducedMotion || _demoStep % 2 == 1 ? "?" : "E";
                break;
            case "board-turn":
                ShowBoard(_demoStep % 4);
                break;
            default:
                TileLetter.Text = "A";
                break;
        }
    }

    // The 2x2 board turned a number of quarter turns clockwise: the letter on (row, column) goes to (column, 1 - row).
    private void ShowBoard(int turns)
    {
        string[] squares = [.. _boardLetters];
        for (int turn = 0; turn < turns; turn++)
        {
            squares = [squares[2], squares[0], squares[3], squares[1]];
        }

        DemoBoard.Children.Clear();
        foreach (string letter in squares)
        {
            DemoBoard.Children.Add(new Panel
            {
                Margin = new Thickness(3),
                Children =
                {
                    new NineSliceFrame { Classes = { "tile" } },
                    new TileGlyph
                    {
                        Classes = { "tile-letter" },
                        Text = letter,
                        FontSize = 34,
                        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    },
                },
            });
        }
    }
}
