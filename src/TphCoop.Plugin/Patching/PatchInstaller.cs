using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace TphCoop.Plugin.Patching;

/// <summary>Applies patch classes, but only after checking all of them, so the game is never left half patched.</summary>
internal static class PatchInstaller
{
    /// <summary>Returns the problems found. When there are any, nothing has been patched.</summary>
    public static IReadOnlyList<string> Apply(Harmony harmony, params Type[] patches)
    {
        var problems = patches.SelectMany(Check).ToList();
        if (problems.Count > 0)
        {
            return problems;
        }

        try
        {
            foreach (var patch in patches)
            {
                harmony.CreateClassProcessor(patch).Patch();
            }
        }
        catch (Exception exception)
        {
            harmony.UnpatchSelf();
            problems.Add(exception.ToString());
        }

        return problems;
    }

    /// <summary>For patches that are applied later: returns what would go wrong, without touching the game.</summary>
    public static IReadOnlyList<string> CheckOnly(params Type[] patches) => patches.SelectMany(Check).ToList();

    private static IEnumerable<string> Check(Type patch)
    {
        var target = HarmonyMethodExtensions.GetMergedFromType(patch);
        if (target.declaringType == null || Find(target) == null)
        {
            yield return $"{patch.Name}: {target.declaringType?.FullName ?? "?"}.{target.methodName} was not found in the game.";
        }

        foreach (var method in patch.GetMethods(AccessTools.allDeclared).Where(IsPatchMethod))
        {
            // An exception that leaves a patch would stop the game code it is attached to.
            if (method.GetMethodBody()?.ExceptionHandlingClauses.Count == 0)
            {
                yield return $"{patch.Name}.{method.Name} has no try and catch.";
            }
        }
    }

    private static MethodBase? Find(HarmonyMethod target) => (target.methodType ?? MethodType.Normal) switch
    {
        MethodType.Getter => AccessTools.DeclaredPropertyGetter(target.declaringType, target.methodName),
        MethodType.Setter => AccessTools.DeclaredPropertySetter(target.declaringType, target.methodName),
        MethodType.Constructor => AccessTools.DeclaredConstructor(target.declaringType, target.argumentTypes),
        MethodType.Normal => AccessTools.DeclaredMethod(target.declaringType, target.methodName, target.argumentTypes),
        _ => null,
    };

    private static bool IsPatchMethod(MethodInfo method) =>
        method.IsDefined(typeof(HarmonyPrefix)) || method.IsDefined(typeof(HarmonyPostfix)) || method.IsDefined(typeof(HarmonyFinalizer));
}
