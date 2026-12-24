using System;
using TphCoop.Core.Transport;

namespace TphCoop.Core.Messages;

/// <summary>Turns messages into bytes and back, and hands each one to the code that asked for it.</summary>
public sealed class MessageLink
{
    private readonly ITransport _transport;
    private readonly Sender _me;
    private readonly MessageWriter _writer = new();
    private readonly MessageReader _reader = new();
    private readonly Handler?[] _handlers = new Handler?[256];

    /// <param name="transport">Carries the bytes.</param>
    /// <param name="me">Host or client. Messages that only this side may send are refused when they arrive.</param>
    public MessageLink(ITransport transport, Sender me)
    {
        _transport = transport;
        _me = me;
        _transport.Received += OnReceived;
    }

    /// <summary>The other side broke the rules. The text is for the log and holds nothing private.</summary>
    public event Action<string>? BadData;

    public void On<T>(MessageType<T> type, Action<T> handle)
        where T : struct, IMessage
    {
        if (_handlers[type.Id] != null)
        {
            throw new InvalidOperationException($"{type} already has a handler.");
        }

        _handlers[type.Id] = new Handler<T>(type, handle);
    }

    public void Send<T>(MessageType<T> type, in T message)
        where T : struct, IMessage
    {
        if (type.Sender != Sender.Both && type.Sender != _me)
        {
            throw new InvalidOperationException($"The {_me} never sends {type}.");
        }

        _writer.Clear();
        _writer.Byte(type.Id);
        message.Write(_writer);
        _transport.Send(type.Channel, _writer.Written);
    }

    /// <summary>For a message that is valid by itself, but not at this moment. Ends the session like any other bad data.</summary>
    public void Refuse(string details) => BadData?.Invoke(details);

    private void OnReceived(Channel channel, ArraySegment<byte> data)
    {
        Action? deliver;
        try
        {
            _reader.Load(data);
            var id = _reader.Byte();
            var handler = _handlers[id] ?? throw new BadMessageException($"There is no message {id}.");
            if (handler.Type.Sender == _me || handler.Type.Channel != channel)
            {
                throw new BadMessageException($"{handler.Type} came from the wrong side or on the wrong channel.");
            }

            handler.Read(_reader);
            _reader.ExpectEnd();
            deliver = handler.Deliver;
        }
        catch (BadMessageException exception)
        {
            BadData?.Invoke(exception.Message);
            return;
        }

        // Outside the try block, so that a mistake in our own code is not blamed on the other side.
        deliver();
    }

    private abstract class Handler
    {
        protected Handler(MessageType type)
        {
            Type = type;
            Deliver = DeliverMessage;
        }

        public MessageType Type { get; }

        public Action Deliver { get; }

        public abstract void Read(MessageReader reader);

        protected abstract void DeliverMessage();
    }

    private sealed class Handler<T> : Handler
        where T : struct, IMessage
    {
        private readonly MessageType<T> _type;
        private readonly Action<T> _handle;
        private T _message;

        public Handler(MessageType<T> type, Action<T> handle)
            : base(type)
        {
            _type = type;
            _handle = handle;
        }

        public override void Read(MessageReader reader) => _message = _type.Read(reader);

        protected override void DeliverMessage() => _handle(_message);
    }
}
