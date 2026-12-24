using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace TphCoop.Launcher.Controls;

/// <summary>Puts children below each other, or next to each other with equal widths, with the same gap between all of them.</summary>
internal sealed class Stack : Panel
{
    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap), typeof(double), typeof(Stack), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty IsRowProperty = DependencyProperty.Register(
        nameof(IsRow), typeof(bool), typeof(Stack), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double Gap
    {
        get => (double)GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    public bool IsRow
    {
        get => (bool)GetValue(IsRowProperty);
        set => SetValue(IsRowProperty, value);
    }

    // Hidden children take no gap.
    private UIElement[] Shown => InternalChildren.Cast<UIElement>().Where(child => child.Visibility != Visibility.Collapsed).ToArray();

    protected override Size MeasureOverride(Size availableSize)
    {
        var children = Shown;
        var gaps = Gap * Math.Max(0, children.Length - 1);
        if (IsRow)
        {
            var width = double.IsInfinity(availableSize.Width) ? availableSize.Width : Math.Max(0, availableSize.Width - gaps) / Math.Max(1, children.Length);
            foreach (var child in children)
            {
                child.Measure(new Size(width, availableSize.Height));
            }

            return new Size(
                children.Select(child => child.DesiredSize.Width).DefaultIfEmpty().Sum() + gaps,
                children.Select(child => child.DesiredSize.Height).DefaultIfEmpty().Max());
        }

        foreach (var child in children)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        }

        return new Size(
            children.Select(child => child.DesiredSize.Width).DefaultIfEmpty().Max(),
            children.Select(child => child.DesiredSize.Height).DefaultIfEmpty().Sum() + gaps);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var children = Shown;
        var position = 0.0;
        var width = Math.Max(0, finalSize.Width - (Gap * Math.Max(0, children.Length - 1))) / Math.Max(1, children.Length);
        foreach (var child in children)
        {
            if (IsRow)
            {
                child.Arrange(new Rect(position, 0, width, finalSize.Height));
                position += width + Gap;
            }
            else
            {
                child.Arrange(new Rect(0, position, finalSize.Width, child.DesiredSize.Height));
                position += child.DesiredSize.Height + Gap;
            }
        }

        return finalSize;
    }
}
