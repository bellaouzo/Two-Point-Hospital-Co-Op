using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TphCoop.Launcher.Controls;

/// <summary>One of the two large buttons on the Play page.</summary>
internal sealed class Choice : Button
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(Choice));
    public static readonly DependencyProperty DetailProperty = DependencyProperty.Register(nameof(Detail), typeof(string), typeof(Choice));
    public static readonly DependencyProperty PortraitProperty = DependencyProperty.Register(nameof(Portrait), typeof(ImageSource), typeof(Choice));
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(ImageSource), typeof(Choice));
    public static readonly DependencyProperty LipProperty = DependencyProperty.Register(nameof(Lip), typeof(Brush), typeof(Choice));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Detail
    {
        get => (string)GetValue(DetailProperty);
        set => SetValue(DetailProperty, value);
    }

    public ImageSource Portrait
    {
        get => (ImageSource)GetValue(PortraitProperty);
        set => SetValue(PortraitProperty, value);
    }

    public ImageSource Icon
    {
        get => (ImageSource)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <summary>The darker colour along the bottom.</summary>
    public Brush Lip
    {
        get => (Brush)GetValue(LipProperty);
        set => SetValue(LipProperty, value);
    }
}
