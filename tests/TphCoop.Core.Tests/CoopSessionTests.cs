using System;
using System.Collections.Generic;
using System.Linq;
using TphCoop.Core.Messages;
using TphCoop.Core.Session;
using TphCoop.Core.Tests.Simulation;
using TphCoop.Core.Transport;
using Xunit;

namespace TphCoop.Core.Tests;

public class CoopSessionTests
{
    private readonly SimulatedNetwork _network = new(LinkQuality.Bad);
    private readonly PlayerIdentity _hostSelf = Self("Host");
    private readonly PlayerIdentity _clientSelf = Self("Client");
    private readonly List<SessionEnd> _hostEnds = new();
    private readonly List<SessionEnd> _clientEnds = new();
    private CoopSession? _host;
    private CoopSession? _client;

    [Fact]
    public void A_matching_pair_joins()
    {
        Start();
        Run(10);

        Assert.Equal(SessionState.Joined, _host!.State);
        Assert.Equal(SessionState.Joined, _client!.State);
        Assert.NotEqual(0u, _host.SessionId);
        Assert.Equal(_host.SessionId, _client.SessionId);
        Assert.Equal("Client", _host.FriendName);
        Assert.Equal("Host", _client.FriendName);
        Assert.InRange(_client.RoundTrip!.Value, 600, 900);
        Assert.Empty(_hostEnds.Concat(_clientEnds));
    }

    [Fact]
    public void Another_protocol_is_refused()
    {
        _clientSelf.Protocol = 99;
        _clientSelf.ModVersion = "9.0.0";
        var mine = $"0.1.0 (protocol {MessageTypes.ProtocolVersion})";
        Refused($"{mine}, your friend has 9.0.0 (protocol 99)", $"9.0.0 (protocol 99), your friend has {mine}");
    }

    [Fact]
    public void Another_mod_version_is_refused()
    {
        _clientSelf.ModVersion = "0.2.0";
        Refused("co-op mod. You have 0.1.0, your friend has 0.2.0", "co-op mod. You have 0.2.0, your friend has 0.1.0");
    }

    [Fact]
    public void Another_game_version_is_refused()
    {
        _clientSelf.GameVersion = "1.28";
        Refused("game. You have 1.29.52, your friend has 1.28", "game. You have 1.28, your friend has 1.29.52");
    }

    [Fact]
    public void Changed_game_code_is_refused()
    {
        _clientSelf.CodeHash = new byte[Hello.HashSize];
        Refused("one game has changed files", "one game has changed files");
    }

    [Fact]
    public void Other_content_is_refused()
    {
        _clientSelf.ContentHash = new byte[Hello.HashSize];
        Refused("different content", "different content");
    }

    [Theory]
    [InlineData("")]
    [InlineData("Secret")]
    public void A_wrong_password_is_refused(string password)
    {
        Refused("wrong password", "password is wrong", "secret", password);
    }

    [Fact]
    public void The_right_password_joins()
    {
        Start("secret", "secret");
        Run(10);
        Assert.Equal(SessionState.Joined, _client!.State);
    }

    [Fact]
    public void A_busy_host_refuses()
    {
        Start();
        _host!.IsBusy = true;
        Run(10);
        Assert.Contains("busy", Assert.Single(_hostEnds).Message);
        Assert.Contains("busy", Assert.Single(_clientEnds).Message);
    }

    [Fact]
    public void After_a_refusal_the_right_player_can_still_join()
    {
        Another_mod_version_is_refused();

        var second = CoopSession.Join(_network.Join(), Self("Second"));
        Run(10, second);

        Assert.Equal(SessionState.Joined, second.State);
        Assert.Equal("Second", _host!.FriendName);
    }

    [Fact]
    public void A_third_player_is_told_that_the_session_is_full()
    {
        Start();
        Run(10);
        var ends = new List<SessionEnd>();
        var third = CoopSession.Join(_network.Join(), Self("Third"));
        third.Ended += ends.Add;
        Run(5, third);

        Assert.Contains("someone else", Assert.Single(ends).Message);
        Assert.Equal(SessionState.Joined, _client!.State);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Leaving_tells_the_other_player(bool hostLeaves)
    {
        Start();
        Run(10);
        (hostLeaves ? _host : _client)!.Leave();
        Run(5);

        Assert.Equal(hostLeaves ? EndReason.Left : EndReason.OtherLeft, Assert.Single(_hostEnds).Reason);
        Assert.Equal(hostLeaves ? EndReason.OtherLeft : EndReason.Left, Assert.Single(_clientEnds).Reason);
        Assert.Equal(SessionState.Closed, _client!.State);
        Assert.Equal(hostLeaves ? SessionState.Closed : SessionState.Waiting, _host!.State);
    }

    [Fact]
    public void A_broken_connection_ends_the_session_once()
    {
        Start();
        Run(10);
        _network.Break();
        Run(5);

        Assert.Equal(EndReason.Lost, Assert.Single(_hostEnds).Reason);
        Assert.Equal(EndReason.Lost, Assert.Single(_clientEnds).Reason);
        Assert.Equal(SessionState.Waiting, _host!.State);
        Assert.Null(_host.FriendName);
    }

    [Fact]
    public void A_stranger_who_says_nothing_does_not_block_the_host()
    {
        _host = CoopSession.Host(_network.Host, _hostSelf);
        _host.Ended += _hostEnds.Add;
        _network.Connect();
        Run(15);

        Assert.Equal(EndReason.NoAnswer, Assert.Single(_hostEnds).Reason);
        Assert.Equal(SessionState.Waiting, _host.State);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 255 })]
    [InlineData(new byte[] { 1 })]
    [InlineData(new byte[] { 5, 1, 0 })]
    [InlineData(new byte[] { 2, 0, 0, 0, 0, 0 })]
    public void Bad_data_ends_the_session_with_a_reason(byte[] data)
    {
        Start();
        Run(10);
        var trouble = new List<string>();
        _host!.Trouble += trouble.Add;
        _network.Client.Send(Channel.Main, new ArraySegment<byte>(data));
        Run(5);

        Assert.Single(trouble);
        Assert.Equal(EndReason.BadData, Assert.Single(_hostEnds).Reason);
        Assert.Equal(EndReason.BadData, Assert.Single(_clientEnds).Reason);
        Assert.Equal(SessionState.Waiting, _host.State);
    }

    [Fact]
    public void Text_from_the_other_side_cannot_fake_log_lines_or_formatting()
    {
        Assert.Equal("size=99Eve", DisplayText.Clean("<size=99>\r\nEve\0 ", 32));
        Assert.Equal("Player", DisplayText.Clean(" \n ", 32));
        Assert.Equal("a🏥", DisplayText.Clean("a🏥🏥", 4));

        _clientSelf.ModVersion = "1\n[Error] <b>";
        Start();
        Run(10);
        Assert.DoesNotContain("\n", Assert.Single(_hostEnds).Message);
    }

    [Fact]
    public void Works_over_a_real_network_connection()
    {
        using var transport = DirectIpTransport.Host(0, thisPcOnly: true);
        using var host = CoopSession.Host(transport, _hostSelf, "secret");
        using var client = CoopSession.Join(DirectIpTransport.Join("127.0.0.1", transport.Port), _clientSelf, "secret");
        SessionEnd? end = null;
        host.Ended += e => end = e;

        RunReal(() => host.State == SessionState.Joined && client.RoundTrip != null, host, client);
        client.Leave();
        RunReal(() => end != null && client.State == SessionState.Closed, host, client);

        Assert.Equal(EndReason.OtherLeft, end!.Reason);
        Assert.Equal(SessionState.Waiting, host.State);
    }

    [Fact]
    public void A_refusal_arrives_over_a_real_network_connection()
    {
        using var transport = DirectIpTransport.Host(0, thisPcOnly: true);
        using var host = CoopSession.Host(transport, _hostSelf, "secret");
        using var client = CoopSession.Join(DirectIpTransport.Join("127.0.0.1", transport.Port), _clientSelf);
        SessionEnd? end = null;
        client.Ended += e => end = e;

        RunReal(() => end != null && host.State == SessionState.Waiting, host, client);

        Assert.Contains("password is wrong", end!.Message);
    }

    private static PlayerIdentity Self(string name) => new(
        "0.1.0",
        "1.29.52",
        Enumerable.Repeat((byte)1, Hello.HashSize).ToArray(),
        Enumerable.Repeat((byte)2, Hello.HashSize).ToArray(),
        name);

    private void Refused(string hostSees, string clientSees, string hostPassword = "", string clientPassword = "")
    {
        Start(hostPassword, clientPassword);
        Run(10);

        Assert.Contains(hostSees, Assert.Single(_hostEnds).Message);
        Assert.Contains(clientSees, Assert.Single(_clientEnds).Message);
        Assert.Equal(EndReason.Refused, _clientEnds[0].Reason);
        Assert.Equal(SessionState.Waiting, _host!.State);
        Assert.Equal(SessionState.Closed, _client!.State);
    }

    private void Start(string hostPassword = "", string clientPassword = "")
    {
        _host = CoopSession.Host(_network.Host, _hostSelf, hostPassword);
        _host.Ended += _hostEnds.Add;
        _client = CoopSession.Join(_network.Client, _clientSelf, clientPassword);
        _client.Ended += _clientEnds.Add;
        _network.Connect();
    }

    private void Run(int seconds, params CoopSession[] others)
    {
        for (var end = _network.Now + seconds * 1000; _network.Now < end;)
        {
            foreach (var session in new[] { _host, _client }.Concat(others))
            {
                session?.Update(_network.Now / 1000.0);
            }

            _network.Run(16);
        }
    }

    private static void RunReal(Func<bool> done, params CoopSession[] sessions)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (!done())
        {
            Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(10), "It did not happen within 10 seconds.");
            foreach (var session in sessions)
            {
                session.Update(elapsed.Elapsed.TotalSeconds);
            }

            System.Threading.Thread.Sleep(1);
        }
    }
}
