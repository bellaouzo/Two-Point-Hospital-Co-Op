using System;
using TphCoop.Core.Messages;
using TphCoop.Core.Transport;

namespace TphCoop.Core.Session;

public enum SessionState
{
    /// <summary>The host has nobody to play with yet.</summary>
    Waiting,

    /// <summary>The client is looking for the host.</summary>
    Connecting,

    /// <summary>Connected, but not checked yet.</summary>
    Greeting,

    /// <summary>Both sides match and can play.</summary>
    Joined,

    /// <summary>The last message is on its way, and then the connection closes.</summary>
    Closing,

    Closed,
}

/// <summary>
/// One player's side of a session: connects, checks that both games match, and notices when it is over.
/// Everything happens inside <see cref="Update"/>, on the calling thread.
/// </summary>
public sealed class CoopSession : IDisposable
{
    private const double ConnectTimeout = 30;
    private const double GreetingTimeout = 10;
    private const double ClosingTime = 2;
    private const double PingInterval = 1;

    private readonly ITransport _transport;
    private readonly PlayerIdentity _me;
    private readonly string _password;
    private double _now;
    private double _deadline = double.MaxValue;
    private double _nextPing;
    private bool _stopHosting;

    private CoopSession(ITransport transport, PlayerIdentity me, string password, bool isHost)
    {
        _transport = transport;
        _me = me;
        _password = password;
        IsHost = isHost;
        State = isHost ? SessionState.Waiting : SessionState.Connecting;

        Link = new MessageLink(transport, isHost ? Sender.Host : Sender.Client);
        Link.BadData += OnBadData;
        Link.On(MessageTypes.Goodbye, OnGoodbye);
        Link.On(MessageTypes.Ping, OnPing);
        Link.On(MessageTypes.Pong, OnPong);
        if (isHost)
        {
            Link.On(MessageTypes.Hello, OnHello);
        }
        else
        {
            Link.On(MessageTypes.Accept, OnAccept);
            Link.On(MessageTypes.Reject, OnReject);
        }

        transport.Connected += OnConnected;
        transport.Disconnected += OnDisconnected;
    }

    /// <summary>The other player is in.</summary>
    public event Action? Joined;

    /// <summary>
    /// The connection is over, or was never made. A host goes on waiting for the next player, unless it left itself.
    /// </summary>
    public event Action<SessionEnd>? Ended;

    /// <summary>Technical details for the log. Holds nothing private.</summary>
    public event Action<string>? Trouble;

    public bool IsHost { get; }

    public SessionState State { get; private set; }

    /// <summary>For sending messages, and for asking to receive them. Only use it while <see cref="State"/> is Joined.</summary>
    public MessageLink Link { get; }

    /// <summary>The same random number on both sides, or 0 when not joined.</summary>
    public uint SessionId { get; private set; }

    /// <summary>The other player's name, or null when not joined. Do not write it to the log.</summary>
    public string? FriendName { get; private set; }

    /// <summary>Time for a message to get there and back, in milliseconds. Null until it has been measured.</summary>
    public int? RoundTrip { get; private set; }

    /// <summary>The host sets this while it cannot take a new player at all.</summary>
    public bool IsBusy { get; set; }

    /// <param name="password">Empty for none. Not needed for Steam, which already says who is joining.</param>
    public static CoopSession Host(ITransport transport, PlayerIdentity me, string password = "") => new(transport, me, password, true);

    public static CoopSession Join(ITransport transport, PlayerIdentity me, string password = "") => new(transport, me, password, false);

    /// <param name="now">Seconds on a clock that never stops or goes back.</param>
    public void Update(double now)
    {
        if (State == SessionState.Closed)
        {
            return;
        }

        if (State == SessionState.Connecting && _deadline == double.MaxValue)
        {
            _deadline = now + ConnectTimeout;
        }

        _now = now;
        _transport.Poll();

        if (State == SessionState.Joined && now >= _nextPing)
        {
            _nextPing = now + PingInterval;
            Link.Send(MessageTypes.Ping, new Ping(Milliseconds()));
        }

        if (now >= _deadline)
        {
            OnDeadline();
        }
    }

    /// <summary>Tells the other player and ends the session. Keep calling <see cref="Update"/> until it is Closed.</summary>
    public void Leave()
    {
        _stopHosting = true;
        switch (State)
        {
            case SessionState.Joined:
                Close(new Goodbye(GoodbyeReason.Left), EndReason.Left, SessionText.Left);
                break;
            case SessionState.Closing or SessionState.Closed:
                break;
            default:
                Dispose();
                break;
        }
    }

    /// <summary>
    /// Gives up on bringing the client into the hospital. Both sides are told, and a host goes on waiting for a player.
    /// </summary>
    public void StopJoining()
    {
        if (State == SessionState.Joined)
        {
            Close(new Goodbye(GoodbyeReason.JoinStopped), EndReason.JoinStopped, JoinStoppedText);
        }
    }

    /// <summary>Ends the session at once. The other side only notices that the connection is gone.</summary>
    public void Dispose()
    {
        State = SessionState.Closed;
        Forget();
        _transport.Dispose();
    }

    private void OnConnected()
    {
        State = SessionState.Greeting;
        _deadline = _now + GreetingTimeout;
        if (!IsHost)
        {
            Link.Send(MessageTypes.Hello, _me.ToHello(_password));
        }
    }

    private void OnHello(Hello hello)
    {
        if (State != SessionState.Greeting)
        {
            OnBadData("Hello came at the wrong time.");
            return;
        }

        var problem = _me.Compare(hello)
            ?? (_password.Length > 0 && hello.Password != _password ? RejectReason.WrongPassword
                : IsBusy ? RejectReason.HostBusy
                : (RejectReason?)null);
        if (problem is { } reason)
        {
            // The client closes the connection when it has read this. Closing it here could lose the message.
            Link.Send(MessageTypes.Reject, _me.ToReject(reason));
            StartClosing(EndReason.Refused, SessionText.ForHost(reason, _me, hello));
            return;
        }

        var id = BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(), 0) | 1;
        Link.Send(MessageTypes.Accept, new Accept(id, _me.PlayerName));
        OnJoined(id, hello.PlayerName);
    }

    private void OnAccept(Accept accept)
    {
        if (State != SessionState.Greeting)
        {
            OnBadData("Accept came at the wrong time.");
            return;
        }

        OnJoined(accept.SessionId, accept.HostName);
    }

    private void OnReject(Reject reject)
    {
        if (State == SessionState.Greeting)
        {
            End(EndReason.Refused, SessionText.ForClient(reject, _me));
        }
    }

    private void OnJoined(uint id, string friendName)
    {
        SessionId = id;
        FriendName = DisplayText.Clean(friendName, DisplayText.MaxNameLength);
        State = SessionState.Joined;
        _deadline = double.MaxValue;
        _nextPing = _now;
        Joined?.Invoke();
    }

    private void OnGoodbye(Goodbye goodbye)
    {
        if (State is SessionState.Greeting or SessionState.Joined)
        {
            var (reason, text) = goodbye.Reason switch
            {
                GoodbyeReason.Left => (EndReason.OtherLeft, SessionText.OtherLeft),
                GoodbyeReason.JoinStopped => (EndReason.JoinStopped, JoinStoppedText),
                _ => (EndReason.BadData, SessionText.BadData),
            };
            End(reason, text);
        }
        else if (State == SessionState.Closing)
        {
            // Both left at the same moment.
            _transport.Disconnect();
        }
    }

    private void OnPing(Ping ping)
    {
        // The first one can overtake Accept, because it uses another channel.
        if (State == SessionState.Joined)
        {
            Link.Send(MessageTypes.Pong, new Pong(ping.SentAt));
        }
    }

    private void OnPong(Pong pong)
    {
        // The number comes back from the other PC, so it can be anything.
        var elapsed = unchecked(Milliseconds() - pong.SentAt);
        if (State == SessionState.Joined && elapsed < 60_000)
        {
            RoundTrip = (int)elapsed;
        }
    }

    private void OnBadData(string details)
    {
        if (State is SessionState.Greeting or SessionState.Joined)
        {
            Trouble?.Invoke(details);
            Close(new Goodbye(GoodbyeReason.BadData), EndReason.BadData, SessionText.BadData);
        }
    }

    private void OnDisconnected(DisconnectReason reason)
    {
        if (State is SessionState.Waiting or SessionState.Closing or SessionState.Closed)
        {
            Finish();
            return;
        }

        var (end, text) = reason switch
        {
            DisconnectReason.Full => (EndReason.Refused, SessionText.Full),
            DisconnectReason.Refused => (EndReason.Refused, SessionText.Refused),
            DisconnectReason.Unreachable => (EndReason.NoAnswer, SessionText.Unreachable),
            DisconnectReason.Remote when State == SessionState.Joined => (EndReason.OtherLeft, SessionText.OtherLeft),
            _ => (EndReason.Lost, SessionText.Lost),
        };
        Finish();
        Ended?.Invoke(new SessionEnd(end, text));
    }

    private void OnDeadline()
    {
        switch (State)
        {
            case SessionState.Closing:
                _transport.Disconnect();
                break;
            case SessionState.Connecting:
                End(EndReason.NoAnswer, SessionText.Unreachable);
                break;
            case SessionState.Greeting:
                End(EndReason.NoAnswer, SessionText.NoGreeting);
                break;
        }
    }

    private void Close(Goodbye goodbye, EndReason reason, string text)
    {
        Link.Send(MessageTypes.Goodbye, goodbye);
        StartClosing(reason, text);
    }

    /// <summary>Gives the message that was just sent time to arrive. The other side normally closes first.</summary>
    private void StartClosing(EndReason reason, string text)
    {
        State = SessionState.Closing;
        _deadline = _now + ClosingTime;
        Forget();
        Ended?.Invoke(new SessionEnd(reason, text));
    }

    private void End(EndReason reason, string text)
    {
        // With this state, the event that the transport raises now is not reported a second time.
        State = SessionState.Closing;
        _transport.Disconnect();
        if (State == SessionState.Closing)
        {
            Finish();
        }

        Ended?.Invoke(new SessionEnd(reason, text));
    }

    private void Finish()
    {
        Forget();
        _deadline = double.MaxValue;
        if (IsHost && !_stopHosting && State != SessionState.Closed)
        {
            State = SessionState.Waiting;
        }
        else if (State != SessionState.Closed)
        {
            Dispose();
        }
    }

    private void Forget()
    {
        SessionId = 0;
        FriendName = null;
        RoundTrip = null;
    }

    private string JoinStoppedText => IsHost ? SessionText.JoinStopped : SessionText.JoinStoppedClient;

    private uint Milliseconds() => unchecked((uint)(long)(_now * 1000));
}
