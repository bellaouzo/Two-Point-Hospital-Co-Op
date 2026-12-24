using System;
using System.Collections;
using System.IO;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using TMPro;
using TphCoop.Core.Session;
using TphCoop.Core.Transport;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Session;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TphCoop.Plugin.Menu;

/// <summary>The Co-op button in the main menu and the pages behind it.</summary>
internal sealed class CoopMenu : MonoBehaviour
{
    private static readonly KeyCode[] s_keys =
    {
        KeyCode.Tab, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Escape,
    };

    /// <summary>Set while the main menu already starts a career. The game's own buttons do nothing then.</summary>
    private static readonly FieldInfo StartingCareer = AccessTools.Field(typeof(OpeningScreen), "_currentOperationCoroutine")
        ?? throw new MissingFieldException(nameof(OpeningScreen), "_currentOperationCoroutine");

    private readonly ManualLogSource _log = PluginLog.For("Menu");
    private App _app = null!;
    private SessionRunner _runner = null!;
    private MenuParts _parts = null!;
    private SaveSlotScreen _slots = null!;
    private MenuPage? _page;
    private bool _navigationBefore;

    private MenuPage _start = null!;
    private MenuPage _host = null!;
    private MenuPage _join = null!;
    private MenuPage _connecting = null!;
    private MenuPage _hostLobby = null!;
    private MenuPage _clientLobby = null!;

    private TMP_InputField _hostPort = null!;
    private TMP_InputField _hostPassword = null!;
    private TMP_InputField _joinAddress = null!;
    private TMP_InputField _joinPort = null!;
    private TMP_InputField _joinPassword = null!;
    private TMP_Text _hostMessage = null!;
    private TMP_Text _joinMessage = null!;
    private TMP_Text _hostAddress = null!;
    private TMP_Text _hostStatus = null!;

    private int _slot;
    private bool _isNewCareer;

    /// <summary>Adds the button when the main menu appears for the first time.</summary>
    public static void Prepare(GameObject host, SessionRunner runner)
    {
        CoopMenu? menu = null;
        MainMenuPatch.Reached += app =>
        {
            if (menu == null)
            {
                menu = host.AddComponent<CoopMenu>();
                menu.Build(app, runner);
            }
        };
    }

    /// <summary>For scripted test runs, which cannot press real keys.</summary>
    public void PressKey(KeyCode key) => HandleKey(key, false);

    private void Build(App app, SessionRunner runner)
    {
        _app = app;
        _runner = runner;
        _parts = new MenuParts(MenuParts.Part<OpeningScreenMenu>(app.OpeningScreen, "_openingScreenMenu"));
        _slots = MenuParts.Part<SaveSlotScreen>(app.OpeningScreen, "_saveSlotScreen");

        var open = _parts.Button(_parts.Content, "Co-op", Open);
        open.transform.parent.SetSiblingIndex(_parts.Content.Find("SaveSlotsButtonLayout").GetSiblingIndex() + 1);
        _parts.MakeRoomInMainMenu();

        _start = new MenuPage(_parts, "Co-op", Close);
        _start.AddText("Run one hospital together with a friend.", 60);
        _start.AddButton("Host", () => Show(_host));
        _start.AddButton("Join by IP address", () => Show(_join));
        _start.AddButton("Back", Close);

        _host = new MenuPage(_parts, "Host", () => Show(_start));
        _hostMessage = _host.AddText("", 92);
        _hostPort = _host.AddField("Port", DirectIpTransport.DefaultPort.ToString(), 5);
        _hostPassword = _host.AddField("Password", "", 32, isPassword: true);
        _host.AddButton("Choose career", ChooseCareer, isMain: true);
        _host.AddButton("Back", () => Show(_start));

        _join = new MenuPage(_parts, "Join by IP address", () => Show(_start));
        _joinMessage = _join.AddText("", 92);
        _joinAddress = _join.AddField("Address", "", 253);
        _joinPort = _join.AddField("Port", DirectIpTransport.DefaultPort.ToString(), 5);
        _joinPassword = _join.AddField("Password", "", 32, isPassword: true);
        _join.AddButton("Connect", Connect, isMain: true);
        _join.AddButton("Back", () => Show(_start));

        _connecting = new MenuPage(_parts, "Connecting", StopSession);
        _connecting.AddText("Looking for your friend.", 60);
        _connecting.AddButton("Cancel", StopSession);

        _hostLobby = new MenuPage(_parts, "Your hospital", null);
        _hostStatus = _hostLobby.AddText("", 70);
        _hostAddress = _hostLobby.AddText("", 130);
        _hostLobby.AddButton("Open hospital", OpenHospital, isMain: true);
        _hostLobby.AddButton("Stop hosting", StopSession);

        _clientLobby = new MenuPage(_parts, "Connected", null);
        _clientLobby.AddText("You are connected. This version cannot bring you into your friend's hospital yet.", 80);
        _clientLobby.AddButton("Leave", StopSession);
    }

    private void Update()
    {
        if (_page == null)
        {
            return;
        }

        try
        {
            if (!_app.OpeningScreen.IsVisible)
            {
                Close();
                return;
            }

            FollowSession();
            _page?.UpdateFrame();
            ReadKeys();
        }
        catch (Exception exception)
        {
            PluginLog.Caught(nameof(CoopMenu), exception);
        }
    }

    private void Open()
    {
        if (StartingCareer.GetValue(_app.OpeningScreen) != null)
        {
            return;
        }

        _parts.Content.gameObject.SetActive(false);

        // The page handles the keys itself. The game would otherwise press the selected button a second time.
        _navigationBefore = EventSystem.current.sendNavigationEvents;
        EventSystem.current.sendNavigationEvents = false;
        _runner.IsMenuOpen = true;
        PlayerNotice.Hide(gameObject);
        Show(_runner.Current == null ? _start : _runner.Current.IsHost ? _hostLobby : _clientLobby);
    }

    private void Close()
    {
        Show(null);
        _parts.Content.gameObject.SetActive(true);
        EventSystem.current.sendNavigationEvents = _navigationBefore;
        _runner.IsMenuOpen = false;
    }

    private void Show(MenuPage? page)
    {
        _page?.Show(false);
        _page = page;
        if (page == _host)
        {
            _hostMessage.text = "Your friend connects to your IP address. Over the internet, your router has to forward the port.";
        }
        else if (page == _join)
        {
            _joinMessage.text = "Your friend sees the address and port after they start hosting.";
        }

        page?.Show(true);
    }

    /// <summary>Changes the page when the connection does.</summary>
    private void FollowSession()
    {
        var session = _runner.Current;
        if (_page == _hostLobby)
        {
            if (session == null)
            {
                Show(_host);
                _hostMessage.text = LastProblem() ?? _hostMessage.text;
                return;
            }

            _hostStatus.text = session.FriendName != null ? $"{session.FriendName} is here."
                : LastProblem() is { } problem ? $"{problem} Still waiting."
                : "Waiting for your friend.";
        }
        else if (_page == _connecting || _page == _clientLobby)
        {
            if (session == null)
            {
                Show(_join);
                _joinMessage.text = LastProblem() ?? _joinMessage.text;
            }
            else if (_page == _connecting && session.State == SessionState.Joined)
            {
                _clientLobby.Title.text = $"With {session.FriendName}";
                Show(_clientLobby);
            }
        }
    }

    private string? LastProblem() => _runner.LastEnd is { } end && end.Reason != EndReason.Left ? end.Message : null;

    private void ReadKeys()
    {
        foreach (var key in s_keys)
        {
            if (Input.GetKeyDown(key))
            {
                HandleKey(key, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
                return;
            }
        }
    }

    private void HandleKey(KeyCode key, bool shift)
    {
        // The game's own windows on top get the keys. The career window has no key to close it, so it gets one here.
        if (_app.MessageBox.IsVisibleOrClosing)
        {
            return;
        }

        if (!_slots.gameObject.activeInHierarchy)
        {
            _page?.HandleKey(key, shift);
        }
        else if (key == KeyCode.Escape)
        {
            _slots.Hide();
        }
    }

    private void ChooseCareer()
    {
        if (TryReadPort(_hostPort, _hostMessage, out _))
        {
            _slots.Show(_app.SaveSystem, _app.MessageBox, slot => StartHosting(slot, false), slot => StartHosting(slot, true));
        }
    }

    private void StartHosting(int slot, bool isNewCareer)
    {
        if (!TryReadPort(_hostPort, _hostMessage, out var port))
        {
            return;
        }

        try
        {
            var transport = DirectIpTransport.Host(port, _runner.ThisPcOnly);
            _slot = slot;
            _isNewCareer = isNewCareer;
            _runner.Begin(CoopSession.Host(transport, LocalPlayer.Describe(_app), _hostPassword.text));
            var password = _hostPassword.text.Length > 0 ? " and your password" : "";
            _hostAddress.text = LocalNetwork.FindAddress() is { } address
                ? $"On the same network, your friend enters {address}, port {port}{password}."
                : $"Your friend enters your IP address, port {port}{password}.";
            Show(_hostLobby);
        }
        catch (IOException exception)
        {
            _hostMessage.text = $"{exception.Message} Close it or choose another port.";
        }
    }

    private void Connect()
    {
        var address = _joinAddress.text.Trim();
        if (address.Length == 0)
        {
            _joinMessage.text = "Enter your friend's address.";
            return;
        }

        if (TryReadPort(_joinPort, _joinMessage, out var port))
        {
            _runner.Begin(CoopSession.Join(DirectIpTransport.Join(address, port), LocalPlayer.Describe(_app), _joinPassword.text));
            Show(_connecting);
        }
    }

    private static bool TryReadPort(TMP_InputField field, TMP_Text message, out int port)
    {
        if (int.TryParse(field.text.Trim(), out port) && port is > 0 and <= 65535)
        {
            return true;
        }

        message.text = "The port has to be a number from 1 to 65535.";
        return false;
    }

    private void StopSession() => _runner.Current?.Leave();

    /// <summary>Starts the career the way the main menu does. The session goes on in the hospital.</summary>
    private void OpenHospital()
    {
        var start = AccessTools.Method(typeof(OpeningScreen), "StartGame")
            ?? throw new MissingMethodException(nameof(OpeningScreen), "StartGame");
        if (StartingCareer.GetValue(_app.OpeningScreen) != null)
        {
            return;
        }

        _log.LogInfo(_isNewCareer ? $"Opening a new career in slot {_slot + 1}" : $"Opening the career in slot {_slot + 1}");
        Close();
        var routine = (IEnumerator)start.Invoke(_app.OpeningScreen, new object[] { _isNewCareer, _slot, false });
        StartingCareer.SetValue(_app.OpeningScreen, _app.OpeningScreen.StartCoroutine(routine));

        // Coming back from the hospital must not start this career over again.
        _isNewCareer = false;
    }
}
