using System;
using System.Collections.Generic;
using System.Linq;

namespace TphCoop.StateTool;

/// <summary>
/// A save together with the game type of every value in it. The save only names a type when it differs from the
/// declared one, so the types have to be worked out from the place where each object is written.
/// </summary>
public sealed class TypedSave
{
    private readonly Func<string, Type?> _findType;
    private readonly SaveSchema _schema;
    private readonly Dictionary<SaveNode, Type> _types = [];
    private readonly Queue<(SaveNode Node, Type? Declared, string Path)> _open = new();

    public TypedSave(SaveDocument document, Type root, Func<string, Type?> findType, SaveSchema schema)
    {
        Document = document;
        _findType = findType;
        _schema = schema;

        _open.Enqueue((document.Root, root, "the save"));
        while (_open.TryDequeue(out var next))
        {
            Visit(next.Node, next.Declared, next.Path);
        }
    }

    public SaveDocument Document { get; }

    /// <summary>Places where the save does not match the rules in <see cref="SaveSchema"/>.</summary>
    public SortedSet<string> Problems { get; } = [];

    /// <summary>Types of all objects that are written field by field.</summary>
    public IEnumerable<Type> ObjectTypes => _types.Values.Distinct().Where(t => _schema.Shape(t) == SaveShape.Object);

    public Type? TypeOf(SaveNode node) => _types.GetValueOrDefault(node);

    private void Visit(SaveNode node, Type? declared, string path)
    {
        if (node.Kind == NodeKind.Null || node.Reference != null)
        {
            return;
        }

        var type = declared == null ? null : SaveSchema.Unwrap(declared);
        if (node.TypeName is { } name && (type = _findType(name)) == null)
        {
            Problems.Add($"{path}: unknown type {name}");
        }

        if (type == null)
        {
            return;
        }

        _types[node] = type;
        var content = node.Content;
        switch (_schema.Shape(type))
        {
            case SaveShape.List or SaveShape.Set:
                Expect(content, NodeKind.List, type, path);
                var element = SaveSchema.ElementType(type);
                content.Items.ForEach(item => _open.Enqueue((item, element, path + "[]")));
                break;
            case SaveShape.Pair:
                Expect(content, NodeKind.Object, type, path);
                VisitEntry(content, type, path);
                break;
            case SaveShape.Dictionary:
                content.Items.ForEach(entry => VisitEntry(entry, type, path));
                foreach (var entry in content.Members.Where(m => !m.Key.StartsWith('$')))
                {
                    _open.Enqueue((entry.Value, SaveSchema.EntryTypes(type).Value, path + "[]"));
                }

                break;
            case SaveShape.Object:
                Expect(content, NodeKind.Object, type, path);
                VisitObject(content, type);
                break;
        }
    }

    private void VisitEntry(SaveNode entry, Type type, string path)
    {
        var (key, value) = SaveSchema.EntryTypes(type);
        if (entry["Key"] is not { } keyNode || entry["Value"] is not { } valueNode)
        {
            Problems.Add($"{path}: expected a key and a value for {type.Short()}");
            return;
        }

        _open.Enqueue((keyNode, key, path + "[key]"));
        _open.Enqueue((valueNode, value, path + "[]"));
    }

    private void VisitObject(SaveNode content, Type type)
    {
        var missing = _schema.Members(type).ToDictionary(m => m.Name);
        foreach (var (name, value) in content.Members)
        {
            if (missing.Remove(name, out var member))
            {
                _open.Enqueue((value, member.HasOwnConverter ? null : member.Type, $"{member.Owner.Short()}.{name}"));
            }
            else if (!name.StartsWith('$'))
            {
                Problems.Add($"{type.Short()}.{name} is in the save but not expected");
            }
        }

        foreach (var name in missing.Keys)
        {
            Problems.Add($"{type.Short()}.{name} is expected but not in the save");
        }
    }

    private void Expect(SaveNode content, NodeKind kind, Type type, string path)
    {
        if (content.Kind != kind)
        {
            Problems.Add($"{path}: expected {kind} for {type.Short()} but found {content.Kind}");
        }
    }
}
