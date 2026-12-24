using System.Windows;
using System.Windows.Controls;
using TphCoop.Launcher.Controls;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Pages;

/// <summary>Something is wrong. Says what, and what to do about it.</summary>
internal partial class TroublePage : SheetPage
{
    public TroublePage(Flow flow, Trouble trouble)
    {
        InitializeComponent();
        Scene = "closed";
        TitleText.Text = trouble.Title;
        MainText.Text = trouble.Text;
        Loaded += (_, _) => Announcer.Announce(MainText);
        if (trouble.Check != null)
        {
            Check.Show(trouble.Check);
            Check.Visibility = Visibility.Visible;
        }

        foreach (var point in trouble.CheckTogether)
        {
            Together.Visibility = Visibility.Visible;
            Points.Children.Add(MakePoint(point));
        }

        Hint.Message = trouble.Notice;
        Advice.Text = trouble.Advice ?? "";
        Advice.Visibility = trouble.Advice == null ? Visibility.Collapsed : Visibility.Visible;
        PrimaryButton.Content = trouble.Primary.Label;
        PrimaryButton.Click += (_, _) => flow.Do(trouble.Primary.Action);
        SecondaryButton.Content = trouble.Secondary.Label;
        SecondaryButton.Click += (_, _) => flow.Do(trouble.Secondary.Action);
        HelpButton.Visibility = trouble.HasHelpLink ? Visibility.Visible : Visibility.Collapsed;
        HelpButton.Click += (_, _) => flow.Do(TroubleAction.OpenHelp);
    }

    private FrameworkElement MakePoint(string text)
    {
        var style = (Style)FindResource("Text.Soft");
        var row = new DockPanel();
        row.Children.Add(new TextBlock { Text = "•", Style = style, Width = 22 });
        row.Children.Add(new TextBlock { Text = text, Style = style });
        return row;
    }
}
