using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TphCoop.StateTool;

/// <summary>One value that is not the same in both saves.</summary>
public sealed record Difference(string Owner, string Field, string Where, string Left, string Right, bool IsOrderOnly = false);

/// <summary>
/// Compares two saves of the same hospital or career object by object. Objects are matched by the way they are reached,
/// entities by their ID. The numbers that a save gives its objects mean nothing, because they depend on writing order.
/// </summary>
public sealed class StateDiff
{
    private const string EntityType = "TH20.Entity";
    private const string EntityId = "_ID";

    private readonly TypedSave _left;
    private readonly TypedSave _right;
    private readonly SaveSchema _schema;
    private readonly Func<Difference, bool> _isAllowed;
    private readonly Dictionary<SaveNode, SaveNode> _pairs = [];
    private readonly Dictionary<SaveNode, SaveNode> _reversePairs = [];
    private readonly Queue<(SaveNode Left, SaveNode Right, Place Place)> _open = new();
    private readonly List<Difference> _differences = [];

    private StateDiff(TypedSave left, TypedSave right, SaveSchema schema, Func<Difference, bool> isAllowed)
    {
        _left = left;
        _right = right;
        _schema = schema;
        _isAllowed = isAllowed;
    }

    /// <summary>Allowed differences are left out, and so is everything that is only reachable through them.</summary>
    public static IReadOnlyList<Difference> Compare(
        TypedSave left, TypedSave right, SaveSchema schema, Func<Difference, bool> isAllowed)
    {
        var diff = new StateDiff(left, right, schema, isAllowed);
        diff._open.Enqueue((left.Document.Root, right.Document.Root, new Place("Save", "", "")));
        while (diff._open.TryDequeue(out var next))
        {
            diff.Visit(next.Left, next.Right, next.Place);
        }

        return diff._differences;
    }

    private void Visit(SaveNode leftNode, SaveNode rightNode, Place place)
    {
        var left = _left.Document.Resolve(leftNode);
        var right = _right.Document.Resolve(rightNode);
        if (left == null || right == null || left.Kind == NodeKind.Null || right.Kind == NodeKind.Null)
        {
            if (Describe(_left, leftNode) != Describe(_right, rightNode))
            {
                Report(place, Describe(_left, leftNode), Describe(_right, rightNode));
            }

            return;
        }

        // Two things that point at one object must do so on both sides.
        var isKnown = _pairs.TryGetValue(left, out var partner);
        if (isKnown ? partner != right : _reversePairs.ContainsKey(right))
        {
            Report(place, Describe(_left, left), Describe(_right, right) + " (another object)");
            return;
        }

        if (isKnown)
        {
            return;
        }

        if (left.Kind is NodeKind.Object or NodeKind.List)
        {
            _pairs[left] = right;
            _reversePairs[right] = left;
        }

        var type = _left.TypeOf(left);
        if (type != _right.TypeOf(right) || left.Content.Kind != right.Content.Kind)
        {
            Report(place, Describe(_left, left), Describe(_right, right));
            return;
        }

        VisitContent(left.Content, right.Content, type, place);
    }

    private void VisitContent(SaveNode left, SaveNode right, Type? type, Place place)
    {
        switch (type == null ? SaveShape.Value : _schema.Shape(type))
        {
            case SaveShape.List or SaveShape.Set when left.Kind == NodeKind.List:
                VisitList(left.Items, right.Items, _schema.Shape(type!) == SaveShape.Set, place);
                break;
            case SaveShape.Dictionary when left.Kind == NodeKind.List:
                VisitDictionary(left, right, place);
                break;
            case SaveShape.Object when left.Kind == NodeKind.Object:
                VisitMembers(left, right, type!, place);
                break;
            default:
                VisitUntyped(left, right, place);
                break;
        }
    }

    private void VisitMembers(SaveNode left, SaveNode right, Type type, Place place)
    {
        var where = type.DerivesFrom(EntityType) ? $"{type.Short()} #{left[EntityId]?.Text}" : place.Where;
        foreach (var member in _schema.Members(type))
        {
            var next = new Place(member.Owner.Short(), member.Name, where.Length == 0 ? member.Name : $"{where}.{member.Name}");
            VisitMember(left[member.Name], right[member.Name], next);
        }
    }

    private void VisitMember(SaveNode? left, SaveNode? right, Place place)
    {
        if (left != null && right != null)
        {
            if (!_isAllowed(new Difference(place.Owner, place.Field, place.Where, "", "")))
            {
                _open.Enqueue((left, right, place));
            }
        }
        else if (left != right)
        {
            Report(place, left == null ? "missing" : Describe(_left, left), right == null ? "missing" : Describe(_right, right));
        }
    }

    private void VisitList(List<SaveNode> left, List<SaveNode> right, bool isSet, Place place)
    {
        var leftKeys = Keys(_left, left) ?? KeysByType(_left, left);
        var rightKeys = Keys(_right, right) ?? KeysByType(_right, right);
        if (leftKeys == null || rightKeys == null)
        {
            if (left.Count != right.Count)
            {
                Report(place, $"{left.Count} items", $"{right.Count} items");
            }

            for (var i = 0; i < Math.Min(left.Count, right.Count); i++)
            {
                _open.Enqueue((left[i], right[i], place.At(i.ToString(CultureInfo.InvariantCulture))));
            }

            return;
        }

        VisitKeyed(leftKeys, left, rightKeys, right, place);
        if (!isSet && !leftKeys.SequenceEqual(rightKeys) && leftKeys.ToHashSet().SetEquals(rightKeys))
        {
            Report(place, Shorten(string.Join(" ", leftKeys)), Shorten(string.Join(" ", rightKeys)), isOrderOnly: true);
        }
    }

    private void VisitDictionary(SaveNode left, SaveNode right, Place place)
    {
        List<SaveNode> Values(SaveNode node) => [.. node.Items.Select(entry => entry["Value"]!)];
        List<SaveNode> KeyNodes(SaveNode node) => [.. node.Items.Select(entry => entry["Key"]!)];

        var leftKeys = Keys(_left, KeyNodes(left));
        var rightKeys = Keys(_right, KeyNodes(right));
        if (leftKeys != null && rightKeys != null)
        {
            VisitKeyed(leftKeys, Values(left), rightKeys, Values(right), place);
        }
        else
        {
            // The keys are objects without an ID, so the best guess is that they were written in the same order.
            VisitList(KeyNodes(left), KeyNodes(right), isSet: false, place.At("key"));
            VisitList(Values(left), Values(right), isSet: false, place);
        }
    }

    private void VisitKeyed(
        List<string> leftKeys, List<SaveNode> left, List<string> rightKeys, List<SaveNode> right, Place place)
    {
        var rightByKey = rightKeys.Zip(right).ToDictionary(pair => pair.First, pair => pair.Second);
        foreach (var (key, node) in leftKeys.Zip(left))
        {
            if (rightByKey.Remove(key, out var partner))
            {
                _open.Enqueue((node, partner, place.At(key)));
            }
            else
            {
                Report(place.At(key), Describe(_left, node), "missing");
            }
        }

        foreach (var (key, node) in rightByKey)
        {
            Report(place.At(key), "missing", Describe(_right, node));
        }
    }

    /// <summary>For simple values, special formats and anything whose type is unknown.</summary>
    private void VisitUntyped(SaveNode left, SaveNode right, Place place)
    {
        if (left.Kind == NodeKind.List)
        {
            if (left.Items.Count != right.Items.Count)
            {
                Report(place, $"{left.Items.Count} items", $"{right.Items.Count} items");
            }

            foreach (var (first, second) in left.Items.Zip(right.Items))
            {
                _open.Enqueue((first, second, place));
            }
        }
        else if (left.Kind == NodeKind.Object)
        {
            // $id only says that something else points here, which the other side shows as its own difference.
            foreach (var name in left.Members.Keys.Union(right.Members.Keys).Where(name => name != "$id"))
            {
                VisitMember(left[name], right[name], place with { Where = $"{place.Where}.{name}" });
            }
        }
        else if (left.Text != right.Text)
        {
            Report(place, Shorten(left.Text), Shorten(right.Text));
        }
    }

    /// <summary>A name for each item that is the same in both saves, or null when some items have none.</summary>
    private static List<string>? Keys(TypedSave save, List<SaveNode> items)
    {
        var keys = items.Select(item => Key(save, item)).ToList();
        return keys.Contains(null) || keys.Distinct().Count() != keys.Count ? null : [.. keys.OfType<string>()];
    }

    /// <summary>
    /// For lists of different kinds of objects, such as the components of an entity: "LowHygieneComponent", or
    /// "StatusEffect 2" for the second one. Without this, one missing item would make all later ones look different.
    /// </summary>
    private static List<string>? KeysByType(TypedSave save, List<SaveNode> items)
    {
        var counts = new Dictionary<string, int>();
        var keys = new List<string>();
        foreach (var item in items)
        {
            if (save.Document.Resolve(item) is not { } node || save.TypeOf(node) is not { } type || node.Kind != NodeKind.Object)
            {
                return null;
            }

            var name = type.Short();
            counts[name] = counts.GetValueOrDefault(name) + 1;
            keys.Add(counts[name] == 1 ? name : $"{name} {counts[name]}");
        }

        return keys;
    }

    private static string? Key(TypedSave save, SaveNode item)
    {
        if (save.Document.Resolve(item) is not { } node)
        {
            return $"asset {item.Reference}";
        }

        if (node.Kind is NodeKind.Text or NodeKind.Number)
        {
            return node.Text;
        }

        var type = save.TypeOf(node);
        return type != null && type.DerivesFrom(EntityType) && node[EntityId] is { } id
            ? $"#{id.Text}"
            : null;
    }

    private static string Describe(TypedSave save, SaveNode written)
    {
        if (save.Document.Resolve(written) is not { } node)
        {
            return $"asset {written.Reference}";
        }

        if (node.Content.Kind is not (NodeKind.Object or NodeKind.List))
        {
            return Shorten(node.Content.Text);
        }

        var type = save.TypeOf(node);
        var name = type?.Short() ?? "object";
        return type != null && type.DerivesFrom(EntityType) ? $"{name} #{node[EntityId]?.Text}" : name;
    }

    private void Report(Place place, string left, string right, bool isOrderOnly = false)
    {
        var difference = new Difference(place.Owner, place.Field, place.Where, left, right, isOrderOnly);
        if (!_isAllowed(difference))
        {
            _differences.Add(difference);
        }
    }

    private static string Shorten(string text) => text.Length <= 60 ? text : text[..57] + "...";

    /// <summary>The field that is being compared, and a readable way to find it.</summary>
    private sealed record Place(string Owner, string Field, string Where)
    {
        public Place At(string key) => this with { Where = $"{Where}[{key}]" };
    }
}
