using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TphCoop.Launcher.Controls;
using TphCoop.Launcher.Pages;

namespace TphCoop.Launcher;

internal enum Tab
{
    /// <summary>The first tab: Install or Play.</summary>
    Home,
    Settings,
    Logs,
    Help,
}

/// <summary>The window: header, room, sheet and dialog. <see cref="Flow"/> decides what is in them.</summary>
internal partial class MainWindow : Window
{
    private const double SceneWidth = 960, SceneHeight = 600;
    private const double SheetWidth = 488, WidestSheet = 1100;
    private const double StatusNeedsWidth = 900;
    private const int WindowStyleIndex = -16, MaximizeBox = 0x10000;

    private SheetPage? _page;
    private IInputElement? _focusBeforeDialog;
    private bool _isChangingTabs;

    public MainWindow()
    {
        InitializeComponent();

        // With large scaling the window may not fit on the screen.
        Height = Math.Max(MinHeight, Math.Min(Height, SystemParameters.WorkArea.Height));
        Width = Math.Max(MinWidth, Math.Min(Width, SystemParameters.WorkArea.Width));
        SourceInitialized += (_, _) => RemoveMaximize();
        foreach (FolderTab tab in Tabs.Items)
        {
            tab.ChosenAgain += (_, _) => ChooseTab();
        }

        Root.SizeChanged += (_, _) => PlaceRoom();
    }

    /// <summary>The player chose a tab.</summary>
    public event Action<Tab>? TabChosen;

    /// <summary>The player wants to close the window. Return false to keep it open for now.</summary>
    public Func<bool>? MayClose { get; set; }

    public SheetPage? Page => _page;

    /// <summary>Tabs do nothing while files are being changed.</summary>
    public bool AreTabsLocked { get; set; }

    /// <summary>Before co-op is installed there is an Install tab, and after that Play, Settings and Logs.</summary>
    public void UseTabs(bool isInstalled)
    {
        _isChangingTabs = true;
        InstallTab.Visibility = isInstalled ? Visibility.Collapsed : Visibility.Visible;
        PlayTab.Visibility = SettingsTab.Visibility = LogsTab.Visibility = isInstalled ? Visibility.Visible : Visibility.Collapsed;
        _isChangingTabs = false;
    }

    public void Show(SheetPage page, Tab tab)
    {
        var hadFocus = PageHost.IsKeyboardFocusWithin || Keyboard.FocusedElement is null or Window;
        _page?.Leave();
        _page = page;
        SelectTab(tab);
        PageHost.Content = page;
        Scroller.ScrollToTop();
        RefreshRoom();
        if (SystemParameters.ClientAreaAnimation)
        {
            page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
        }

        if (hadFocus)
        {
            page.UpdateLayout();
            FocusPage(page);
        }
    }

    public void ShowStatus(string? text, bool needsAttention)
    {
        StatusText.Text = text ?? "";
        StatusDot.Fill = new SolidColorBrush(needsAttention ? Color.FromRgb(0xF6, 0xCE, 0x46) : Color.FromRgb(0x5F, 0xD4, 0x77));
        PlaceRoom();
        Announcer.Announce(StatusText);
    }

    public void ShowDialog(UserControl dialog)
    {
        _focusBeforeDialog = Keyboard.FocusedElement;
        DialogHost.Children.Add(dialog);
        DialogHost.Visibility = Visibility.Visible;
        StatusPill.Visibility = Visibility.Collapsed;
    }

    public void CloseDialog()
    {
        DialogHost.Children.Clear();
        DialogHost.Visibility = Visibility.Collapsed;
        PlaceRoom();
        Keyboard.Focus(_focusBeforeDialog);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        _page?.Leave();
        e.Cancel = MayClose?.Invoke() == false;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        // Ctrl+Tab goes through the tabs, as in other windows with tabs.
        if (e.Key == Key.Tab && (Keyboard.Modifiers & ModifierKeys.Control) != 0 && DialogHost.Visibility != Visibility.Visible)
        {
            var step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? Tabs.Items.Count - 1 : 1;
            var index = Tabs.SelectedIndex;
            do
            {
                index = (index + step) % Tabs.Items.Count;
            }
            while (((UIElement)Tabs.Items[index]).Visibility != Visibility.Visible);
            Tabs.SelectedIndex = index;
            e.Handled = true;
        }
    }

    private static void FocusPage(SheetPage page)
    {
        if (page.FirstField is { } field)
        {
            field.FocusBox();
        }
        else
        {
            page.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
    }

    private void SelectTab(Tab tab)
    {
        _isChangingTabs = true;
        Tabs.SelectedItem = tab switch
        {
            Tab.Settings => SettingsTab,
            Tab.Logs => LogsTab,
            Tab.Help => HelpTab,
            _ => PlayTab.Visibility == Visibility.Visible ? PlayTab : InstallTab,
        };
        _isChangingTabs = false;
    }

    private void OnTabChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isChangingTabs || e.AddedItems.Count == 0)
        {
            return;
        }

        if (AreTabsLocked)
        {
            _isChangingTabs = true;
            Tabs.SelectedItem = e.RemovedItems.Count > 0 ? e.RemovedItems[0] : null;
            _isChangingTabs = false;
            return;
        }

        ChooseTab();
    }

    private void ChooseTab()
    {
        if (!AreTabsLocked)
        {
            TabChosen?.Invoke(
                Tabs.SelectedItem == SettingsTab ? Tab.Settings : Tabs.SelectedItem == LogsTab ? Tab.Logs : Tabs.SelectedItem == HelpTab ? Tab.Help : Tab.Home);
        }
    }

    /// <summary>Shows the room, the names and the status that belong to the page.</summary>
    private void RefreshRoom()
    {
        SceneArt.Source = Art.Find($"Scene.{_page!.Scene}");
        HostName.Children.Clear();
        FriendName.Children.Clear();
        if (_page.Names != RoomNames.None)
        {
            var isHost = _page.Names == RoomNames.YouHost;
            HostName.Children.Add(new NameTag(isHost ? "You" : "Your friend", isHost: true) { HorizontalAlignment = HorizontalAlignment.Center });
            FriendName.Children.Add(new NameTag(isHost ? "Your friend" : "You", isHost: false) { HorizontalAlignment = HorizontalAlignment.Center });
        }

        ShowStatus(_page.Status, _page.NeedsAttention);
    }

    /// <summary>The room keeps to the right edge. It grows with a larger window, and a smaller one hides its left part.</summary>
    private void PlaceRoom()
    {
        var scale = Math.Max(1, Math.Max(Root.ActualWidth / SceneWidth, Root.ActualHeight / SceneHeight));
        Room.RenderTransform = new MatrixTransform(scale, 0, 0, scale, Root.ActualWidth - (SceneWidth * scale), 0);

        // A wide sheet covers the room and is as high as the window. The other ones are as high as what is on them.
        var isWide = _page is { IsWide: true };
        Sheet.Width = isWide ? Math.Min(Root.ActualWidth - 48, WidestSheet) : SheetWidth;
        if (_page != null)
        {
            _page.Height = isWide ? Math.Max(360, Root.ActualHeight - 80) : double.NaN;
        }

        // The tabs need the space in a small window.
        HeaderTitle.Visibility = Root.ActualWidth >= StatusNeedsWidth ? Visibility.Visible : Visibility.Collapsed;
        var hasRoom = !isWide && Root.ActualWidth >= StatusNeedsWidth && StatusText.Text.Length > 0 && DialogHost.Visibility != Visibility.Visible;
        StatusPill.Visibility = hasRoom ? Visibility.Visible : Visibility.Collapsed;
        StatusPill.MaxWidth = Math.Max(0, Root.ActualWidth - 536 - 16);
    }

    /// <summary>A sheet that goes on below the window has no round corners there.</summary>
    private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        var isLonger = Scroller.ScrollableHeight > 0;
        SheetBack.CornerRadius = isLonger ? default : new CornerRadius(0, 0, 24, 24);
        SheetShadow.Visibility = isLonger ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnMinimise(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    /// <summary>There is no maximise button, so a double click on the header should not do it either.</summary>
    private void RemoveMaximize()
    {
        var handle = new WindowInteropHelper(this).Handle;
        SetWindowLong(handle, WindowStyleIndex, GetWindowLong(handle, WindowStyleIndex) & ~MaximizeBox);
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr window, int index, int value);
}
