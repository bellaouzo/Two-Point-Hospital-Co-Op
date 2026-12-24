using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TphCoop.Launcher.Controls;

internal enum NoticeKind
{
    Info,
    Warning,
    Problem,
    Done,
}

/// <summary>A short message in a coloured box.</summary>
internal partial class Notice : UserControl
{
    private NoticeKind _kind;

    public Notice() => InitializeComponent();

    public NoticeKind Kind
    {
        get => _kind;
        set
        {
            _kind = value;
            var (icon, back) = value switch
            {
                NoticeKind.Warning => ("Icon.warning", "WarnSoft"),
                NoticeKind.Problem => ("Icon.warning", "DangerSoft"),
                NoticeKind.Done => ("Icon.check", "OkSoft"),
                _ => ("Icon.info", "Mist"),
            };
            Icon.Source = Art.Find(icon);
            Back.Background = (Brush)FindResource(back);
        }
    }

    /// <summary>Without a message the notice is not there at all.</summary>
    public string? Message
    {
        get => MessageText.Text;
        set
        {
            MessageText.Text = value ?? "";
            Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
            Announcer.Announce(MessageText);
        }
    }
}
