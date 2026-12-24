using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace TphCoop.StateTool;

public enum SaveShape
{
    /// <summary>One value with nothing to look into.</summary>
    Value,
    List,

    /// <summary>A collection whose order has no meaning.</summary>
    Set,
    Dictionary,

    /// <summary>One key with one value.</summary>
    Pair,

    /// <summary>An object that is written field by field.</summary>
    Object,
}

/// <summary>A saved field or property. <see cref="Name"/> is the name used in the save file.</summary>
public sealed record SavedMember(Type Owner, string Name, Type Type, bool HasOwnConverter);

/// <summary>
/// Repeats the rules by which the game's serializer decides what to save. They come from
/// FullSerializerSave.fsMetaType and SaveSystem.CreateAndConfigureLevelSerializer.
/// </summary>
public sealed class SaveSchema
{
    private const string DontSave = "TH20.DontSaveAttribute";
    private const string Ignore = "FullSerializerSave.fsIgnoreAttribute";
    private const string Property = "FullSerializerSave.fsPropertyAttribute";
    private const string ObjectRules = "FullSerializerSave.fsObjectAttribute";
    private const string Generated = "System.Runtime.CompilerServices.CompilerGeneratedAttribute";

    // fsMemberSerialization
    private const int OptIn = 0;
    private const int OptOut = 1;

    private const BindingFlags Declared = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static |
        BindingFlags.Public | BindingFlags.NonPublic;

    private readonly Dictionary<Type, IReadOnlyList<SavedMember>> _members = [];
    private readonly Dictionary<Type, SaveShape> _shapes = [];

    /// <summary>All fields saved for an object of this exact type, including inherited ones.</summary>
    public IReadOnlyList<SavedMember> Members(Type type)
    {
        if (_members.TryGetValue(type, out var known))
        {
            return known;
        }

        // The same name in a base class replaces the value from the derived class, so only the last one is really saved.
        var byName = new Dictionary<string, SavedMember>();
        foreach (var member in type.SelfAndBases().SelectMany(Collect))
        {
            byName[member.Name] = member;
        }

        return _members[type] = [.. byName.Values];
    }

    public SaveShape Shape(Type type)
    {
        if (!_shapes.TryGetValue(type, out var shape))
        {
            _shapes[type] = shape = FindShape(type);
        }

        return shape;
    }

    public static Type Unwrap(Type type) =>
        type.IsGeneric("System.Nullable`1") ? type.GetGenericArguments()[0] : type;

    /// <summary>The declared type of the elements, or null when it can be anything.</summary>
    public static Type? ElementType(Type type) => type.IsArray
        ? type.GetElementType()
        : type.GenericInterface("System.Collections.Generic.IEnumerable`1")?.GetGenericArguments()[0];

    public static (Type? Key, Type? Value) EntryTypes(Type type)
    {
        var arguments = type.IsGeneric("System.Collections.Generic.KeyValuePair`2")
            ? type.GetGenericArguments()
            : type.GenericInterface("System.Collections.Generic.IDictionary`2")?.GetGenericArguments();
        return (arguments?[0], arguments?[1]);
    }

    private static SaveShape FindShape(Type type)
    {
        if (type.IsPrimitive || type.IsEnum || type.DerivesFrom("System.Type") || HasOwnConverter(type) ||
            type.FullName is "System.String" or "System.Decimal" or "System.DateTime" or "System.DateTimeOffset"
                or "System.TimeSpan" or "System.Guid" or "System.WeakReference")
        {
            return SaveShape.Value;
        }

        // Written as sizes plus one long list.
        if (type.IsArray && type.GetArrayRank() > 1)
        {
            return SaveShape.Value;
        }

        if (type.IsGeneric("System.Collections.Generic.KeyValuePair`2"))
        {
            return SaveShape.Pair;
        }

        // Positions, colours and similar. Their parts are not worth listing one by one.
        if (type.Namespace == "UnityEngine" && type.IsValueType ||
            type.FullName is "UnityEngine.AnimationCurve" or "UnityEngine.Gradient")
        {
            return SaveShape.Value;
        }

        if (type.Implements("System.Collections.IDictionary"))
        {
            return SaveShape.Dictionary;
        }

        if (type.GenericInterface("System.Collections.Generic.ISet`1") != null)
        {
            return SaveShape.Set;
        }

        return type.IsArray || type.Implements("System.Collections.IEnumerable") && HasAdd(type)
            ? SaveShape.List
            : SaveShape.Object;
    }

    private static bool HasAdd(Type type) =>
        type.GenericInterface("System.Collections.Generic.ICollection`1") != null ||
        type.SelfAndBases().SelectMany(t => t.GetMethods(Declared)).Any(m => m.Name is "Add" or "Push" or "Enqueue");

    private static bool HasOwnConverter(Type type) => type.Attribute(ObjectRules)?.Argument("Converter") != null;

    private static IEnumerable<SavedMember> Collect(Type type)
    {
        var mode = type.Attribute(ObjectRules) is { } rules
            ? rules.Argument("MemberSerialization") as int? ?? 2
            : OptOut;

        foreach (var member in type.GetMembers(Declared))
        {
            if (member.Attribute(DontSave) != null || member.Attribute(Ignore) != null)
            {
                continue;
            }

            var marked = member.Attribute(Property);
            if (mode == OptIn && marked == null)
            {
                continue;
            }

            var valueType = member switch
            {
                FieldInfo field when IsSaved(field, marked != null || mode == OptOut) => field.FieldType,
                PropertyInfo property when IsSaved(property, marked != null || mode == OptOut) => property.PropertyType,
                _ => null,
            };
            if (valueType == null || valueType.DerivesFrom("System.Delegate") || IsIgnored(valueType))
            {
                continue;
            }

            var name = marked?.ConstructorArguments.Select(a => a.Value as string).FirstOrDefault() ??
                marked?.Argument("Name") as string;
            yield return new SavedMember(
                type, string.IsNullOrEmpty(name) ? member.Name : name, valueType, marked?.Argument("Converter") != null);
        }
    }

#pragma warning disable SYSLIB0050 // The game does use this flag, even though new code should not.
    private static bool IsSaved(FieldInfo field, bool includePrivate) =>
        !field.IsStatic && !field.IsNotSerialized && field.Attribute(Generated) == null && (includePrivate || field.IsPublic);
#pragma warning restore SYSLIB0050

    private static bool IsSaved(PropertyInfo property, bool included)
    {
        var get = property.GetGetMethod(nonPublic: true);
        var set = property.GetSetMethod(nonPublic: true);

        // Only properties like "public int Age { get; private set; }" are saved.
        return included && get != null && set != null && get.Attribute(Generated) != null &&
            property.GetIndexParameters().Length == 0 &&
            !(get.IsPublic && get.IsStatic) && !(set.IsPublic && set.IsStatic);
    }

    private static bool IsIgnored(Type type) =>
        type.SelfAndBases().Any(t => t.Attribute(DontSave) != null || t.Attribute(Ignore) != null);
}
