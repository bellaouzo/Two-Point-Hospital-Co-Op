using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TphCoop.Launcher.Controls;

/// <summary>A labelled text box, or a password box with a button that shows the password.</summary>
internal partial class Field : UserControl
{
    private bool _isSecret;
    private bool _isCopying;

    public Field()
    {
        InitializeComponent();
        IsKeyboardFocusWithinChanged += (_, _) => DrawOutline();
    }

    /// <summary>The player changed the text.</summary>
    public event EventHandler? Changed;

    public string Label
    {
        get => LabelText.Text;
        set
        {
            LabelText.Text = value;
            AutomationProperties.SetName(Box, value);
            AutomationProperties.SetName(SecretBox, value);
        }
    }

    /// <summary>What an empty box means.</summary>
    public string Hint
    {
        get => HintText.Text;
        set
        {
            HintText.Text = value;
            AutomationProperties.SetHelpText(Box, value);
        }
    }

    public int MaxLength
    {
        get => Box.MaxLength;
        set => Box.MaxLength = SecretBox.MaxLength = value;
    }

    public bool IsSecret
    {
        get => _isSecret;
        set
        {
            _isSecret = value;
            Eye.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            ShowBox();
        }
    }

    public string Text
    {
        get => Box.Text;
        set
        {
            _isCopying = true;
            Box.Text = value;
            SecretBox.Password = value;
            _isCopying = false;
        }
    }

    /// <summary>What the player has to fix, or null.</summary>
    public string? Problem
    {
        get => ProblemText.Visibility == Visibility.Visible ? ProblemText.Text : null;
        set
        {
            ProblemText.Text = value ?? "";
            ProblemText.Visibility = value == null ? Visibility.Collapsed : Visibility.Visible;
            AutomationProperties.SetHelpText(Box, value ?? Hint);
            AutomationProperties.SetHelpText(SecretBox, value ?? "");
            DrawOutline();
        }
    }

    public void FocusBox()
    {
        Keyboard.Focus(Box.Visibility == Visibility.Visible ? Box : SecretBox);
        Box.CaretIndex = Box.Text.Length;
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e) => OnEdited(() => SecretBox.Password = Box.Text);

    private void OnPasswordChanged(object sender, RoutedEventArgs e) => OnEdited(() => Box.Text = SecretBox.Password);

    private void OnEdited(Action copy)
    {
        HintText.Visibility = Box.Text.Length == 0 && SecretBox.Password.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_isCopying)
        {
            return;
        }

        _isCopying = true;
        copy();
        _isCopying = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnEyeChanged(object sender, RoutedEventArgs e)
    {
        ShowBox();
        AutomationProperties.SetName(Eye, Eye.IsChecked == true ? "Hide the password" : "Show the password");
    }

    private void ShowBox()
    {
        var isHidden = _isSecret && Eye.IsChecked != true;
        Box.Visibility = isHidden ? Visibility.Collapsed : Visibility.Visible;
        SecretBox.Visibility = isHidden ? Visibility.Visible : Visibility.Collapsed;
    }

    private void DrawOutline()
    {
        var name = Problem != null ? "Danger" : IsKeyboardFocusWithin ? "HostLip" : "Line";
        Outline.BorderBrush = (Brush)FindResource(name);
        Outline.BorderThickness = new Thickness(name == "Line" ? 2 : 3);
    }
}
