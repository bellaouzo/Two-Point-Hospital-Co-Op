using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TphCoop.StateTool;

/// <summary>A hospital or career that was written by the game's save system.</summary>
public sealed class SaveDocument
{
    public const int LevelSignature = 1818783860;
    public const int CareerSignature = 1835561076;

    private const int HeaderSize = 24;
    private const int MaxBodySize = 1 << 29;

    private readonly Dictionary<string, SaveNode> _definitions = [];

    private SaveDocument(SaveNode root)
    {
        Root = root;
        Index(root);
    }

    public SaveNode Root { get; }

    public static SaveDocument FromJson(string json) => new(SaveJson.Parse(json));

    /// <summary>Reads a .sav, a .csav or a plain JSON dump.</summary>
    public static SaveDocument Load(string path)
    {
        var bytes = File.ReadAllBytes(path);
        return FromJson(Encoding.UTF8.GetString(
            bytes.Length > 0 && bytes[0] == '{' ? bytes : Unpack(bytes)));
    }

    /// <summary>Follows a pointer to the object it stands for. Returns null when that is a game asset.</summary>
    public SaveNode? Resolve(SaveNode node)
    {
        if (node.Reference is not { } id)
        {
            return node;
        }

        if (_definitions.TryGetValue(id, out var target))
        {
            return target;
        }

        // The game gives its own content fixed IDs from outside the save.
        return null;
    }

    private static byte[] Unpack(byte[] file)
    {
        if (file.Length < HeaderSize)
        {
            throw new InvalidDataException("This is not a hospital or career save.");
        }

        int Number(int index) => BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(index * 4));
        if (Number(0) is not (LevelSignature or CareerSignature))
        {
            throw new InvalidDataException("This is not a hospital or career save.");
        }

        // Signature, version, header size, unused, packed body size, body size, header, body.
        long bodyStart = HeaderSize + (long)Number(2);
        int packed = Number(4), size = Number(5);
        if (Number(2) < 0 || packed < 0 || size < 0 || size > MaxBodySize || bodyStart + packed > file.Length)
        {
            throw new InvalidDataException("The save file is cut off or damaged.");
        }

        return Lz4.Decode(file.AsSpan((int)bodyStart, packed), size);
    }

    private void Index(SaveNode root)
    {
        var open = new Stack<SaveNode>();
        open.Push(root);
        while (open.TryPop(out var node))
        {
            if (node.Id is { } id)
            {
                _definitions[id] = node;
            }

            node.Items.ForEach(open.Push);
            foreach (var member in node.Members.Values)
            {
                open.Push(member);
            }
        }
    }
}
