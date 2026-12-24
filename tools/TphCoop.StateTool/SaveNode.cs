using System.Collections.Generic;

namespace TphCoop.StateTool;

public enum NodeKind
{
    Null,
    Bool,
    Number,
    Text,
    List,
    Object,
}

/// <summary>One value in the JSON that the game's save system writes.</summary>
public sealed class SaveNode
{
    public required NodeKind Kind { get; init; }

    /// <summary>The value as written, for numbers, text and true or false.</summary>
    public string Text { get; init; } = "";

    public List<SaveNode> Items { get; init; } = [];

    public Dictionary<string, SaveNode> Members { get; init; } = [];

    public SaveNode? this[string name] => Members.GetValueOrDefault(name);

    /// <summary>Set when this object is only a pointer to one that is written elsewhere, or to a game asset.</summary>
    public string? Reference => this["$ref"]?.Text;

    public string? Id => this["$id"]?.Text;

    /// <summary>Written only when the actual type differs from the declared one.</summary>
    public string? TypeName => this["$type"]?.Text;

    /// <summary>Lists and simple values are wrapped when they need an ID or a type.</summary>
    public SaveNode Content => this["$content"] ?? this;
}
