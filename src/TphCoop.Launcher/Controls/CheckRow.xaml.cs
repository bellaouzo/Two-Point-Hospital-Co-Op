using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Controls;

/// <summary>One thing that was checked, with a mark in front.</summary>
internal partial class CheckRow : UserControl
{
    public CheckRow() => InitializeComponent();

    public CheckRow(CheckLine line)
        : this() => Show(line);

    public void Show(CheckLine line)
    {
        var (icon, back, word) = line.Status switch
        {
            CheckStatus.Good => ("IconWhite.check", "Go", "All right"),
            CheckStatus.Attention => ("Icon.warning", "Warn", "Needs attention"),
            _ => ("IconWhite.close", "Danger", "Problem"),
        };
        Icon.Source = Art.Find(icon);
        Badge.Background = (Brush)FindResource(back);
        TitleText.Text = line.Title;
        DetailText.Text = line.Detail;

        // The mark is a picture, so a screen reader needs it in words.
        AutomationProperties.SetName(TitleText, $"{word}: {line.Title}");
    }
}
