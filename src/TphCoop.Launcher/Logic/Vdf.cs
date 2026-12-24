using System;
using System.Collections.Generic;
using System.Text;

namespace TphCoop.Launcher.Logic;

/// <summary>One block of a Steam text file: names with a text or with another block.</summary>
internal sealed class Vdf
{
    // The files are a few levels deep. A damaged one must not use up the stack.
    private const int MaxDepth = 32;

    private readonly Dictionary<string, string> _texts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Vdf> _blocks = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, string> Texts => _texts;

    public IReadOnlyDictionary<string, Vdf> Blocks => _blocks;

    /// <summary>Reads as much as makes sense. Never throws, because the file belongs to another program.</summary>
    public static Vdf Parse(string text)
    {
        var position = 0;
        return ParseBlock(text, ref position, 0);
    }

    private static Vdf ParseBlock(string text, ref int position, int depth)
    {
        var block = new Vdf();
        string? name = null;
        while (ReadToken(text, ref position, out var token, out var isQuoted))
        {
            if (!isQuoted && token == "}")
            {
                break;
            }

            if (!isQuoted && token == "{")
            {
                if (depth >= MaxDepth)
                {
                    position = text.Length;
                    break;
                }

                var inner = ParseBlock(text, ref position, depth + 1);
                if (name != null)
                {
                    block._blocks[name] = inner;
                    name = null;
                }
            }
            else if (name == null)
            {
                name = token;
            }
            else
            {
                block._texts[name] = token;
                name = null;
            }
        }

        return block;
    }

    private static bool ReadToken(string text, ref int position, out string token, out bool isQuoted)
    {
        token = "";
        isQuoted = false;
        while (position < text.Length)
        {
            if (char.IsWhiteSpace(text[position]) || text[position] == '\uFEFF')
            {
                position++;
            }
            else if (text[position] == '/' && position + 1 < text.Length && text[position + 1] == '/')
            {
                while (position < text.Length && text[position] != '\n')
                {
                    position++;
                }
            }
            else
            {
                break;
            }
        }

        if (position >= text.Length)
        {
            return false;
        }

        if (text[position] is '{' or '}')
        {
            token = text[position++].ToString();
            return true;
        }

        isQuoted = text[position] == '"';
        token = isQuoted ? ReadQuoted(text, ref position) : ReadPlain(text, ref position);
        return true;
    }

    private static string ReadQuoted(string text, ref int position)
    {
        var result = new StringBuilder();
        for (position++; position < text.Length && text[position] != '"'; position++)
        {
            if (text[position] == '\\' && position + 1 < text.Length && text[position + 1] is '\\' or '"')
            {
                position++;
            }

            result.Append(text[position]);
        }

        position++;
        return result.ToString();
    }

    private static string ReadPlain(string text, ref int position)
    {
        var start = position;
        while (position < text.Length && !char.IsWhiteSpace(text[position]) && text[position] is not ('{' or '}' or '"'))
        {
            position++;
        }

        return text.Substring(start, position - start);
    }
}
