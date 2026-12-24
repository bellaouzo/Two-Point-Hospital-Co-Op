using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TphCoop.StateTool;

/// <summary>
/// Reads the game's JSON. It is not quite standard: it can contain NaN, Infinity, \a and \0,
/// and duplicate keys, where the last one counts.
/// </summary>
public sealed class SaveJson
{
    private const int MaxDepth = 5000;

    private readonly string _text;
    private int _position;
    private int _depth;

    private SaveJson(string text) => _text = text;

    public static SaveNode Parse(string text)
    {
        var parser = new SaveJson(text);
        var node = parser.ReadValue();
        parser.SkipSpace();
        return parser._position == text.Length ? node : throw parser.Unexpected();
    }

    private SaveNode ReadValue()
    {
        SkipSpace();
        if (_position >= _text.Length)
        {
            throw Unexpected();
        }

        if (++_depth > MaxDepth)
        {
            throw new InvalidDataException("The save is nested too deeply.");
        }

        var node = _text[_position] switch
        {
            '{' => ReadObject(),
            '[' => ReadList(),
            '"' => new SaveNode { Kind = NodeKind.Text, Text = ReadString() },
            _ => ReadWord(),
        };
        _depth--;
        return node;
    }

    private SaveNode ReadObject()
    {
        var members = new Dictionary<string, SaveNode>();
        _position++;
        if (!TryTake('}'))
        {
            do
            {
                SkipSpace();
                var name = ReadString();
                Take(':');
                members[name] = ReadValue();
            }
            while (TryTake(','));
            Take('}');
        }

        return new SaveNode { Kind = NodeKind.Object, Members = members };
    }

    private SaveNode ReadList()
    {
        var items = new List<SaveNode>();
        _position++;
        if (!TryTake(']'))
        {
            do
            {
                items.Add(ReadValue());
            }
            while (TryTake(','));
            Take(']');
        }

        return new SaveNode { Kind = NodeKind.List, Items = items };
    }

    private SaveNode ReadWord()
    {
        var start = _position;
        while (_position < _text.Length && (char.IsLetterOrDigit(_text[_position]) || _text[_position] is '-' or '+' or '.'))
        {
            _position++;
        }

        var word = _text[start.._position];
        return word switch
        {
            "null" => new SaveNode { Kind = NodeKind.Null, Text = word },
            "true" or "false" => new SaveNode { Kind = NodeKind.Bool, Text = word },
            _ when double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out _) =>
                new SaveNode { Kind = NodeKind.Number, Text = word },
            _ => throw Unexpected(),
        };
    }

    private string ReadString()
    {
        if (_position >= _text.Length || _text[_position] != '"')
        {
            throw Unexpected();
        }

        var start = ++_position;
        var end = _text.IndexOfAny(['"', '\\'], start);
        if (end >= 0 && _text[end] == '"')
        {
            _position = end + 1;
            return _text[start..end];
        }

        var result = new StringBuilder();
        while (_position < _text.Length)
        {
            var c = _text[_position++];
            if (c == '"')
            {
                return result.ToString();
            }

            result.Append(c == '\\' ? ReadEscape() : c);
        }

        throw Unexpected();
    }

    private char ReadEscape()
    {
        if (_position >= _text.Length)
        {
            throw Unexpected();
        }

        var c = _text[_position++];
        if (c == 'u')
        {
            if (_position + 4 > _text.Length ||
                !ushort.TryParse(_text.AsSpan(_position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
            {
                throw Unexpected();
            }

            _position += 4;
            return (char)code;
        }

        return c switch
        {
            'a' => '\a',
            'b' => '\b',
            'f' => '\f',
            'n' => '\n',
            'r' => '\r',
            't' => '\t',
            '0' => '\0',
            _ => c,
        };
    }

    private void Take(char expected)
    {
        if (!TryTake(expected))
        {
            throw Unexpected();
        }
    }

    private bool TryTake(char expected)
    {
        SkipSpace();
        if (_position >= _text.Length || _text[_position] != expected)
        {
            return false;
        }

        _position++;
        return true;
    }

    private void SkipSpace()
    {
        while (_position < _text.Length && char.IsWhiteSpace(_text[_position]))
        {
            _position++;
        }
    }

    private InvalidDataException Unexpected() => new($"The save text is damaged at character {_position}.");
}
