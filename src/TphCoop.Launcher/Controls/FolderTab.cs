using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TphCoop.Launcher.Controls;

/// <summary>A tab in the header, shaped like the tab of a paper folder.</summary>
internal sealed class FolderTab : TabItem
{
    public static readonly DependencyProperty IconNameProperty =
        DependencyProperty.Register(nameof(IconName), typeof(string), typeof(FolderTab));

    public static readonly DependencyProperty TabWidthProperty = DependencyProperty.Register(
        nameof(TabWidth), typeof(double), typeof(FolderTab), new PropertyMetadata(0.0, (tab, change) => ((FolderTab)tab).Width = (double)change.NewValue));

    public FolderTab() => Loaded += (_, _) => PutInOrder();

    /// <summary>The tab was used although it was already chosen. That leads back to its first page.</summary>
    public event EventHandler? ChosenAgain;

    /// <summary>The icon without "Icon." in front.</summary>
    public string IconName
    {
        get => (string)GetValue(IconNameProperty);
        set => SetValue(IconNameProperty, value);
    }

    public double TabWidth
    {
        get => (double)GetValue(TabWidthProperty);
        set => SetValue(TabWidthProperty, value);
    }

    public ImageSource DarkIcon => Art.Find($"Icon.{IconName}");

    public ImageSource LightIcon => Art.Find($"IconWhite.{IconName}");

    public double RingWidth => TabWidth - 34;

    public Geometry Shape => Geometry.Parse(string.Format(
        CultureInfo.InvariantCulture, "M0,44 L0,12 Q0,0 12,0 L{0},0 Q{1},0 {2},9 L{3},44 Z", TabWidth - 28, TabWidth - 19, TabWidth - 15, TabWidth));

    protected override void OnSelected(RoutedEventArgs e)
    {
        base.OnSelected(e);
        PutInOrder();
    }

    protected override void OnUnselected(RoutedEventArgs e)
    {
        base.OnUnselected(e);
        PutInOrder();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var wasSelected = IsSelected;
        base.OnMouseLeftButtonDown(e);
        if (wasSelected)
        {
            ChosenAgain?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (IsSelected && IsKeyboardFocused && e.Key is (Key.Enter or Key.Space))
        {
            ChosenAgain?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
    }

    /// <summary>Each tab lies over the one to its right, and the chosen one lies on top.</summary>
    private void PutInOrder()
    {
        if (Parent is TabControl tabs)
        {
            Panel.SetZIndex(this, IsSelected ? tabs.Items.Count : tabs.Items.Count - 1 - tabs.Items.IndexOf(this));
        }
    }
}
