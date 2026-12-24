using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace TphCoop.StateTool;

/// <summary>
/// Type checks by name. The game's assemblies are loaded for reading only, so their types never equal typeof(...) ones.
/// </summary>
internal static class TypeNames
{
    public static bool Is(this Type type, string fullName) => type.FullName == fullName;

    public static bool IsGeneric(this Type type, string definition) =>
        type.IsGenericType && type.GetGenericTypeDefinition().FullName == definition;

    public static bool Implements(this Type type, string interfaceName) =>
        type.Is(interfaceName) || type.GetInterfaces().Any(i => i.Is(interfaceName));

    /// <summary>The first matching generic interface, including the type itself.</summary>
    public static Type? GenericInterface(this Type type, string definition) =>
        type.GetInterfaces().Prepend(type).FirstOrDefault(i => i.IsGeneric(definition));

    public static IEnumerable<Type> SelfAndBases(this Type type)
    {
        for (var current = type; current != null; current = current.BaseType)
        {
            yield return current;
        }
    }

    public static bool DerivesFrom(this Type type, string fullName) => type.SelfAndBases().Any(t => t.Is(fullName));

    public static CustomAttributeData? Attribute(this MemberInfo member, string fullName) =>
        member.CustomAttributes.FirstOrDefault(a => a.AttributeType.FullName == fullName);

    public static object? Argument(this CustomAttributeData attribute, string name) =>
        attribute.NamedArguments.Where(a => a.MemberName == name).Select(a => a.TypedValue.Value).FirstOrDefault();

    /// <summary>A short name such as "Dictionary&lt;Int32, Room&gt;" or "SaveSystem.Parts".</summary>
    public static string Short(this Type type)
    {
        if (type.IsArray)
        {
            return $"{type.GetElementType()!.Short()}[{new string(',', type.GetArrayRank() - 1)}]";
        }

        if (type.IsGenericParameter)
        {
            return type.Name;
        }

        var name = type.Name.Split('`')[0];
        if (type.DeclaringType != null)
        {
            name = $"{type.DeclaringType.Short().Split('<')[0]}.{name}";
        }

        return type.IsGenericType ? $"{name}<{string.Join(", ", type.GetGenericArguments().Select(Short))}>" : name;
    }
}
