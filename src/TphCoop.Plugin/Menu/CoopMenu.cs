using System;
using System.IO;
using TH20;
using TH20.UI;
using TMPro;
using TphCoop.Core.Launch;
using TphCoop.Core.Session;
using TphCoop.Core.Transport;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Session;
using TphCoop.Plugin.Steam;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TphCoop.Plugin.Menu;

/// <summary>The Co-op button in the main menu and the pages behind it.</summary>
internal sealed class CoopMenu : MonoBehaviour
{
    private App _app = null!;
    private SessionRunner _runner = null!;
    private SteamLobby _steam = null!;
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
    private TMP_Text _startMessage = null!;
    private TMP_Text _hostMessage = null!;
    private TMP_Text _joinMessage = null!;
    private TMP_Text _hostAddress = null!;
    private TMP_Text _hostStatus = null!;
    private TMP_Text _clientStatus = null!;

    private DynamicButton _steamHost = null!;
    private DynamicButton _addressHost = null!;
    private DynamicButton _invite = null!;

    private HostedCareer _career = null!;
    private StartRequest? _request;
    private bool _isSteamSession;

    /// <summary>Adds the button when the main menu appears for the first time.</summary>
    public static void Prepare(GameObject host, SessionRunner runner, SteamLobby steam, StartRequest? request)
    {
        CoopMenu? menu = null;
        MainMenuPatch.Reached += app =>
        {
            if (menu == null)
            {
                menu = host.AddComponent<CoopMenu>();
                menu._request = request;
                menu.Build(app, runner, steam);
            }
        };
    }

    /// <summary>For scripted test runs, which cannot press real keys.</summary>
    public void PressKey(KeyCode key) => HandleKey(key, false);

    private void Build(App app, SessionRunner runner, SteamLobby steam)
    {
        _app = app;
        _runner = runner;
        _steam = steam;
        _parts = new MenuParts(MenuParts.Part<OpeningScreenMenu>(app.OpeningScreen, "_openingScreenMenu"));
        _slots = MenuParts.Part<SaveSlotScreen>(app.OpeningScreen, "_saveSlotScreen");
        _career = new HostedCareer(app, _slots);

        var open = _parts.Button(_parts.Content, "Co-op", Open);
        open.transform.parent.SetSiblingIndex(_parts.Content.Find("SaveSlotsButtonLayout").GetSiblingIndex() + 1);
        _parts.MakeRoomInMainMenu();

        _start = new MenuPage(_parts, "Co-op", Close);
        _startMessage = _start.AddText("", 92);
        _steamHost = _start.AddButton("Host with Steam", () => _career.Ask(HostBySteam));
        _addressHost = _start.AddButton("Host", () => Show(_host));
        _start.AddButton("Join by IP address", () => Show(_join));
        _start.AddButton("Back", Close);

        _host = new MenuPage(_parts, "Host", () => Show(_start));
        _hostMessage = _host.AddText("", 92);
        _hostPort = _host.AddField("Port", ModSettings.Port.ToString(), 5);
        _hostPassword = _host.AddField("Password", ModSettings.Password, 32, isPassword: true);
        _host.AddButton("Choose career", ChooseCareerForAddress, isMain: true);
        _host.AddButton("Back", () => Show(_start));

        _join = new MenuPage(_parts, "Join by IP address", () => Show(_start));
        _joinMessage = _join.AddText("", 92);
        _joinAddress = _join.AddField("Address", "", 253);
        _joinPort = _join.AddField("Port", ModSettings.Port.ToString(), 5);
        _joinPassword = _join.AddField("Password", ModSettings.Password, 32, isPassword: true);
        _join.AddButton("Connect", Connect, isMain: true);
        _join.AddButton("Back", () => Show(_start));

        _connecting = new MenuPage(_parts, "Connecting", StopConnecting);
        _connecting.AddText("Looking for your friend.", 60);
        _connecting.AddButton("Cancel", StopConnecting);

        _hostLobby = new MenuPage(_parts, "Your hospital", null);
        _hostStatus = _hostLobby.AddText("", 70);
        _hostAddress = _hostLobby.AddText("", 130);
        _invite = _hostLobby.AddButton("Invite friend", _steam.Invite);
        _hostLobby.AddButton("Open hospital", OpenHospital, isMain: true);
        _hostLobby.AddButton("Stop hosting", StopSession);

        _clientLobby = new MenuPage(_parts, "Connected", null);
        _clientStatus = _clientLobby.AddText("", 80);
        _clientLobby.AddButton("Leave", StopSession);
    }

    private void Update()
    {
        try
        {
            if (_page == null)
            {
                FollowLauncher();
                ReturnFromVisit();
                return;
            }

            if (!_app.OpeningScreen.IsVisible)
            {
                Close();
                return;
            }

            if (_steam.IsEntering && _page != _connecting)
            {
                _isSteamSession = true;
                _slots.Hide();
                Show(_connecting);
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
        if (CareerStart.IsBusy(_app))
        {
            return;
        }

        _parts.Content.gameObject.SetActive(false);
        _steam.CheckAvailable();

        // The page handles the keys itself. The game would otherwise press the selected button a second time.
        _navigationBefore = EventSystem.current.sendNavigationEvents;
        EventSystem.current.sendNavigationEvents = false;
        _runner.IsMenuOpen = true;
        Notice.Withdraw();
        Show(_runner.Current == null ? _start : _runner.Current.IsHost ? _hostLobby : _clientLobby);
    }

    /// <summary>Carries on from what the player already chose in the launcher.</summary>
    private void FollowLauncher()
    {
        if (_request is not { } request || !_app.OpeningScreen.IsVisible || _app.LoadSaveProgressScreen.IsVisible || CareerStart.IsBusy(_app))
        {
            return;
        }

        _request = null;
        if (request is { Mode: StartMode.Join, IsBySteam: true })
        {
            Notice.Say("Accept your friend's Steam invite to go into their hospital.");
            return;
        }

        Open();
        if (request.Mode == StartMode.Join)
        {
            Show(_join);
            _joinAddress.text = request.Address;
            Connect();
        }
        else if (request.IsBySteam && !_steam.IsAvailable)
        {
            _startMessage.text = "Steam is not available. Check that it is running and online.";
        }
        else if (!_career.TryChoose(request.Slot, request.IsNewCareer))
        {
            Show(request.IsBySteam ? _start : _host);
            (request.IsBySteam ? _startMessage : _hostMessage).text = $"The career in slot {request.Slot + 1} cannot be read. Choose another one.";
        }
        else
        {
            Show(_host);
            (request.IsBySteam ? HostBySteam : (Action)HostByAddress)();
            if (_page == _hostLobby)
            {
                OpenHospital();
            }
        }
    }

    /// <summary>Shows a guest who is back in the main menu how it goes on.</summary>
    private void ReturnFromVisit()
    {
        if (!_runner.WantsMenu || !_app.OpeningScreen.IsVisible || App.IsQuitting)
        {
            return;
        }

        _runner.WantsMenu = false;
        Open();
        if (_page == _start)
        {
            ShowStop(_join, _joinMessage);
        }
    }

    /// <summary>Back to where the player can try again, with the reason why the connection ended.</summary>
    private void ShowStop(MenuPage addressPage, TMP_Text addressMessage)
    {
        Show(_isSteamSession ? _start : addressPage);
        var message = _isSteamSession ? _startMessage : addressMessage;
        message.text = LastProblem() ?? message.text;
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
        if (page == _start)
        {
            _startMessage.text = _steam.IsAvailable
                ? "To join a friend on Steam, accept their invite."
                : "Run one hospital together with a friend.";
            MenuParts.SetText(_addressHost.GetComponentInChildren<TMP_Text>(true), _steam.IsAvailable ? "Host by IP address" : "Host");
            _steamHost.transform.parent.gameObject.SetActive(_steam.IsAvailable);
        }
        else if (page == _hostLobby)
        {
            _invite.transform.parent.gameObject.SetActive(_isSteamSession);
        }
        else if (page == _host)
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
                ShowStop(_host, _hostMessage);
                return;
            }

            _invite.interactable = _steam.CanInvite;
            _hostStatus.text = session.FriendName != null ? $"{session.FriendName} is here."
                : LastProblem() is { } problem ? $"{problem} Still waiting."
                : "Waiting for your friend.";
        }
        else if (_page == _connecting || _page == _clientLobby)
        {
            if (session == null)
            {
                if (!_steam.IsEntering)
                {
                    ShowStop(_join, _joinMessage);
                }
            }
            else if (_page == _connecting && session.State == SessionState.Joined)
            {
                _clientLobby.Title.text = $"With {session.FriendName}";
                Show(_clientLobby);
            }
            else if (_page == _clientLobby)
            {
                _clientStatus.text = _runner.VisitStatus;
            }
        }
    }

    private string? LastProblem() => _isSteamSession && _steam.Problem is { } problem ? problem
        : _runner.LastEnd is { } end && end.Reason != EndReason.Left ? end.Message : null;

    private void ReadKeys()
    {
        if (MenuKeys.TryRead(out var key, out var shift))
        {
            HandleKey(key, shift);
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

    private void ChooseCareerForAddress()
    {
        if (TryReadPort(_hostPort, _hostMessage, out _))
        {
            _career.Ask(HostByAddress);
        }
    }

    private void HostBySteam()
    {
        _isSteamSession = true;
        _steam.Host();
        _hostAddress.text = "Your friend starts the game from the co-op launcher first, and then accepts your invite.";
        Show(_hostLobby);
    }

    private void HostByAddress()
    {
        if (!TryReadPort(_hostPort, _hostMessage, out var port))
        {
            return;
        }

        try
        {
            var transport = Traffic.Follow(DirectIpTransport.Host(port, _runner.ThisPcOnly));
            _isSteamSession = false;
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
            _isSteamSession = false;
            _runner.Begin(CoopSession.Join(Traffic.Follow(DirectIpTransport.Join(address, port)), LocalPlayer.Describe(_app), _joinPassword.text));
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

    private void StopConnecting()
    {
        _steam.Cancel();
        StopSession();
    }

    private void OpenHospital()
    {
        if (!CareerStart.IsBusy(_app))
        {
            Close();
            _career.Open();
        }
    }
}
