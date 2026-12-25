using System.Collections.Generic;
using HarmonyLib;
using TH20;
using UnityEngine;

namespace TphCoop.Plugin.People;

/// <summary>
/// A guest's ghosts come and go like the host's. The game's own part of a ghost also decides when it haunts and when it is
/// gone for good, so only the fading is taken from it.
/// </summary>
internal static class Ghosts
{
    private const string Visible = "Visible";

    private static readonly AccessTools.FieldRef<GhostComponent, float> s_alpha = Field<float>("_alpha");
    private static readonly AccessTools.FieldRef<GhostComponent, bool> s_visible = Field<bool>("_visible");
    private static readonly AccessTools.FieldRef<GhostComponent, float> s_rate = Field<float>("_fadeRate");
    private static readonly AccessTools.FieldRef<GhostComponent, float> s_strength = Field<float>("_transparency");
    private static readonly AccessTools.FieldRef<GhostComponent, List<Material[]>> s_materials = Field<List<Material[]>>("_newMaterials");

    public static void Fade(EntityTickComponent part)
    {
        var ghost = (GhostComponent)part;
        var animator = ghost.GetOwner<Character>().Animator;

        // Another animation set, such as being caught, does not have this value. A ghost is always visible then.
        var isVisible = !animator.HasParameter(Visible) || animator.GetBool(Visible);
        s_visible(ghost) = isVisible;
        var alpha = Mathf.Clamp01(s_alpha(ghost) + ((isVisible ? 1 : -1) * s_rate(ghost) * Time.deltaTime));
        if (alpha == s_alpha(ghost))
        {
            return;
        }

        s_alpha(ghost) = alpha;
        foreach (var materials in s_materials(ghost))
        {
            foreach (var material in materials)
            {
                if (material != null && material.HasProperty("_Color"))
                {
                    var color = material.color;
                    color.a = alpha * s_strength(ghost);
                    material.color = color;
                }
            }
        }
    }

    private static AccessTools.FieldRef<GhostComponent, T> Field<T>(string name) => AccessTools.FieldRefAccess<GhostComponent, T>(name);
}
