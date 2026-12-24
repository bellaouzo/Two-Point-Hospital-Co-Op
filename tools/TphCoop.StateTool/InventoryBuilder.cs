using System;
using System.Collections.Generic;
using System.Linq;

namespace TphCoop.StateTool;

/// <summary>Finds every field that can end up in a save, by following the types of all saved fields.</summary>
public sealed class InventoryBuilder
{
    private static readonly string[] s_entityKinds =
        ["Patient", "Staff", "Visitor", "Character", "RoomItem", "Room", "Entity", "EntityComponent", "Job", "ObjectInteraction"];

    private readonly SaveSchema _schema;
    private readonly IReadOnlyList<Type> _gameTypes;
    private readonly Func<Type, bool> _isSkipped;
    private readonly HashSet<Type> _visited = [];
    private readonly Queue<(Type Type, string System)> _open = new();
    private readonly Dictionary<(string, string), InventoryRow> _rows = [];

    /// <param name="isSkipped">True for types that are never written out, such as game content, which a save only points at.</param>
    public InventoryBuilder(SaveSchema schema, IReadOnlyList<Type> gameTypes, Func<Type, bool> isSkipped)
    {
        _schema = schema;
        _gameTypes = gameTypes;
        _isSkipped = isSkipped;
    }

    /// <summary>Each field of a root is a system. A type that several systems use belongs to the closest one.</summary>
    /// <param name="extra">Types that are only reached through fields that can hold anything.</param>
    public IReadOnlyList<InventoryRow> Build(IReadOnlyList<Type> roots, IReadOnlyList<Type> extra)
    {
        roots.ToList().ForEach(root => _visited.Add(root));
        foreach (var root in roots)
        {
            foreach (var member in _schema.Members(root))
            {
                AddRow(member, root.Short());
                Follow(member, SystemName(member, root));
            }
        }

        extra.ToList().ForEach(type => Open(type, "BehaviourTrees"));
        while (_open.TryDequeue(out var next))
        {
            foreach (var member in _schema.Members(next.Type))
            {
                AddRow(member, next.System);
                Follow(member, next.System);
            }
        }

        return [.. _rows.Values];
    }

    private static string SystemName(SavedMember member, Type root)
    {
        var type = SaveSchema.Unwrap(member.Type);
        return type.Namespace == root.Namespace && !type.IsGenericType && !type.IsArray && !type.IsEnum && !type.IsNested
            ? type.Short()
            : root.Short();
    }

    private void AddRow(SavedMember member, string system)
    {
        // A generic class is listed once, not once for each type it is used with.
        var owner = member.Owner.IsGenericType ? member.Owner.GetGenericTypeDefinition() : member.Owner;
        var key = (owner.Short(), member.Name);
        if (!_rows.ContainsKey(key))
        {
            _rows[key] = new InventoryRow(system, key.Item1, member.Name, member.Type.Short(), InventoryRow.Unmarked, "");
        }
    }

    private void Follow(SavedMember member, string system)
    {
        if (!member.HasOwnConverter)
        {
            Follow(member.Type, system);
        }
    }

    private void Follow(Type? declared, string system)
    {
        // A field of type object can hold anything. What it really holds shows up when a save is checked.
        if (declared == null || declared.Is("System.Object"))
        {
            return;
        }

        var type = SaveSchema.Unwrap(declared);
        switch (_schema.Shape(type))
        {
            case SaveShape.List or SaveShape.Set:
                Follow(SaveSchema.ElementType(type), system);
                break;
            case SaveShape.Dictionary or SaveShape.Pair:
                var (key, value) = SaveSchema.EntryTypes(type);
                Follow(key, system);
                Follow(value, system);
                break;
            case SaveShape.Object:
                foreach (var possible in _gameTypes.Where(t => !t.IsAbstract && type.IsAssignableFrom(t)).Prepend(type))
                {
                    Open(possible, system);
                }

                break;
        }
    }

    private void Open(Type type, string system)
    {
        if (type.IsAbstract || type.IsInterface || type.ContainsGenericParameters || type.DerivesFrom("UnityEngine.Object") ||
            _isSkipped(type) || !_visited.Add(type))
        {
            return;
        }

        _open.Enqueue((type, OwnSystem(type) ?? system));
    }

    /// <summary>
    /// Entities are used by nearly every manager, so the closest one would say nothing. They are grouped by kind instead.
    /// </summary>
    private static string? OwnSystem(Type type) =>
        s_entityKinds.FirstOrDefault(kind => type.DerivesFrom("TH20." + kind));
}
