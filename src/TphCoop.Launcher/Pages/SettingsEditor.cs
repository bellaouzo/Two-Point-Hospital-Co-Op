using System;
using System.IO;
using System.Windows.Threading;
using TphCoop.Launcher.Controls;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Pages;

/// <summary>Keeps the boxes on a page and the settings file the same. Wrong values are shown and not saved.</summary>
internal sealed class SettingsEditor
{
    private readonly string _gameFolder;
    private readonly Field? _name;
    private readonly Field _port;
    private readonly Field _password;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private bool _isChanged;

    public SettingsEditor(Flow flow, Field? name, Field port, Field password)
    {
        _gameFolder = flow.Launcher.Game!.FolderPath;
        (_name, _port, _password) = (name, port, password);
        Settings = CoopSettings.Load(_gameFolder);
        port.Text = Settings.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        password.Text = Settings.Password;
        password.MaxLength = CoopSettings.MaxTextLength;
        if (name != null)
        {
            name.Text = Settings.Name;
            name.MaxLength = CoopSettings.MaxTextLength;
        }

        foreach (var field in new[] { name, port, password })
        {
            if (field != null)
            {
                field.Changed += (_, _) => OnEdited();
            }
        }

        // Saving on every key would write half a password.
        _timer.Tick += (_, _) => Save();
    }

    public event Action? Edited;

    /// <summary>The file could not be written. The reason comes from Windows.</summary>
    public event Action<string>? Failed;

    public CoopSettings Settings { get; }

    /// <summary>Call this after a change that is not in one of the boxes.</summary>
    public void OnEdited()
    {
        _isChanged = true;
        Check();
        _timer.Stop();
        _timer.Start();
        Edited?.Invoke();
    }

    /// <summary>Writes the settings if they changed. Returns false when something has to be fixed first.</summary>
    public bool Save()
    {
        _timer.Stop();
        if (!Check())
        {
            return false;
        }

        if (!_isChanged)
        {
            return true;
        }

        try
        {
            Settings.Save(_gameFolder);
            _isChanged = false;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (Failed == null)
            {
                _password.Problem = $"Not saved. Windows reported: {exception.Message}";
            }

            Failed?.Invoke(exception.Message);
            return false;
        }
    }

    private bool Check()
    {
        var isPort = CoopSettings.TryReadPort(_port.Text, out var port);
        _port.Problem = isPort ? null : "A number from 1 to 65535";
        _password.Problem = CoopSettings.FindProblem(_password.Text);
        if (_name != null)
        {
            _name.Problem = CoopSettings.FindProblem(_name.Text);
        }

        if (!isPort || _password.Problem != null || _name?.Problem != null)
        {
            return false;
        }

        Settings.Port = port;
        Settings.Password = _password.Text;
        Settings.Name = _name?.Text ?? Settings.Name;
        return true;
    }
}
